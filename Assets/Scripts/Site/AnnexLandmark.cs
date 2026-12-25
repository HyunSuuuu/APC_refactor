using System.Collections;
using APC.Data;
using APC.Logistics;
using APC.Rail;
using APC.Workshop;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 냉동 · 온실 창고 (전체 맵, GDD 13.1): 기차 → 냉동 → 온실 차례로 연다. 열리면 자기 분류기가 켜지고, 메인 분류기 옆에 창고행 자리가 생기고,
    /// 트럭에 그 상자가 섞여 온다. 창고에서 나뉜 상자는 값을 더 받는다.
    /// 성 맵 (2026-12-25 사용자): 큰 냉장고 · 온장고이자 거미줄 작업장(`StationWeb`)의 가운데 — 기차 없이 냉장고부터 열고, 발판으로 갈래와 벨트를 하나씩 더 산다.
    /// </summary>
    [RequireComponent(typeof(LandmarkSorter))]
    public sealed class AnnexLandmark : LockedLandmark
    {
        [VContainer.Inject] Core.Registry<LandmarkSorter> sorters;
        [VContainer.Inject] SiteExpansion siteExpansion;
        LandmarkSorter sorter;
        StationWeb web; // 거미줄 작업장이 아니면 null (`NewGame_Teams`)
        LockedLandmark before;

        CargoBranch Branch => sorter.Branch;
        protected override string Title => web != null ? $"{web.DisplayName} 열기" : Branch == CargoBranch.Cold ? "냉동 창고 열기" : Config.Castle ? "보온 창고 열기" : "온실 창고 열기";
        protected override int Price => Config.AnnexPrice(Branch);

        void Awake()
        {
            sorter = GetComponent<LandmarkSorter>(); // 프리팹에서 꺼져 있다 — 켜지면 열린 것
            TryGetComponent(out web);
        }

        protected override bool Ready
        {
            get
            {
                if (web != null && Branch == CargoBranch.Cold) return true; // 상자를 걸어서 나른다 — 기차는 나중에
                if (before == null)
                {
                    if (Branch == CargoBranch.Cold) before = FindFirstObjectByType<TrainLandmark>();
                    else foreach (var other in FindObjectsByType<AnnexLandmark>(FindObjectsSortMode.None)) if (other != this) before = other;
                }
                return before != null && before.Unlocked;
            }
        }

        protected override void Opened()
        {
            sorter.enabled = true;
            foreach (var line in LandmarkSorter.Of(sorters, CargoBranch.Main).Lines) if (line.Kind == StorageKind.Transfer && line.IntakeOrigin == LandmarkSorter.OriginOf(Branch)) line.transform.parent.gameObject.SetActive(true);
            if (web == null) return;
            web.Open(Config.WebFreeSpokes);
            StartCoroutine(SellSpokes());
            StartCoroutine(SellBelts());
        }

        // 발판 자리: 0 = 열기, 1 ~ = 갈래 끝, 그 뒤 = 갈래 바깥쪽(벨트)
        IEnumerator SellSpokes()
        {
            for (var i = Config.WebFreeSpokes; i < web.Spokes.Count; i++)
            {
                var (index, spoke) = (i, web.Spokes[i]);
                yield return new WaitUntil(() => siteExpansion.Stage.CurrentValue >= spoke.stage);
                SpawnPad(1 + index, $"{spoke.station.DisplayName} +1", Config.WebSpokePrice(index), () => web.GrowNext(index));
                yield return new WaitUntil(() => spoke.Open);
            }
        }

        IEnumerator SellBelts()
        {
            for (var i = 0; i < web.Spokes.Count; i++)
            {
                var (index, spoke) = (i, web.Spokes[i]);
                yield return new WaitUntil(() => spoke.Open);
                SpawnPad(1 + web.Spokes.Count + index, "벨트 잇기", Config.WebBeltPrice, () => web.AddBelt(index));
                yield return new WaitUntil(() => spoke.Belted);
            }
        }

        protected override void Maxed()
        {
            if (web != null) web.DebugMax();
        }
    }
}
