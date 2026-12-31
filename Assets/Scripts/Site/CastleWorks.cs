using APC.Core;
using APC.Logistics;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 분류기 부품 (GDD 7.3, 옛 구역 건물 강화까지 — N2-5에서 분류기만 남김): 강화 단계와 첫 톱니바퀴.
    /// 톱니바퀴는 분류기를 놓으면 공짜로 나와 들고 가 끼우고, 그다음 단계는 분류기 원형 메뉴(`BuildingMenu`)에서 사는 즉시 오른다 (2026-12-29 사용자 — 엔진 · 로켓 모양 없앰).
    /// 전체 맵 씬 스코프에만 있고 Game 씬은 null — 부르는 쪽이 null이면 강화 없음(배율 1).
    /// </summary>
    public sealed class CastleWorks
    {
        readonly FullMap fullMap;
        readonly Registry<LandmarkSorter> sorters;
        readonly Wallet wallet;
        MachinePart waiting; // 나왔는데 아직 안 끼운 톱니바퀴

        public CastleWorks(FullMap fullMap, Registry<LandmarkSorter> sorters, Wallet wallet)
        {
            this.fullMap = fullMap;
            this.sorters = sorters;
            this.wallet = wallet;
        }

        /// <summary>분류기 강화 단계 (0 = 톱니바퀴 끼우기 전 ~ 3).</summary>
        public int SorterLevel { get; private set; }

        public float SorterScale => fullMap.Config.Castle ? fullMap.Config.SorterSteps[SorterLevel] : 1f;

        int[] Prices => fullMap.Config.SorterPartPrices;

        /// <summary>끝까지 강화했나.</summary>
        public bool SorterMaxed => SorterLevel >= Prices.Length;

        /// <summary>톱니바퀴가 나왔는데 아직 안 끼웠나.</summary>
        public bool PartWaiting => waiting != null;

        /// <summary>다음 단계 값.</summary>
        public int NextPartPrice => SorterMaxed ? 0 : Prices[SorterLevel];

        /// <summary>다음 단계를 산다 (바로 오른다). 돈이 모자라거나 살 차례가 아니면 false.</summary>
        public bool TryBuyPart()
        {
            if (SorterMaxed || PartWaiting || SorterLevel == 0 || !wallet.TrySpend(NextPartPrice)) return false;
            SorterLevel++;
            return true;
        }

        /// <summary>분류기를 처음 놓았다: 톱니바퀴가 공짜로 나온다. 여러 번 불러도 하나만.</summary>
        public void DropFirstPart()
        {
            if (SorterLevel != 0 || PartWaiting) return;
            var go = new GameObject("MachinePart");
            waiting = go.AddComponent<MachinePart>();
            Spawn.Inject(go);
            waiting.Setup(() => LandmarkSorter.Of(sorters, Data.CargoBranch.Main) is { } sorter ? sorter.transform : null, () => SorterLevel++);
        }

        /// <summary>디버그 [최종 형태]: 남은 톱니바퀴를 치우고 끝까지 강화한 것으로.</summary>
        public void DebugMax() => DebugFit(Prices.Length);

        /// <summary>디버그 [구간 건너뛰기]: 나와 있는 톱니바퀴를 치우고 이 단계로.</summary>
        public void DebugFit(int count)
        {
            if (waiting != null) UnityEngine.Object.Destroy(waiting.gameObject);
            SorterLevel = count;
        }

        // ── 부품 (`MachinePart`) ─────────────────────────────

        /// <summary>플레이어가 들고 있는 부품. 없으면 null.</summary>
        public MachinePart Held { get; internal set; }

        /// <summary>안내 화살표가 가리킬 곳: 떨어진 · 든 부품을 끼울 기계. 없으면 null (R15: 원본은 UI 정적 GuideArrow.TutorialTarget을 바로 썼다).</summary>
        public Transform Pointing { get; internal set; }

        internal void Remove(MachinePart part)
        {
            if (waiting == part) waiting = null;
        }
    }
}
