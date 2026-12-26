using APC.Data;
using APC.Orders;
using UnityEngine;

namespace APC.Fun
{
    /// <summary>
    /// 출고 콤보 (Overcooked의 이어서 내기 팁): 다 채운 트럭이 잇따라 떠나면 콤보가 쌓이고 그 트럭 값의 5% · 10% · … 를 팁으로 더 받는다. 늦으면 처음부터 — 벌은 없다.
    /// </summary>
    public sealed class ShipCombo
    {
        readonly FunPack fun;
        float until;

        internal ShipCombo(FunPack fun) => this.fun = fun;

        /// <summary>이어진 트럭 수. 끊기면 0.</summary>
        public int Count { get; private set; }

        /// <summary>오늘까지 가장 길었던 콤보 · 팁으로 번 돈.</summary>
        public int Best { get; private set; }
        public int Tips { get; private set; }

        /// <summary>끊기기까지 남은 비율 0 ~ 1.</summary>
        public float Left => Count > 0 ? Mathf.Clamp01((until - Time.time) / Seconds) : 0f;
        public float Bonus => fun.Config.ComboBonus(Count);
        float Seconds => fun.Config.ComboSeconds(fun.Site.Stage.CurrentValue);

        internal void OnShipped(Order order)
        {
            if (!fun.Config.Combo) return;
            Count++;
            Best = Mathf.Max(Best, Count);
            until = Time.time + Seconds;
            var tip = Mathf.RoundToInt(order.GetReward() * Bonus);
            if (tip > 0)
            {
                Tips += tip;
                fun.Wallet.AddToPiggy(tip);
            }
            fun.Quests.Reach(QuestKind.Combo, Count);
        }

        internal void Tick()
        {
            if (Count > 0 && Time.time >= until) Count = 0;
        }
    }
}
