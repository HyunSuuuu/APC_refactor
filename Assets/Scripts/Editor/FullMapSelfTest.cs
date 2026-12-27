using System.Linq;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>전체 맵(NewGame) 계산 자가 점검: 칸이 열리는 단계 · 상하차 상한. 성공은 `통과`, 실패는 줄마다 에러.</summary>
    static class FullMapSelfTest
    {
        static int failed;

        [MenuItem("APC/Test/전체 맵 자가 점검")]
        internal static void Run()
        {
            failed = 0;
            var config = ScriptableObject.CreateInstance<FullMapConfig>(); // 기본값 = 설계 값
            Check(FullMapConfig.StageOfCell(3, 3) == 1 && FullMapConfig.StageOfCell(8, 8) == 1, "6 × 6 = 1단계");
            Check(FullMapConfig.StageOfCell(2, 5) == 2 && FullMapConfig.StageOfCell(9, 9) == 2, "8 × 8 = 2단계");
            Check(FullMapConfig.StageOfCell(1, 1) == 3 && FullMapConfig.StageOfCell(10, 6) == 3, "10 × 10 = 3단계");
            Check(config.DockCap(WallMount.North, 1) == 2 && config.DockCap(WallMount.North, 3) == 6, "하차 2 → 6");
            Check(config.DockCap(WallMount.South, 1) == 4 && config.DockCap(WallMount.South, 2) == 6 && config.DockCap(WallMount.South, 3) == 8, "상차 4 → 6 → 8");
            Check(config.StaffCap(StaffRole.Unload, false, false) == 10, "하차 알바 10");
            Check(config.StaffCap(StaffRole.Sort, false, false) == 10 && config.StaffCap(StaffRole.Pick, false, false) == 10, "보관 · 상차 알바 10");
            Check(config.StaffCap(StaffRole.Scan, true, true) == 0, "분류 알바 0");
            Check(config.StaffCap(StaffRole.Sort, true, true) == 30 && config.StaffCap(StaffRole.Pick, true, true) == 30, "메인 10 + 냉동 10 + 온실 10");
            Check(config.BranchFor(0.1f, true, true) == CargoBranch.Cold && config.BranchFor(0.3f, true, true) == CargoBranch.Green && config.BranchFor(0.5f, true, true) == CargoBranch.Main, "냉동 20% · 온실 20%");
            Check(config.BranchFor(0.1f, false, false) == CargoBranch.Main && config.BranchFor(0.3f, true, false) == CargoBranch.Main && config.BranchFor(0.1f, false, true) == CargoBranch.Main, "안 열린 창고 상자는 안 나옴");
            CheckZones();
            Check(Orders.Order.Bonus(10, 0.5f) == 5 && Orders.Order.Bonus(10, 0f) == 0, "창고 상자 값 1.5배");
            for (var i = 1; i < config.SorterSteps.Length; i++) Check(config.SorterSteps[i] >= config.SorterSteps[i - 1] * 1.6f, $"분류기 부품 {i}개: 눈에 띄게(1.6배 이상) 빨라짐");
            var zone = new Rect(60f, -66f, 12f, 12f);
            Check(FullMapConfig.StraddlesZone(new Rect(66f, -60f, 12f, 12f), zone), "구역에 걸친 랜드마크는 사무실을 막음");
            Check(!FullMapConfig.StraddlesZone(new Rect(62f, -64f, 2f, 2f), zone), "구역 안 오브젝트는 함께 옮겨짐");
            Check(!FullMapConfig.StraddlesZone(new Rect(72f, -60f, 4f, 4f), zone), "맞닿기만 한 것은 안 막음");
            Object.DestroyImmediate(config);
            CheckFan();
            CheckCastle();
            if (failed == 0) Debug.Log("[전체 맵] 자가 점검 통과");
        }

        /// <summary>부채꼴 구역 (`FanSectors`): 구역마다 건물과 고른 자리가 제 구역 · 부지 안에 있다.</summary>
        static void CheckFan()
        {
            var at = new[] { new Vector3(48f, 0f, -48f), new Vector3(72f, 0f, -48f), new Vector3(72f, 0f, -39f), new Vector3(72f, 0f, -60f), new Vector3(48f, 0f, -60f), new Vector3(60f, 0f, -57f), new Vector3(48f, 0f, -39f) };
            var fan = new Site.FanSectors(new Vector3(60f, 0f, -48f), at);
            var sum = 0f;
            for (var i = 0; i < at.Length; i++)
            {
                sum += fan.Angle(i, 1f) - fan.Angle(i, 0f);
                Check(fan.ZoneAt(at[i]) == i, $"구역 {i}의 건물이 제 부채꼴 안");
                for (var u = 0f; u <= 1f; u += 0.25f)
                    for (var v = 0f; v <= 1f; v += 0.5f)
                    {
                        var spot = fan.Spot(i, u, v, 8.5f, 3f);
                        Check(fan.ZoneAt(spot) == i && Site.FanSectors.Site.Contains(new Vector2(spot.x, spot.z)), $"구역 {i}의 자리 {spot}가 제 부채꼴 · 부지 안");
                    }
            }
            Check(Mathf.Abs(sum - Mathf.PI * 2f) < 0.001f, "부채꼴을 모두 더하면 한 바퀴");
        }

        /// <summary>성 단계 배치표(`CastleStages`): 카탈로그에 있고, 땅 안이고, 서로 · 사장실 · 레일과 안 겹친다.</summary>
        static void CheckCastle()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ObjectCatalog>("Assets/Data/Castle/ObjectCatalog_Castle.asset");
            int Count(string id) => Site.CastleStages.Spots(3).FindAll(s => s.Id == id).Count;
            Check(Count("ShelfBrown") == 18 && Count("ShelfBlue") == 12 && Count("ShelfPurple") == 12 && Count("ShelfGreen") == 6 && Count("ShelfCold") == 0 && Count("ShelfWarm") == 0, "선반 48 나누기 (냉동 · 온기는 작업장 조합대에서 바로 트럭으로)");
            Check(Count("LoadBrown") == 2 && Count("LoadBlue") == 1 && Count("LoadPurple") == 1 && Count("LoadGreen") == 1 && Count("LoadCold") == 2 && Count("LoadWarm") == 2, "상차 9 나누기");
            var companies = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset").Companies;
            Check(companies.Count == 6 && companies[4].Weight == 0 && companies[5].Weight == 0, "냉동 · 온실은 하차로 안 들어옴");
            Check(AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/GameDatabase.asset").Companies.Count == 4, "Game 데이터는 그대로");
            Rect small = Site.CastleStages.WebLand(2), wide = Site.CastleStages.WebLand(3);
            Check(wide.Contains(small.min) && wide.Contains(small.max), "3단계 작업장 땅이 2단계 땅을 품음 (놓은 작업대가 따라옴)");
            Check(small.Contains(Site.CastleStages.WebPads.min) && small.Contains(Site.CastleStages.WebPads.max), "발판 자리가 작업장 땅 안");
            var benches = catalog.Objects.Where(d => !string.IsNullOrEmpty(d.home)).ToArray();
            Check(benches.Length == 4 && benches.All(d => catalog.Get(d.home) != null && d.prefab.GetComponent<Site.PlacedObject>().Id == d.id && d.icon != null), "작업대 4종 (냉동 · 온기마다 개봉대 · 조합대)");
            for (var stage = 1; stage <= Site.CastleStages.Count; stage++)
            {
                var cells = Site.CastleStages.Cells(stage);
                var land = Rect.MinMaxRect(cells.xMin * 12f - 6f, -(cells.yMax - 2) * 12f - 6f, (cells.xMax - 1) * 12f + 6f, -(cells.yMin - 1) * 12f + 6f);
                var taken = new System.Collections.Generic.List<(string name, Rect rect)>();
                for (var room = 0; room < stage; room++)
                {
                    var cell = Site.CastleStages.RoomCell(stage, room);
                    taken.Add((Site.CastleStages.Rooms[room], new Rect(cell.x * 12f - 6f, -(cell.y - 1) * 12f - 6f, 12f, 12f)));
                }
                var spots = Site.CastleStages.Spots(stage);
                var castle = spots.Find(s => s.Id == Site.CastleStages.Castle).At;
                taken.Add(("대포", new Rect(castle.x - 4.2f - 1.5f, castle.z + 4.2f - 1.5f, 3f, 3f))); // `CannonShow.cannonOffset` 기본값. 성과는 여유 자리(14m) 안에서 일부러 붙인다 — 성 몸통은 지름 6.2m까지
                if (stage == Site.CastleStages.Count)
                {
                    spots.AddRange(Site.CastleStages.Stations);
                    var rail = Site.CastleStages.Rail;
                    for (var i = 0; i < rail.Length; i++)
                    {
                        Vector2 from = rail[i], to = rail[(i + 1) % rail.Length];
                        taken.Add(($"레일 {i}", Rect.MinMaxRect(Mathf.Min(from.x, to.x) - 0.5f, Mathf.Min(from.y, to.y) - 0.5f, Mathf.Max(from.x, to.x) + 0.5f, Mathf.Max(from.y, to.y) + 0.5f)));
                    }
                }
                if (stage == Site.CastleStages.Count) CheckPlatforms(taken);
                foreach (var spot in spots)
                {
                    var def = catalog.Get(spot.Id);
                    Check(def != null, $"{stage}단계 {spot.Id}가 카탈로그에 있음");
                    if (def == null) continue;
                    Check(def.prefab.GetComponent<Site.PlacedObject>() is not { } placed || placed.Id == spot.Id, $"{spot.Id} 프리팹의 ID가 카탈로그와 같음");
                    var rect = Taken(spot, def, stage);
                    var inner = new Rect(rect.min + Vector2.one * 0.05f, rect.size - Vector2.one * 0.1f); // 맞닿는 것은 괜찮다
                    Check(land.Contains(inner.min) && land.Contains(inner.max), $"{stage}단계 {spot.Id} ({spot.X}, {spot.Z})가 땅 안");
                    foreach (var other in taken)
                        Check(!other.rect.Overlaps(inner) || other.name == "대포" && spot.Id == Site.CastleStages.Castle || other.name.StartsWith("레일") && System.Array.IndexOf(Site.CastleStages.Stations, spot) >= 0, $"{stage}단계 {spot.Id} ({spot.X}, {spot.Z})와 {other.name}이 안 겹침");
                    taken.Add(($"{spot.Id} ({spot.X}, {spot.Z})", rect));
                }
            }
        }

        /// <summary>그 단계에 차지하는 바닥: 큰 냉장고 · 온장고는 작업장 땅 전체 (플레이어가 어디든 작업대를 놓는다), 나머지는 몸체.</summary>
        static Rect Taken(Site.CastleStages.Spot spot, ObjectDefinition def, int stage)
        {
            if (spot.Id is Site.CastleStages.Cold or Site.CastleStages.Warm)
            {
                var land = Site.CastleStages.WebLand(stage);
                return new Rect(land.position + new Vector2(spot.X, spot.Z), land.size);
            }
            var size = def.body;
            if (Mathf.Abs(Mathf.Sin(spot.Yaw * Mathf.Deg2Rad)) > 0.5f) size = new Vector2(size.y, size.x);
            return new Rect(new Vector2(spot.X, spot.Z) - size * 0.5f, size);
        }

        /// <summary>역마다 서는 자리(레일 가운데에서 1.6 ~ 3.0m, 길이 8m)가 다른 배치물 · 승강장 · 레일과 안 겹친다. 배치물은 부른 쪽이 이 자리와 견준다.</summary>
        static void CheckPlatforms(System.Collections.Generic.List<(string name, Rect rect)> taken)
        {
            var stations = Site.CastleStages.Stations;
            Check(Site.CastleStages.StationZones.Length == stations.Length, "역마다 구역");
            var castle = AssetDatabase.LoadAssetAtPath<FullMapConfig>("Assets/Data/Castle/FullMapConfig_Castle.asset");
            Check(castle.StaffCap(StaffRole.Unload, true, false) == 10 && castle.StaffCap(StaffRole.Unload, true, true) == 20, "성 하차 알바 10 → 20");
            var station = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Full/RailStation.prefab");
            var zone = station.GetComponentInChildren<Rail.PlatformZone>(true);
            Check(zone != null && zone.Size == new Vector2(8f, 1.4f) && zone.GetComponentsInChildren<WorkSlot>(true).Length == 7, "승강장 존 8 × 1.4m, 자리 7개"); // Slots는 다시 컴파일한 에디터에서 빈 목록으로 남을 수 있다
            Check(Rail.RailLoop.TryBuild(Site.CastleStages.Rail, out var loop, out _), "성 레일");
            var rects = new System.Collections.Generic.List<(string name, Rect rect)>();
            foreach (var spot in stations)
            {
                loop.Sample(loop.Nearest(spot.At), out var rail, out _);
                var away = (spot.At - rail).normalized;
                var size = Mathf.Abs(away.x) > 0.5f ? new Vector2(1.4f, 8f) : new Vector2(8f, 1.4f);
                var center = rail + away * 2.3f;
                var rect = new Rect(new Vector2(center.x, center.z) - size * 0.5f, size);
                var inner = new Rect(rect.min + Vector2.one * 0.05f, rect.size - Vector2.one * 0.1f);
                foreach (var other in taken) Check(!other.rect.Overlaps(inner), $"승강장 ({spot.X}, {spot.Z})와 {other.name}이 안 겹침");
                foreach (var other in rects) Check(!other.rect.Overlaps(inner), $"승강장 ({spot.X}, {spot.Z})와 {other.name}이 안 겹침");
                rects.Add(($"승강장 ({spot.X}, {spot.Z})", rect));
            }
            foreach (var spot in Site.CastleStages.Spots(Site.CastleStages.Count))
            {
                var def = AssetDatabase.LoadAssetAtPath<ObjectCatalog>("Assets/Data/Castle/ObjectCatalog_Castle.asset").Get(spot.Id);
                var rect = Taken(spot, def, Site.CastleStages.Count);
                var body = new Rect(rect.min + Vector2.one * 0.05f, rect.size - Vector2.one * 0.1f);
                foreach (var platform in rects) Check(!platform.rect.Overlaps(body), $"{spot.Id} ({spot.X}, {spot.Z})와 {platform.name}이 안 겹침");
            }
        }

        /// <summary>보관 알바를 구역에 나누는 규칙 (`StaffZones.Split`). 배열 = 분류기 · 아래 · 가운데 · 온실 · 냉동.</summary>
        static void CheckZones()
        {
            int[] Split(int workers, params int[] backlog)
            {
                var result = new int[backlog.Length];
                Staff.StaffZones.Split(workers, backlog, result);
                return result;
            }
            bool Same(int[] a, params int[] b) => System.Linq.Enumerable.SequenceEqual(a, b);
            Check(Same(Split(5, 0, 0, 0, 0, 0), 2, 2, 1, 0, 0), "모자라면 분류기 → 아래 → 가운데 순");
            Check(Same(Split(10, 90, 0, 0, 0, 0), 2, 2, 2, 2, 2), "밀려 있어도 구역마다 2명부터");
            Check(Same(Split(20, 100, 0, 0, 0, 0), 12, 2, 2, 2, 2), "남는 알바는 밀린 구역으로");
            Check(Same(Split(36, 0, 0, 0, 0, 0), 8, 7, 7, 7, 7), "안 밀렸으면 고르게");
            Check(Same(Split(0, 5, 5), 0, 0), "알바 0명");
            int[] Order(int turn, params int[] backlog) { var r = new int[backlog.Length]; Staff.StaffZones.Order(backlog, turn, r); return r; }
            Check(Same(Order(0, 9, 9, 9), 0, 1, 2) && Same(Order(1, 9, 9, 9), 1, 2, 0), "사람이 모자라면 맡는 구역을 돌아가며");
            Check(Same(Order(1, 9, 0, 9), 2, 0, 1), "밀린 상자가 없는 구역은 맨 뒤로");
        }

        static void Check(bool ok, string what)
        {
            if (ok) return;
            failed++;
            Debug.LogError($"[전체 맵] 자가 점검 실패 — {what}");
        }
    }
}
