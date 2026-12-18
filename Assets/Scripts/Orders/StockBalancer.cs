using System.Collections.Generic;
using APC.Data;
using UnityEngine;

namespace APC.Orders
{
    /// <summary>
    /// 하차 트럭 · 상차 주문 색 고르기. 둘 다 회사 가중치(GDD 6.2) 비율로 무작위.
    /// 교착 방지 가중치(재고 · 부족량 비례)는 2026-11-13 기획 변경으로 삭제 (회사 = 품목 1종).
    /// </summary>
    public static class StockBalancer
    {
        const int MaxInboundStreak = 3;

        static CompanyDefinition lastInbound;
        static int inboundStreak;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lastInbound = null;
            inboundStreak = 0;
        }

        /// <summary>
        /// 하차 트럭 색 = 후보(열린 색 중 보관 구역 있는 것)끼리 가중치 비율로 무작위 (GDD 6.3).
        /// 같은 색은 모든 하차 칸 합쳐 최대 3대 연속, 후보가 1색뿐이면 제한 없음.
        /// </summary>
        public static CompanyDefinition PickInboundCompany(List<CompanyDefinition> candidates)
        {
            if (inboundStreak >= MaxInboundStreak && candidates.Count > 1) candidates.Remove(lastInbound);
            var company = PickByWeight(candidates);
            inboundStreak = company == lastInbound ? inboundStreak + 1 : 1;
            lastInbound = company;
            return company;
        }

        /// <summary>입고 트럭 1대에 실을 품목 목록 = 그 회사 품목으로 가득. 수 = B책상에서 산 트럭 단계 (GDD 7.1 — 도착할 때 정함).</summary>
        public static List<ItemDefinition> ComposeInboundLoad(CompanyDefinition company)
        {
            var count = company.GetInboundCapacity(0) /* M46-4: 하차 단계 없음 */;
            var load = new List<ItemDefinition>(count);
            for (var i = 0; i < count; i++) load.Add(company.Items[0]);
            return load;
        }

        /// <summary>회사 가중치 비율로 무작위 (하차 트럭 색 · 상차 주문 색, GDD 6.3 · 8.1).</summary>
        public static CompanyDefinition PickByWeight(IReadOnlyList<CompanyDefinition> companies)
            => Rules.WeightedPick.Pick(companies, c => c.Weight, Random.value);
    }
}
