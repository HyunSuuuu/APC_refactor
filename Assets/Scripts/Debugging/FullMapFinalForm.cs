using System.Collections;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Rail;
using APC.Site;
using APC.Staff;
using APC.UI;
using DG.Tweening;
using UnityEngine;

namespace APC.Debugging
{
    /// <summary>
    /// 전체 맵(NewGame) [최종 형태] — `DebugMenu`가 끝 단계까지 넓힌 뒤 부른다: 기차 · 냉동 · 온실 열고 최대 강화 → 레일 · 역을 걷고 부지를 3 × 4칸(36 × 48m)으로 자름 (2026-12-23 사용자)
    /// → 이미 있는 것은 정해진 자리로 옮기고 모자란 것은 새로 놓음 → 알바를 직무별 최대로 → 조별 출동(`TeamShow`). 자리가 없는 것은 보관함으로.
    /// 새 물류센터(NewGame)는 배치표대로 놓는다 (`BuildCenter`).
    /// R14: 원본 정적 클래스 + 정적 Instance → 부를 때마다 만들고 컨테이너가 주입한다 (`Spawn.Resolver.Inject`).
    /// </summary>
    sealed class FullMapFinalForm
    {
        [VContainer.Inject] SiteGrid grid;
        [VContainer.Inject] FullMap fullMap;
        [VContainer.Inject] ObjectPlacer placer;
        [VContainer.Inject] StaffService staff;
        [VContainer.Inject] RailTrack track;
        [VContainer.Inject] ObjectInventory inventory;
        [VContainer.Inject] TeamShow teamShow;
        [VContainer.Inject] Characters.PlayerMover player;
        [VContainer.Inject] Registry<PlacedObject> placedObjects;
        [VContainer.Inject] CenterArranger center;
        [VContainer.Inject] CastleWorks works;
        [VContainer.Inject] Registry<Logistics.OutboundBay> outboundBays;
        [VContainer.Inject] Registry<RailStation> railStations;

        // 부지 = 열 4 ~ 6 · 행 4 ~ 7 = x 42 ~ 78 · z −30 ~ −78. 북쪽 6m = 하차, 남쪽 6m = 상차
        static readonly RectInt Cells = new(4, 4, 3, 4);
        static readonly Vector3 OfficeAt = new(60f, 0f, -48f), PlayerAt = new(60f, 0.1f, -39f), ShelfLandmarkAt = new(60f, 0f, -64f);

        // 랜드마크는 하나씩이라 옮기기만 한다. 분류기 · 냉동 · 온실은 둘레 상자 자리까지 한 칸(12m)을 채운다
        static readonly (string id, float x, float z)[] Landmarks =
        {
            ("LandmarkMain", 48f, -48f), ("LandmarkCold", 48f, -60f), ("LandmarkGreen", 72f, -60f), ("LandmarkTrain", 72f, -48f), ("LandmarkPiggy", 76f, -52f),
        };

        static readonly (string id, float x, float z, float yaw)[] Objects =
        {
            // 입구(6m) 사이에 벽 한 칸이 들어가야 해서 7.5m가 가장 좁다 — 36m에 5곳
            ("Unload", 45f, -33f, 90f), ("Unload", 52.5f, -33f, 90f), ("Unload", 60f, -33f, 90f), ("Unload", 67.5f, -33f, 90f), ("Unload", 75f, -33f, 90f),
            ("LoadBrown", 45f, -76f, 270f), ("LoadBlue", 52.5f, -76f, 270f), ("LoadGreen", 60f, -76f, 270f), ("LoadPurple", 67.5f, -76f, 270f), ("LoadBrown", 75f, -76f, 270f),
            // 적재함: 상차 앞 한 줄 + 적재함 랜드마크 양옆 (작업 자리까지 6 × 4m)
            ("ShelfBrown", 45f, -70f, 0f), ("ShelfBlue", 51f, -70f, 0f), ("ShelfGreen", 57f, -70f, 0f), ("ShelfPurple", 63f, -70f, 0f), ("ShelfBrown", 69f, -70f, 0f), ("ShelfBlue", 75f, -70f, 0f),
            ("ShelfGreen", 56f, -64f, 90f), ("ShelfPurple", 64f, -64f, 90f),
            ("DecorPlantPot", 53.5f, -37.5f, 0f), ("DecorPlantPot", 66.5f, -37.5f, 0f), ("DecorVending", 77f, -43.5f, 0f), ("DecorHandPallet", 65f, -56f, 0f),
        };

        const int MostPerRole = 20; // 가득 찬 센터에서 직무마다 채우는 알바 (선반 자리는 59개) `임시`

        /// <summary>컨테이너로 주입한 새 것.</summary>
        public static FullMapFinalForm Create()
        {
            var form = new FullMapFinalForm();
            Spawn.Resolver.Inject(form);
            return form;
        }

        /// <summary>train = 새 물류센터에 기차역 · 기찻길 · 기차도 (끄면 구간 13의 시작).</summary>
        public IEnumerator Build(bool train = true)
        {
            if (fullMap.Config.Castle)
            {
                yield return BuildCenter(train);
                yield break;
            }
            foreach (var entry in grid.Entries) if (entry.instance != null) entry.instance.transform.DOKill(true); // 커지는 연출 중에 놓으면 자리가 틀어진다
            yield return null; // 벽을 따라간 상하차가 자리 잡은 뒤

            foreach (var landmark in Object.FindObjectsByType<TrainLandmark>(FindObjectsSortMode.None)) landmark.DebugMax();
            foreach (var landmark in Object.FindObjectsByType<AnnexLandmark>(FindObjectsSortMode.None)) landmark.DebugMax();
            foreach (var worker in new List<StaffWorker>(staff.Workers)) staff.Fire(worker);
            track?.Clear(); // 36m 폭에는 레일을 돌릴 자리가 없다

            var office = CenterOffice();
            var missed = Arrange(office);
            grid.DebugCrop(Cells);
            foreach (var (id, x, z, yaw) in new List<(string, float, float, float)>(missed))
                if (placer.DebugPlaceAt(id, new Vector3(x, 0f, z), yaw) != null) missed.Remove((id, x, z, yaw));
            PlaceShelfLandmark();
            MovePlayer();
            if (teamShow != null) teamShow.Begin(); // `NewGame_Teams` 씬
            grid.NotifyMoved(); // 벽 · 배경 · 길찾기 다시

            foreach (var role in new[] { StaffRole.Unload, StaffRole.Sort, StaffRole.Pick })
                for (var i = staff.SlotCount(role); i > 0; i--) staff.Spawn(role);

            yield return null; // 새 선반은 Start에서 1단계 용량으로 잡힌다
            Debug.Log($"[전체 맵] 최종 형태 3 × 4: 하차 {placedObjects.CountPlaced("Unload")} · 상차 {outboundBays.Count} · 적재함 {Object.FindObjectsByType<Logistics.Shelf>(FindObjectsSortMode.None).Length} · 역 {railStations.Count} · 알바 {staff.Workers.Count}명 · 못 놓음 {missed.Count}: {string.Join(", ", missed)}");
        }

        /// <summary>새 물류센터: 배치표(`CenterLayout.csv`)대로 가득 채우고, 돈으로 여는 것을 모두 열고, 알바를 채운다 (N1-7).</summary>
        IEnumerator BuildCenter(bool train)
        {
            center.PlaceFull(train);
            yield return null;
            yield return null; // 새 랜드마크의 Start 뒤
            foreach (var landmark in Object.FindObjectsByType<TrainLandmark>(FindObjectsSortMode.None)) landmark.DebugMax();
            works.DebugMax();
            grid.NotifyMoved();
            foreach (var role in new[] { StaffRole.Unload, StaffRole.Scan, StaffRole.Sort, StaffRole.Pick, StaffRole.Repair, StaffRole.Wrap })
                for (var i = Mathf.Min(staff.SlotCount(role), MostPerRole) - staff.CountRole(role); i > 0; i--) staff.Spawn(role);
            yield return null;
            Debug.Log($"[센터] 최종 형태 10 × 10: 하차 {placedObjects.CountPlaced("Unload")} · 상차 {outboundBays.Count} · 적재함 {Object.FindObjectsByType<Logistics.Shelf>(FindObjectsSortMode.None).Length} · 역 {railStations.Count} · 알바 {staff.Workers.Count}명");
        }

        /// <summary>사장실을 부지 가운데 구역으로 (거기 있던 구역과 맞바꿈).</summary>
        SiteModule CenterOffice()
        {
            SiteModule office = null;
            foreach (var entry in grid.Entries)
                if (entry.instance != null && entry.instance.gameObject.activeSelf && entry.instance.Kind != SiteModule.ModuleKind.Empty) office = entry.instance;
            var to = grid.WorldToCell(OfficeAt);
            var other = grid.ModuleAt(to);
            if (other == office) return office;
            var from = grid.WorldToCell(office.transform.position);
            grid.ApplyArrangement(new Dictionary<SiteModule, (Vector2Int, int)> { [office] = (to, SiteGrid.YawOf(office)), [other] = (from, SiteGrid.YawOf(other)) });
            office.transform.DOKill(true); // 커지는 연출 중에 대포 자리를 잡으면 틀어진다
            return office;
        }

        /// <summary>놓인 것을 정해진 자리로 옮기고, 남는 것은 보관함으로. 새로 놓아야 할 자리를 돌려준다.</summary>
        List<(string id, float x, float z, float yaw)> Arrange(SiteModule office)
        {
            var left = new List<PlacedObject>();
            foreach (var placed in placedObjects) if (!placed.transform.IsChildOf(office.transform)) left.Add(placed);
            foreach (var (id, x, z) in Landmarks)
                if (Take(left, id) is { } landmark) placer.DebugMoveTo(landmark.transform, new Vector3(x, 0f, z));
            var missing = new List<(string id, float x, float z, float yaw)>();
            foreach (var (id, x, z, yaw) in Objects)
            {
                if (Take(left, id) is not { } placed)
                {
                    missing.Add((id, x, z, yaw));
                    continue;
                }
                placer.DebugMoveTo(placed.transform, new Vector3(x, 0f, z));
                placed.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            foreach (var placed in left)
            {
                inventory?.Add(placed.Id, placed.Stage);
                placed.gameObject.SetActive(false); // Destroy는 프레임 끝 — 바로 목록에서 빠지게
                Object.Destroy(placed.gameObject);
            }
            return missing;
        }

        static PlacedObject Take(List<PlacedObject> from, string id)
        {
            var i = from.FindIndex(p => p.Id == id);
            if (i < 0) return null;
            var placed = from[i];
            from.RemoveAt(i);
            return placed;
        }

        static GameObject shelfLandmark; // 치트를 다시 눌러도 하나만 — 씬이 바뀌면 Unity null

        /// <summary>적재함 랜드마크는 꾸밈이라 카탈로그(상점 · 저장)에 없다 — 치트를 다시 눌러도 하나만.</summary>
        void PlaceShelfLandmark()
        {
            if (shelfLandmark == null) shelfLandmark = Object.Instantiate(fullMap.Config.ShelfLandmark);
            placer.DebugMoveTo(shelfLandmark.transform, ShelfLandmarkAt);
        }

        void MovePlayer()
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false; // 켜 두면 위치를 직접 못 바꾼다
            player.transform.position = PlayerAt; // 잘려 나간 땅이나 옮겨 온 사장실 벽에 남지 않게
            controller.enabled = true;
        }
    }
}
