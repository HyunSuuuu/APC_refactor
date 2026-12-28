using APC.Data;
using APC.Logistics;
using APC.Rail;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 냉동 · 온실 창고 (전체 맵, GDD 13.1): 기차 → 냉동 → 온실 차례로 연다. 열리면 자기 분류기가 켜지고, 메인 분류기 옆에 창고행 자리가 생기고,
    /// 트럭에 그 상자가 섞여 온다. 창고에서 나뉜 상자는 값을 더 받는다.
    /// </summary>
    [RequireComponent(typeof(LandmarkSorter))]
    public sealed class AnnexLandmark : LockedLandmark
    {
        [VContainer.Inject] Core.Registry<LandmarkSorter> sorters;
        LandmarkSorter sorter;
        LockedLandmark before;

        CargoBranch Branch => sorter.Branch;
        protected override string Title => Branch == CargoBranch.Cold ? "냉동 창고 열기" : Config.Castle ? "보온 창고 열기" : "온실 창고 열기";
        protected override int Price => Config.AnnexPrice(Branch);
        protected override string OpenedMessage => Branch == CargoBranch.Cold ? "냉동 창고가 열렸어요." : Config.Castle ? "보온 창고가 열렸어요." : "온실 창고가 열렸어요.";

        void Awake() => sorter = GetComponent<LandmarkSorter>(); // 프리팹에서 꺼져 있다 — 켜지면 열린 것

        protected override bool Ready
        {
            get
            {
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
        }
    }
}
