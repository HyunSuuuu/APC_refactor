using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Rail;
using DG.Tweening;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 성 맵 단계 배치를 실제로 놓는다 (R15 — 원본 정적 `CastleStages.Arrange` · `LayRail` · `CastleDecor.Frames`).
    /// 표는 <see cref="CastleStages"/>(순수 자료), 놓기 · 옮기기는 배치 화면 포트(`IObjectPlacing`), 레일은 RailTrack.
    /// 전체 맵 씬 서비스 (FullMapLifetimeScope, 다른 씬은 null). 게임 시작(FullMapStart) · 성 업그레이드(SiteExpansion) · 기차 열기(TrainLandmark)가 부른다.
    /// </summary>
    public sealed class CastleArranger : System.IDisposable
    {
        readonly SiteGrid grid;
        readonly GameDatabase database;
        readonly ObjectInventory inventory; // 목록이 없으면 null
        readonly FullMap fullMap;
        readonly Registry<PlacedObject> placedObjects;
        readonly IObjectPlacing placing;
        readonly RailTrack track;
        readonly CannonShow cannonShow;
        GameObject frames;
        Mesh frameMesh;

        public CastleArranger(SiteGrid grid, GameDatabase database, ObjectInventory inventory, FullMap fullMap, Registry<PlacedObject> placedObjects,
            IObjectPlacing placing, RailTrack track, CannonShow cannonShow)
        {
            this.grid = grid;
            this.database = database;
            this.inventory = inventory;
            this.fullMap = fullMap;
            this.placedObjects = placedObjects;
            this.placing = placing;
            this.track = track;
            this.cannonShow = cannonShow;
        }

        /// <summary>
        /// 그 단계 배치로 맞춘다: 방을 구석으로 → 있던 것은 표의 자리로 옮기고 모자란 것은 새로 → 표에 없는 것은 보관함으로. 칸을 연 뒤 부른다.
        /// 플레이어가 큰 냉장고 · 온장고 둘레에 놓은 작업대는 그 건물에 딸려 함께 옮겨진다.
        /// </summary>
        public void Arrange(int stage)
        {
            foreach (var entry in grid.Entries) if (entry.instance != null) entry.instance.transform.DOKill(true); // 커지는 연출 중에 놓으면 자리가 틀어진다
            MoveRooms(stage);

            var left = new List<PlacedObject>();
            foreach (var placed in placedObjects) if (placed.gameObject.activeInHierarchy && !InRoom(placed.transform) && !OfBuilding(placed.transform)) left.Add(placed);
            foreach (var spot in CastleStages.Spots(stage))
            {
                var i = left.FindIndex(p => p.Id == spot.Id);
                if (i < 0)
                {
                    var made = Make(spot);
                    if (stage > 1) FacilityPop.Play(made.transform, database.Logistics.FacilityPopDuration);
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
            Frames(stage);
            if (cannonShow != null) cannonShow.Follow();
            WallDoor.MarkDirty();
            grid.NotifyMoved(); // 벽 · 배경 · 길찾기 다시
        }

        /// <summary>기차를 열 때 고리 · 역을 놓는다.</summary>
        public bool LayRail()
        {
            foreach (var spot in CastleStages.Stations) Make(spot);
            var laid = track.Set(CastleStages.Rail, out var why);
            if (!laid) Debug.LogError($"[성 단계] 레일을 못 깔음: {why}");
            return laid;
        }

        GameObject Make(CastleStages.Spot spot)
        {
            var made = Spawn.Instantiate(database.Objects.Get(spot.Id).prefab, spot.At, Quaternion.Euler(0f, spot.Yaw, 0f));
            placing.MoveTo(made.transform, spot.At);
            return made;
        }

        static bool OfBuilding(Transform t) => t.parent != null && t.parent.GetComponentInParent<PlacedObject>() != null;

        static bool InRoom(Transform t) => t.GetComponentInParent<SiteModule>() is { } module && module.Kind != SiteModule.ModuleKind.Empty;

        void MoveRooms(int stage)
        {
            for (var room = 0; room < stage; room++)
            {
                var id = CastleStages.Rooms[room];
                if (!grid.IsUnlocked(id)) grid.Unlock(id);
                SiteModule module = null;
                foreach (var entry in grid.Entries) if (entry.id == id) module = entry.instance;
                module.transform.DOKill(true);
                var to = CastleStages.RoomCell(stage, room);
                var other = grid.ModuleAt(to);
                var from = grid.WorldToCell(module.transform.position);
                var swap = new Dictionary<SiteModule, (Vector2Int, int)> { [module] = (to, CastleStages.RoomYaw) };
                if (other != null && other != module) swap[other] = (from, SiteGrid.YawOf(other));
                grid.ApplyArrangement(swap);
                module.transform.DOKill(true);
                if (room > 0) continue;
                // 방이 늘면 그 방으로 책상이 옮겨 간다 — 사장실 것은 치운다
                foreach (var placed in module.GetComponentsInChildren<PlacedObject>())
                    if (stage >= 2 && placed.Id == "OfficeComputer" || stage >= 3 && placed.Id == "HrDesk") Remove(placed.gameObject);
            }
        }

        static void Remove(GameObject go)
        {
            go.SetActive(false); // Destroy는 프레임 끝 — 바로 목록에서 빠지게
            Object.Destroy(go);
        }

        /// <summary>구역 테두리 띠를 그 단계 것으로 바꾼다 (메시 하나 · 재질 하나).</summary>
        void Frames(int stage)
        {
            Dispose();
            frameMesh = CastleDecor.FrameMesh(stage);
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
