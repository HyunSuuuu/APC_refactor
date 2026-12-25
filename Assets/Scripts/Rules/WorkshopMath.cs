using System;

namespace APC.Rules
{
    /// <summary>
    /// 신선 작업장 계산 (IdeaProposal 3.6): 작업대 수 → 1분에 만드는 수 · 막히는 곳, 트럭에 섞을 재료 고르기. 엔진 없이 (단위 테스트).
    /// </summary>
    public static class WorkshopMath
    {
        /// <summary>작업대 1대가 1분에 처리하는 완성품 수 = 60 ÷ 초 × 한 번에 나오는(드는) 완성품 몫.</summary>
        public static float PerMinute(float seconds, float productsPerCraft) => seconds <= 0f ? 0f : 60f / seconds * productsPerCraft;

        /// <summary>단계마다 (대수 × 대당 처리량) 중 가장 작은 것이 라인 처리량. 모두 0이면 0, 막히는 곳 = 그 번호 (같으면 뒤 단계 — 완성에 가까운 쪽을 늘린다).</summary>
        public static float Throughput(int[] counts, float[] perMinute, out int bottleneck)
        {
            bottleneck = -1;
            var best = float.MaxValue;
            for (var i = 0; i < counts.Length; i++)
            {
                var rate = counts[i] * perMinute[i];
                if (rate > best) continue;
                best = rate;
                bottleneck = i;
            }
            return bottleneck < 0 ? 0f : best;
        }

        /// <summary>트럭에 섞을 재료.</summary>
        public enum Mix { None, Goods, Pack }

        /// <summary>
        /// 지금 모자란 재료: 상품 · 팩 재고가 목표보다 적으면 더 모자란 쪽 (같으면 상품). 둘 다 넉넉하면 None = 일반 상자.
        /// 팩은 상자 하나가 여러 개라, 상자를 하나 더 받아도 목표를 크게 넘지 않을 때만.
        /// </summary>
        public static Mix PickMix(int goods, int packs, int target)
        {
            var needGoods = target - goods;
            var needPacks = target - packs;
            if (needGoods <= 0 && needPacks <= 0) return Mix.None;
            return needGoods >= needPacks ? Mix.Goods : Mix.Pack;
        }
    }
}
