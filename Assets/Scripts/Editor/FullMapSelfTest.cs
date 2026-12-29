using APC.Data;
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
        static void Run()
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
            CheckCenter();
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

        /// <summary>새 물류센터 설정. 배치 · 겹침 · 막힌 자리는 EditMode 테스트 `CenterLayoutTests`가 본다.</summary>
        static void CheckCenter()
        {
            Check(AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset").Companies.Count == 4, "새 물류센터 상자 색 4가지");
            Check(AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/GameDatabase.asset").Companies.Count == 4, "Game 데이터는 그대로");
            var zone = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Full/RailStation.prefab").GetComponentInChildren<Rail.PlatformZone>(true);
            Check(zone != null && zone.Size == new Vector2(8f, 1.4f) && zone.Slots.Length == 7, "승강장 존 8 × 1.4m, 자리 7개");
        }

        /// <summary>보관 알바를 구역에 나누는 규칙 (`StaffZones.Split`). 배열 = 구역 순서.</summary>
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
