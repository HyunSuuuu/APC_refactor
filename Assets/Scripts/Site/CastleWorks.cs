using System;
using System.Collections.Generic;
using APC.Core;
using APC.Logistics;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 분류기 부품 (GDD 7.3, 옛 구역 건물 강화까지 — N2-5에서 분류기만 남김): 끼운 부품 수, 떨어진 · 든 부품, 부품 사기.
    /// 첫 톱니바퀴는 분류기를 놓으면 공짜로 나오고, 엔진 · 로켓은 분류기 원형 메뉴(`BuildingMenu`)에서 산다.
    /// 전체 맵 씬 스코프에만 있고 Game 씬은 null — 부르는 쪽이 null이면 강화 없음(배율 1).
    /// </summary>
    public sealed class CastleWorks
    {
        readonly FullMap fullMap;
        readonly Registry<LandmarkSorter> sorters;
        readonly Wallet wallet;
        readonly List<MachinePart> parts = new();
        MachinePart waiting; // 나왔는데 아직 안 끼운 분류기 부품

        public CastleWorks(FullMap fullMap, Registry<LandmarkSorter> sorters, Wallet wallet)
        {
            this.fullMap = fullMap;
            this.sorters = sorters;
            this.wallet = wallet;
        }

        /// <summary>분류기에 끼운 부품 수 (0 ~ 3).</summary>
        public int SorterLevel { get; private set; }

        public float SorterScale => fullMap.Config.Castle ? fullMap.Config.SorterSteps[SorterLevel] : 1f;

        int[] Prices => fullMap.Config.SorterPartPrices;

        /// <summary>부품을 다 끼웠나.</summary>
        public bool SorterMaxed => SorterLevel >= Prices.Length;

        /// <summary>나왔는데 아직 안 끼운 부품이 있나 — 끼운 뒤에 다음 것을 산다.</summary>
        public bool PartWaiting => waiting != null;

        /// <summary>다음 부품 이름 · 값.</summary>
        public string NextPartName => SorterLevel switch { 0 => "톱니바퀴", 1 => "엔진", _ => "로켓" };
        public int NextPartPrice => SorterMaxed ? 0 : Prices[SorterLevel];

        /// <summary>다음 부품을 산다 → 분류기 옆에 나온다. 돈이 모자라거나 살 차례가 아니면 false.</summary>
        public bool TryBuyPart()
        {
            if (SorterMaxed || PartWaiting || SorterLevel == 0 || !wallet.TrySpend(NextPartPrice)) return false;
            DropSorterPart();
            return true;
        }

        /// <summary>분류기를 처음 놓았다: 톱니바퀴가 공짜로 나온다. 여러 번 불러도 하나만.</summary>
        public void DropFirstPart()
        {
            if (SorterLevel == 0 && !PartWaiting) DropSorterPart();
        }

        void DropSorterPart() => waiting = SpawnPart(SorterLevel + 1,
            () => LandmarkSorter.Of(sorters, Data.CargoBranch.Main) is { } sorter ? sorter.transform : null, () => SorterLevel++);

        /// <summary>디버그 [최종 형태]: 남은 부품을 치우고 끝까지 끼운 것으로.</summary>
        public void DebugMax() => DebugFit(Prices.Length);

        /// <summary>디버그 [구간 건너뛰기]: 나와 있는 부품을 치우고 이만큼 끼운 것으로.</summary>
        public void DebugFit(int count)
        {
            foreach (var part in parts.ToArray()) UnityEngine.Object.Destroy(part.gameObject);
            SorterLevel = count;
        }

        // ── 부품 (`MachinePart`) ─────────────────────────────

        /// <summary>플레이어가 들고 있는 부품. 없으면 null.</summary>
        public MachinePart Held { get; internal set; }

        /// <summary>안내 화살표가 가리킬 곳: 떨어진 첫 부품 · 든 부품을 끼울 기계. 없으면 null (R15: 원본은 UI 정적 GuideArrow.TutorialTarget을 바로 썼다).</summary>
        public Transform Pointing { get; internal set; }

        /// <summary>떨어져 있거나 든 부품 (먼저 나온 것부터 — 첫 것만 안내 화살표).</summary>
        internal IReadOnlyList<MachinePart> Parts => parts;

        /// <param name="level">1 = 톱니바퀴 · 2 = 엔진 · 3 = 로켓.</param>
        /// <param name="target">끼울 기계 — 성이 자라면 자리가 바뀌므로 매번 묻는다.</param>
        MachinePart SpawnPart(int level, Func<Transform> target, Action fitted)
        {
            var go = new GameObject($"MachinePart_{level}");
            var part = go.AddComponent<MachinePart>();
            Spawn.Inject(go);
            part.Setup(level, target, fitted);
            return part;
        }

        internal void Add(MachinePart part) => parts.Add(part);

        internal void Remove(MachinePart part)
        {
            parts.Remove(part);
            if (waiting == part) waiting = null;
        }
    }
}
