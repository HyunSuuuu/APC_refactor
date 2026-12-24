using System.Collections;
using APC.Core;
using APC.Data;
using APC.Economy;
using APC.Staff;
using UnityEngine;
using VContainer;

namespace APC.Debugging
{
    /// <summary>
    /// 타이쿤 시험 씬(`TycoonTest.unity`, 메뉴 APC > Test > Build Tycoon 15x15) 전용: 시작하면 하차 · 상차 파트를 둘 다 열고(정산 없음),
    /// 모든 회사가 열리는 레벨까지 올린다. 알바는 기본 0명 — 고용 탭(시작 돈 지급)이나 DEBUG 메뉴 Staff 버튼으로 직접 뽑는다.
    /// 인스펙터에서 직무별 수를 넣으면 시작할 때 그만큼 자동으로 뽑는다 (고용금 · 최대 인원 무시). Game 씬에는 두지 않는다.
    /// </summary>
    public sealed class TycoonTest : MonoBehaviour
    {
        [Inject] APC.Core.PlayerUpgrades upgrades; // R2-5
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [SerializeField, Min(1)] int targetLevel = 5;
        [SerializeField, Min(0), Tooltip("시작 때 지갑에 넣는 돈 — 고용 탭에서 직접 뽑기용")] int startCash = 100000;
        [SerializeField, Min(0)] int unload;
        [SerializeField, Min(0), Tooltip("스캔 직무 (M24 — 하차 → 스캔 팔레트 → 색 라인)")] int scan;
        [SerializeField, Min(0)] int sort;
        [SerializeField, Min(0)] int pick;
        [SerializeField, Min(0)] int forklift;
        [SerializeField, Min(0f), Tooltip("알바 한 명씩 나오는 간격 (초) — 생성 지점에 한꺼번에 몰리지 않게")] float spawnInterval = 0.1f;

        IEnumerator Start()
        {
            PartService.AlwaysOpen = true;
            Logistics.InboundQueue.FillAtOnce = true; // 줄(칸마다 5대)을 바로 채우고 빠지면 바로 보충 (2026-11-25)
            var level = levelProgress;
            while (level.Level.CurrentValue < targetLevel && !level.IsMax) level.LevelUpNow(DebugServices.Get<APC.Site.SiteExpansion>());
            wallet.Add(startCash);
            // 상차 트럭은 사야 온다 — 최대 대수 · 최대 단계 (DebugMenu [최종 형태]와 같음, M56-5)
            var player = database.Player;
            upgrades.RestoreTrucks(new[] { player.OutboundTruckMax[player.OutboundTruckMax.Length - 1], 18 }, new[] { player.TruckSteps.Length, 4 }); // 하차 18 = 엑셀 Lv.15 하차 트럭 최대

            // 알바 명단 · 부지가 생길 때까지 — 첫 생성이 A* 격자를 굽는다 (StaffNav.Ensure, 2026-11-26 NavMesh 삭제)
            yield return new WaitUntil(() => staffService != null && siteGrid != null);
            var wait = new WaitForSeconds(spawnInterval);
            foreach (var (role, count) in new[] { (StaffRole.Unload, unload), (StaffRole.Scan, scan), (StaffRole.Sort, sort), (StaffRole.Pick, pick), (StaffRole.Sort, forklift) }) // 지게차 = 열쇠 받은 보관 (M50-1)
            {
                for (var i = 0; i < count; i++)
                {
                    staffService.Spawn(role);
                    yield return wait;
                }
            }
            if (staffService.Workers.Count > 0) GameLog.Info($"[TycoonTest] 알바 {staffService.Workers.Count}명");
        }
    }
}
