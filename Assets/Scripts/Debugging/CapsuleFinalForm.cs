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

        [VContainer.Inject] CapsuleMap map;
        [VContainer.Inject] SiteGrid grid;
        [VContainer.Inject] Areas areas;
        [VContainer.Inject] GameDatabase database;
        [VContainer.Inject] LevelProgress level;
        [VContainer.Inject] PlayerUpgrades upgrades;
        [VContainer.Inject] TutorialProgress tutorial;
        [VContainer.Inject] Economy.PartService parts;
        [VContainer.Inject] UI.ObjectPlacer placer;
        [VContainer.Inject] StaffService staff;
        [VContainer.Inject] Characters.PlayerMover mover;

        // R14: 원본 정적 Instance → 캡슐 씬 스코프(`App.CapsuleLifetimeScope`)가 주입
        IEnumerator Start()
        {
            while (grid.OpenedCells.Count == 0 || !tutorial.CanSkip) yield return null;
            yield return null; // 시작 세트 · 튜토리얼이 첫 프레임에 깔린 뒤

            level.ReachLevel(level.MaxLevel); // LevelUpNow는 장도 넓힌다 — 씬 배치(3 × 3)를 지키려고 레벨만
            var player = database.Player;
            upgrades.Restore(player.CarrySteps.Length, player.SpeedSteps.Length);
            upgrades.RestoreTrucks(new[] { player.OutboundTruckMax[player.OutboundTruckMax.Length - 1], 18 }, new[] { player.TruckSteps.Length, player.TruckSteps.Length }); // 상 · 하차 트럭 최대 (DebugMenu.FinalForm과 같은 수)
            tutorial.SkipAll();
            StartSequence.ReleaseTutorial(parts); // 트럭 · 파트 시계 시작 (튜토리얼 끝과 같음)

            // 시작 칸 = 레이아웃 1장 전부 (씬에 미리 놓인 3 × 3 + 2층 북쪽 줄 · 1층 남쪽 줄 — 2층 6칸 · 1층 9칸)
            foreach (var placement in database.Site.Modules)
            {
                if (placement.stage == 1 && !grid.IsUnlocked(placement.id)) grid.Unlock(placement.id);
            }

            var unload = placer.DebugPlaceAt("Unload", unloadAt, 0f); // 하차 = 왼쪽 벽(0), 상차 = 오른쪽 벽(180) — DebugMenu.FinalForm과 같음
            if (unload != null && map != null) unload.transform.position += Vector3.up * map.UpperHeight;
            var load = placer.DebugPlaceAt(loadId, loadAt, 180f);
            var shelves = Module("Module_Empty_R3C3") is { } room ? placer.DebugFill(new[] { "ShelfBrown", "ShelfBlue" }, new[] { 2, 2 }, areas.Of(room)) : 0;
            grid.NotifyMoved(); // 벽 · 알바 길찾기 다시

            if (staff != null)
            {
                Hire(StaffRole.Unload, unloadStaff);
                Hire(StaffRole.Scan, scanStaff);
                Hire(StaffRole.Sort, sortStaff);
                Hire(StaffRole.Pick, pickStaff);
            }
            MovePlayer(playerStart);
            Debug.Log($"[CapsuleFinalForm] Lv.{level.Level.CurrentValue} · 하차장 {(unload != null ? unload.transform.position.ToString() : "못 놓음")} · 상차장 {(load != null ? load.transform.position.ToString() : "못 놓음")} · 선반 {shelves} · 알바 {(staff != null ? staff.Workers.Count : 0)}");
        }

        SiteModule Module(string name)
        {
            foreach (var entry in grid.Entries)
            {
                if (entry.instance != null && entry.instance.name == name) return entry.instance;
            }
            return null;
        }

        void Hire(StaffRole role, int count)
        {
            for (var i = 0; i < count; i++) staff.Spawn(role);
        }

        void MovePlayer(Vector3 point)
        {
            if (mover == null) return;
            var controller = mover.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            mover.transform.position = point;
            if (controller != null) controller.enabled = true;
        }
    }
}
