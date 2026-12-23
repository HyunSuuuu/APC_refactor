using System.Collections;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Staff;
using UnityEngine;

namespace APC.Debugging
{
    /// <summary>
    /// 캡슐토이 시험 맵(NewGame 전용, 문서 `Document/Capsule`) 시작 = 튜토리얼 · 열림 안내 모두 건너뛴 최종 형태(최대 레벨 · 플레이어 강화 최대).
    /// 부지는 씬 배치(3 × 3, 맨 위 행 = 2층) 그대로 두고 핵심 루프만 놓는다: 2층 = 하차장(왼쪽 벽) + 하차 알바, 1층 = 상차장(오른쪽 벽) · 선반 + 까기 · 보관 · 상차 알바.
    /// 플레이어는 사장실에서 시작. 자리 · 인원 `임시`.
    /// </summary>
    public sealed class CapsuleFinalForm : MonoBehaviour
    {
        [SerializeField] Vector3 playerStart = new(12f, 0.1f, -13f);
        [SerializeField, Tooltip("하차장 (2층 왼쪽 벽) — 1층 높이에 놓고 2층으로 올린다")] Vector3 unloadAt = new(12f, 0f, 0f);
        [SerializeField, Tooltip("상차장 (1층 오른쪽 벽, 빨강)")] Vector3 loadAt = new(40f, 0f, -24f);
        [SerializeField] string loadId = "LoadBrown";
        [SerializeField] int unloadStaff = 2;
        [SerializeField] int scanStaff = 1;
        [SerializeField] int sortStaff = 2;
        [SerializeField] int pickStaff = 2;

        IEnumerator Start()
        {
            var map = CapsuleMap.Instance;
            while (GameManager.Instance == null || SiteGrid.Instance == null || SiteGrid.Instance.OpenedCells.Count == 0 || UI.TutorialGuide.Instance == null) yield return null;
            yield return null; // 시작 세트 · 튜토리얼이 첫 프레임에 깔린 뒤

            var gm = GameManager.Instance;
            var tutorial = UI.TutorialGuide.Instance;
            tutorial.Stop();
            gm.Level.ReachLevel(gm.Level.MaxLevel); // LevelUpNow는 장도 넓힌다 — 씬 배치(3 × 3)를 지키려고 레벨만
            var player = gm.Database.Player;
            gm.Upgrades.Restore(player.CarrySteps.Length, player.SpeedSteps.Length);
            gm.Upgrades.RestoreTrucks(new[] { player.OutboundTruckMax[player.OutboundTruckMax.Length - 1], 18 }, new[] { player.TruckSteps.Length, player.TruckSteps.Length }); // 상 · 하차 트럭 최대 (DebugMenu.FinalForm과 같은 수)
            tutorial.SkipGuides();
            StartSequence.ReleaseTutorial(); // 트럭 · 파트 시계 시작 (튜토리얼 끝과 같음)

            // 시작 칸 = 레이아웃 1장 전부 (씬에 미리 놓인 3 × 3 + 2층 북쪽 줄 · 1층 남쪽 줄 — 2층 6칸 · 1층 9칸)
            var grid = SiteGrid.Instance;
            foreach (var placement in gm.Database.Site.Modules)
            {
                if (placement.stage == 1 && !grid.IsUnlocked(placement.id)) grid.Unlock(placement.id);
            }

            var unload = UI.ObjectPlacer.DebugPlaceAt("Unload", unloadAt, 0f); // 하차 = 왼쪽 벽(0), 상차 = 오른쪽 벽(180) — DebugMenu.FinalForm과 같음
            if (unload != null && map != null) unload.transform.position += Vector3.up * map.UpperHeight;
            var load = UI.ObjectPlacer.DebugPlaceAt(loadId, loadAt, 180f);
            var shelves = UI.ObjectPlacer.DebugFill(new[] { "ShelfBrown", "ShelfBlue" }, new[] { 2, 2 }, Module("Module_Empty_R3C3"));
            grid.NotifyMoved(); // 벽 · 알바 길찾기 다시

            var staff = StaffService.Instance;
            if (staff != null)
            {
                Hire(staff, StaffRole.Unload, unloadStaff);
                Hire(staff, StaffRole.Scan, scanStaff);
                Hire(staff, StaffRole.Sort, sortStaff);
                Hire(staff, StaffRole.Pick, pickStaff);
            }
            MovePlayer(playerStart);
            Debug.Log($"[CapsuleFinalForm] Lv.{gm.Level.Level.CurrentValue} · 하차장 {(unload != null ? unload.transform.position.ToString() : "못 놓음")} · 상차장 {(load != null ? load.transform.position.ToString() : "못 놓음")} · 선반 {shelves} · 알바 {(staff != null ? staff.Workers.Count : 0)}");
        }

        static SiteModule Module(string name)
        {
            foreach (var entry in SiteGrid.Instance.Entries)
            {
                if (entry.instance != null && entry.instance.name == name) return entry.instance;
            }
            return null;
        }

        static void Hire(StaffService staff, StaffRole role, int count)
        {
            for (var i = 0; i < count; i++) staff.Spawn(role);
        }

        static void MovePlayer(Vector3 point)
        {
            var mover = FindFirstObjectByType<Characters.PlayerMover>();
            if (mover == null) return;
            var controller = mover.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            mover.transform.position = point;
            if (controller != null) controller.enabled = true;
        }
    }
}
