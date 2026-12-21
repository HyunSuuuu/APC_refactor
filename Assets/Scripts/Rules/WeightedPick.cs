using System;
using System.Collections.Generic;

namespace APC.Rules
{
    /// <summary>가중치 비율 무작위 (GDD 6.3 · 8.1, R1-2에서 떼어냄 — 옛 `StockBalancer`는 남김 다시 고치기에서 삭제).</summary>
    public static class WeightedPick
    {
        /// <summary>roll01 = [0, 1) 난수. 합 × roll01에서 앞에서부터 가중치를 빼 0 아래로 내려간 것. 못 고르면(부동소수 끝) 마지막.</summary>
        public static T Pick<T>(IReadOnlyList<T> items, Func<T, float> weight, float roll01)
        {
            var total = 0f;
            foreach (var item in items) total += weight(item);

            var roll = roll01 * total;
            foreach (var item in items)
            {
                roll -= weight(item);
                if (roll < 0f) return item;
            }
            return items[items.Count - 1];
        }
    }
}
