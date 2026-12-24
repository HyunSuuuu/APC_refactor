using System;
using System.Collections.Generic;
using UnityEngine;

namespace APC.Data
{
    /// <summary>옛 상차 주문 수량 규칙 — **지금 안 씀** (주문 = 상차 트럭 단계 싣는 수, GDD 7.5). RefactorCheckList R12 정리 후보.</summary>
    [CreateAssetMenu(menuName = "APC/Data/Order Rules", fileName = "OrderRules")]
    public sealed class OrderRules : ScriptableObject
    {
        [Serializable]
        public struct QuantityWeight
        {
            [Min(1)] public int quantity;
            [Min(0)] public int weight;
        }

        [SerializeField, Tooltip("상차 트럭 1대 합계 수량 가중치 (레벨 · 색 무관, GDD 7.5)")]
        List<QuantityWeight> quantityWeights = new()
        {
            new QuantityWeight { quantity = 3, weight = 40 },
            new QuantityWeight { quantity = 4, weight = 30 },
            new QuantityWeight { quantity = 5, weight = 20 },
            new QuantityWeight { quantity = 6, weight = 10 },
        };



        /// <summary>합계 수량 가중치 표에서 하나 뽑는다.</summary>
        public int RollQuantity()
        {
            if (quantityWeights.Count == 0) throw new InvalidOperationException($"{name}: 수량 가중치 표가 비어 있습니다.");
            var total = 0;
            foreach (var q in quantityWeights) total += q.weight;
            var roll = UnityEngine.Random.Range(0, total);
            foreach (var q in quantityWeights)
            {
                roll -= q.weight;
                if (roll < 0) return q.quantity;
            }
            return quantityWeights[^1].quantity;
        }
    }
}
