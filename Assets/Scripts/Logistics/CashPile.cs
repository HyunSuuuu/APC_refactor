using UnityEngine;

namespace APC.Logistics
{
    /// <summary>바닥에 떨어진 돈 한 더미의 셈 (N2-2). 다발 최대 수를 넘는 금액은 보이는 다발에 고르게 나눠 싣는다.</summary>
    public sealed class CashPile
    {
        readonly int perBundle, maxBundles;

        public CashPile(int perBundle, int maxBundles)
        {
            this.perBundle = Mathf.Max(1, perBundle);
            this.maxBundles = Mathf.Max(1, maxBundles);
        }

        /// <summary>아직 안 주운 금액.</summary>
        public int Amount { get; private set; }

        /// <summary>보이는 다발 수.</summary>
        public int Bundles { get; private set; }

        public void Add(int value)
        {
            if (value <= 0) return;
            Amount += value;
            Bundles = Mathf.Max(Bundles, Mathf.Min(maxBundles, (Amount + perBundle - 1) / perBundle));
        }

        /// <summary>맨 위 다발 하나를 줍는다. 그 다발에 실린 금액을 돌려준다 (마지막 다발 = 나머지 전부).</summary>
        public int Take()
        {
            if (Bundles == 0) return 0;
            var value = Mathf.Min(Amount, (Amount + Bundles - 1) / Bundles);
            Amount -= value;
            Bundles--;
            return value;
        }
    }
}
