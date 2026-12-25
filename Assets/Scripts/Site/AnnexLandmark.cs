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
    /// 성 맵 (2026-12-25 사용자): 큰 냉장고 · 온장고이자 작업장(`StationWeb`)의 가운데 — 기차 없이 냉장고부터 열고, 건물 앞 발판에서 작업대와 벨트를 하나씩 더 산다.
    /// 작업대를 받으면 배치 화면이 열려 플레이어가 둘레 땅에 직접 놓는다.
    /// </summary>
    [RequireComponent(typeof(LandmarkSorter))]
    public sealed class AnnexLandmark : LockedLandmark
    {
        [VContainer.Inject] Core.Registry<LandmarkSorter> sorters;
        [VContainer.Inject] SiteExpansion siteExpansion;
        [VContainer.Inject] ObjectInventory inventory;
        [VContainer.Inject] IObjectPlacing placing;
        LandmarkSorter sorter;
        StationWeb web; // 둘레에 작업대를 놓는 작업장이 아니면 null (`NewGame_Teams`)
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
            web.Open();
            var spot = 1; // 발판 자리: 0 = 열기, 그다음 = 작업대 종류마다 하나, 마지막 = 벨트
            foreach (var offer in Config.WebBenches)
            {
                inventory.Add(web.BenchId(offer.kind)); // 종류마다 하나는 공짜
                StartCoroutine(SellBench(spot++, offer));
            }
            StartCoroutine(SellBelt(spot));
            StartCoroutine(Place(web.BenchId(Config.WebBenches[0].kind)));
        }

        IEnumerator SellBench(int spot, WebBench offer)
        {
            var id = web.BenchId(offer.kind);
            while (true)
            {
                yield return new WaitUntil(() => inventory.Owned(id) < offer.Most(siteExpansion.Stage.CurrentValue));
                var sold = false;
                SpawnPad(spot, $"{Database.Objects.Get(id).displayName} +1", offer.PriceAfter(inventory.Owned(id)), () => sold = true);
                yield return new WaitUntil(() => sold);
                inventory.Add(id);
                yield return Place(id);
            }
        }

        IEnumerator SellBelt(int spot)
        {
            while (true)
            {
                yield return new WaitUntil(() => web.Belts < web.BenchCount);
                var sold = false;
                SpawnPad(spot, "벨트 잇기", Config.WebBeltPrice, () => sold = true);
                yield return new WaitUntil(() => sold);
                web.AddBelt();
            }
        }

        /// <summary>발판이 사라진 뒤 배치 화면을 연다 — 플레이어가 원하는 자리에 놓는다.</summary>
        IEnumerator Place(string id)
        {
            yield return new WaitForSeconds(0.5f);
            placing.OpenWorkshop(web, id);
        }

        protected override void Maxed()
        {
            if (web != null) web.DebugMax(Config.WebBenches);
        }
    }
}
