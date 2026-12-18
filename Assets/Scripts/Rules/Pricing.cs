using System;

namespace APC.Rules
{
    /// <summary>오브젝트 가격 공식 (M56-4, R1-2에서 `ObjectInventory.PriceOf`에서 떼어냄).</summary>
    public static class Pricing
    {
        /// <summary>
        /// 다음 1개 값 = price × priceRate^(가진 수 − 시작 무료 수, 0 아래는 0). priceRate ≤ 1이면 price 그대로.
        /// `Mathf.RoundToInt(price * Mathf.Pow(rate, n))`와 같은 값 — float 곱 · 짝수 쪽 반올림까지 그대로 맞춘다.
        /// </summary>
        public static int NextPrice(int price, float priceRate, int owned, int free)
        {
            if (priceRate <= 1f) return price;
            var pow = (float)Math.Pow(priceRate, Math.Max(0, owned - free));
            return (int)Math.Round((float)(price * pow)); // RoundToInt(float)처럼 곱을 float로 한 번 자른 뒤 반올림 — 안 자르면 큰 값에서 1 차이
        }
    }
}
