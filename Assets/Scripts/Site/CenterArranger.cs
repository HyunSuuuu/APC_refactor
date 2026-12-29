using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Rail;
using DG.Tweening;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 새 물류센터의 물건을 한꺼번에 놓고 옮긴다 (N1-7, 옛 `CastleArranger`): 새 게임의 시작 세트, [최종 형태]의 가득 찬 배치(`CenterLayout.csv`), 기찻길 · 정차 지점, 구역 선 테두리.
    /// 표 읽기는 <see cref="CenterMap"/>(순수), 놓기 · 옮기기는 배치 화면 포트(`IObjectPlacing`), 레일은 RailTrack.
    /// 전체 맵 씬 서비스 (FullMapLifetimeScope, 다른 씬은 null). 게임 시작(FullMapStart) · 센터 확장(SiteExpansion) · 기차 열기(TrainLandmark) · [최종 형태]가 부른다.
    /// </summary>
    public sealed class CenterArranger : System.IDisposable
    {
        readonly SiteGrid grid;
        readonly GameDatabase database;
        readonly ObjectInventory inventory; // 목록이 없으면 null
        readonly FullMap fullMap;
        readonly Registry<PlacedObject> placedObjects;
        readonly IObjectPlacing placing;
        readonly RailTrack track;
        readonly CannonShow cannonShow;
        readonly Registry<Staff.StaffWorker> staffWorkers;
        readonly Characters.PlayerMover player;
        readonly Toasts toasts;
        const int FirstStations = 2; // 처음 주는 정차 지점 (GDD 7.8)
        GameObject frames;
        Mesh frameMesh;

        public CenterArranger(SiteGrid grid, GameDatabase database, ObjectInventory inventory, FullMap fullMap, Registry<PlacedObject> placedObjects,
            IObjectPlacing placing, RailTrack track, CannonShow cannonShow,
            Registry<Staff.StaffWorker> staffWorkers, Characters.PlayerMover player, Toasts toasts)
        {
            this.staffWorkers = staffWorkers;
            this.player = player;
            this.toasts = toasts;
            this.grid = grid;
            this.database = database;
            this.inventory = inventory;
            this.fullMap = fullMap;
            this.placedObjects = placedObjects;
            this.placing = placing;
            this.track = track;
            this.cannonShow = cannonShow;
        }

        CenterLayoutTable Layout => database.Center.Layout;

        /// <summary>새 게임: 시작 세트. 씬에 이미 놓인 것은 자리만 맞춘다.</summary>
        public void PlaceStart() => Arrange(CenterMap.Start, false);

        /// <summary>[최종 형태]: 배치표대로 가득 찬 센터. 땅을 끝까지 연 뒤 부른다. 기찻길은 기차역을 열 때 (`LayRail`). train = 기차역도 (끄면 구간 13의 시작).</summary>
        public void PlaceFull(bool train = true) => Arrange(CenterMap.Objects(Layout).FindAll(spot => train || spot.Id != CenterMap.Train), true);

        /// <summary>있던 것은 정해진 자리로 옮기고 모자란 것은 새로 → 남는 것은 보관함으로. 사장실 방 안 가구 · 정차 지점은 그대로.</summary>
        void Arrange(IReadOnlyList<CenterMap.Spot> spots, bool pop)
        {
            Settle();
            var left = Outside();
            left.RemoveAll(p => p.Id == RailStation.Id);
            foreach (var spot in spots)
            {
                var i = left.FindIndex(p => p.Id == spot.Id);
                if (i < 0)
                {
                    var made = Make(spot);
                    if (pop) FacilityPop.Play(made.transform, database.Logistics.FacilityPopDuration);
                    continue;
                }
                var t = left[i].transform;
                left.RemoveAt(i);
                placing.MoveTo(t, spot.At);
                t.rotation = Quaternion.Euler(0f, spot.Yaw, 0f);
            }
            foreach (var placed in left)
            {
                inventory?.Add(placed.Id, placed.Stage);
                Remove(placed.gameObject);
            }
            Changed();
        }

        /// <summary>땅이 넓어졌다: 놓인 것 · 알바 · 플레이어를 가까운 벽 쪽으로 옮긴다 (N1-2, GDD 4.2). 셈은 <see cref="CenterMove"/>.</summary>
        public void Expand(Rect before, Rect after)
        {
            Settle();
            var rules = new CenterRules(database, placedObjects);
            var placed = Outside();
            var items = placed.ConvertAll(p => rules.Describe(p.Id, p.transform, p.transform.position, p.transform.eulerAngles.y));
            rules.Link(items);
            CenterMove.Plan(items, before, after);
            var stored = 0;
            for (var i = 0; i < items.Count; i++)
            {
                if (!items[i].Stored)
                {
                    placing.MoveTo(placed[i].transform, items[i].To);
                    continue;
                }
                inventory?.Add(placed[i].Id, placed[i].Stage);
                Remove(placed[i].gameObject);
                stored++;
            }
            if (stored > 0) toasts.Show(ToastKind.Info, $"옮길 자리가 없어 {stored}개를 보관함에 넣었어요");
            // 사람도 서 있던 건물과 같이 — 안 옮기면 건물이 사람 위로 온다. 떨어진 방(사장실) 안은 그대로
            foreach (var worker in staffWorkers)
                if (!worker.Commute.Flying && !InRoom(worker.transform.position)) worker.Rescue(CenterMove.Shift(worker.transform.position, items, before, after));
            if (player != null && !InRoom(player.transform.position)) player.Teleport(CenterMove.Shift(player.transform.position, items, before, after), player.transform.rotation);
            Changed();
        }

        bool InRoom(Vector3 at) => grid.RoomCells.Contains(grid.WorldToCell(at));

        /// <summary>놓인 것이 한꺼번에 바뀐 뒤: 구역 선 · 대포 · 벽 · 배경 · 길찾기를 다시.</summary>
        void Changed()
        {
            Frames();
            if (cannonShow != null) cannonShow.Follow();
            WallDoor.MarkDirty();
            grid.NotifyMoved();
        }

        /// <summary>커지는 연출 중에 놓으면 자리가 틀어진다 — 연출을 끝낸다.</summary>
        void Settle()
        {
            foreach (var entry in grid.Entries) if (entry.instance != null) entry.instance.transform.DOKill(true);
        }

        /// <summary>방(사장실) 밖에 놓인 것.</summary>
        List<PlacedObject> Outside()
        {
            var list = new List<PlacedObject>();
            foreach (var placed in placedObjects)
                if (placed.gameObject.activeInHierarchy && !(placed.GetComponentInParent<SiteModule>() is { } module && module.Kind != SiteModule.ModuleKind.Empty)) list.Add(placed);
            return list;
        }

        bool stationsGiven;

        /// <summary>기차역을 처음 놓으면 정차 지점 2개를 그냥 준다 (뺐다 다시 놓아도 한 번만, GDD 7.8).</summary>
        public void GiveStations()
        {
            if (stationsGiven) return;
            stationsGiven = true;
            for (var i = 0; i < FirstStations; i++) inventory?.Add(RailStation.Id);
            toasts.Show(ToastKind.Info, $"정차 지점 {FirstStations}개를 보관함에 넣었어요. 상점에서 기찻길을 그리세요");
        }

        /// <summary>기차를 살 수 있는 만큼 채운다 ([최종 형태]).</summary>
        public void FillTrains()
        {
            if (!database.Center.Buildings.TryGet(CenterMap.TrainCar, out var row)) return;
            while (inventory.CountAll(CenterMap.TrainCar) < row.max) inventory.Add(CenterMap.TrainCar);
        }

        /// <summary>새로 그린 기찻길에 안 닿는 정차 지점을 보관함으로. all = 닿아도.</summary>
        public void StoreStations(bool all = false)
        {
            var stored = 0;
            foreach (var placed in Outside())
            {
                if (!placed.TryGetComponent<RailStation>(out var station) || !all && station.Reaches(track.Samples)) continue;
                inventory?.Add(placed.Id, placed.Stage);
                Remove(placed.gameObject);
                stored++;
            }
            if (stored == 0 || all) return;
            grid.NotifyMoved();
            toasts.Show(ToastKind.Info, $"기찻길에서 벗어난 정차 지점 {stored}개를 보관함에 넣었어요");
        }

        /// <summary>배치표의 고리 · 정차 지점을 놓는다 (놓여 있던 정차 지점부터 쓴다). 못 깔면 false (다른 것이 그 자리에 있다).</summary>
        public bool LayRail()
        {
            if (fullMap.IsCenter()) StoreStations(true);
            if (!track.Set(CenterMap.Track(Layout), out var why))
            {
                Debug.LogWarning($"[센터] 배치표의 기찻길을 못 깔았습니다: {why}");
                if (!fullMap.IsCenter()) for (var i = 0; i < FirstStations; i++) inventory?.Add(RailStation.Id); // 직접 그린 뒤 놓게
                return false;
            }
            foreach (var spot in CenterMap.Stations(Layout))
            {
                inventory?.Take(RailStation.Id);
                Make(spot);
            }
            return true;
        }

        GameObject Make(CenterMap.Spot spot)
        {
            var made = Spawn.Instantiate(database.Objects.Get(spot.Id).prefab, spot.At, Quaternion.Euler(0f, spot.Yaw, 0f));
            placing.MoveTo(made.transform, spot.At);
            return made;
        }

        static void Remove(GameObject go)
        {
            go.SetActive(false); // Destroy는 프레임 끝 — 바로 목록에서 빠지게
            Object.Destroy(go);
        }

        /// <summary>주요 건물마다 본체 + 범위 둘레에 선 테두리 (메시 하나 · 재질 하나). 배치 화면에서 [적용]한 뒤에도 부른다.</summary>
        public void Frames()
        {
            Dispose();
            if (!fullMap.IsCenter() || !grid.TryGetOpenRect(out var land)) return;
            var zones = new List<(Rect, int)>();
            foreach (var placed in placedObjects)
            {
                if (!placed.gameObject.activeInHierarchy || !database.Center.Buildings.TryGet(placed.Id, out var row) || row.kind != CenterBuildingKind.Main || row.range <= 0f) continue;
                var at = placed.transform.position;
                var half = new Vector2(row.width * 0.5f + row.range, row.depth * 0.5f + row.range);
                zones.Add((Rect.MinMaxRect(Mathf.Max(at.x - half.x, land.xMin), Mathf.Max(at.z - half.y, land.yMin), Mathf.Min(at.x + half.x, land.xMax), Mathf.Min(at.z + half.y, land.yMax)), ZoneFrames.ColorOf(row.id)));
            }
            if (zones.Count == 0) return;
            frameMesh = ZoneFrames.Build(zones);
            frames = new GameObject("ZoneFrames", typeof(MeshFilter), typeof(MeshRenderer));
            frames.transform.SetParent(grid.transform, false);
            frames.transform.position = new Vector3(0f, 0.015f, 0f);
            frames.GetComponent<MeshFilter>().sharedMesh = frameMesh;
            frames.GetComponent<MeshRenderer>().sharedMaterial = fullMap.Config.PaletteMaterial;
        }

        public void Dispose()
        {
            if (frames != null) Object.Destroy(frames);
            if (frameMesh != null) Object.Destroy(frameMesh);
        }
    }
}
