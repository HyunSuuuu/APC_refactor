using System.Collections.Generic;
using APC.Data;
using UnityEngine;

namespace APC.Fun
{
    /// <summary>
    /// 잠깐 켜지는 효과 (쿠키 클리커의 황금 쿠키): 모든 알바가 몇 초 동안 빨리 걷거나, 더 들거나, 손이 빨라진다. 서로 다른 것끼리는 겹친다 — 겹치는 순간이 재미다.
    /// </summary>
    public sealed class Boosts
    {
        readonly FunPack fun;
        readonly List<(BoostDefinition boost, float until)> running = new();

        internal Boosts(FunPack fun) => this.fun = fun;

        /// <summary>지금 켜진 것과 끝나는 시각.</summary>
        public IReadOnlyList<(BoostDefinition boost, float until)> Running => running;

        internal float Value(BoostKind kind)
        {
            foreach (var (boost, _) in running) if (boost.kind == kind) return boost.value;
            return 0f;
        }

        /// <summary>켠다. 같은 것이 켜져 있으면 시간을 처음부터 다시. 바로 끝나는 것(용돈 · 열공)은 그 자리에서.</summary>
        internal void Start(BoostDefinition boost)
        {
            switch (boost.kind)
            {
                case BoostKind.Cash:
                    fun.Wallet.AddToPiggy(Mathf.RoundToInt(boost.value * fun.Site.Stage.CurrentValue));
                    break;
                case BoostKind.Study:
                    foreach (var worker in fun.Workers) worker.Career.Learn(boost.value);
                    break;
                default:
                    running.RemoveAll(r => r.boost.kind == boost.kind);
                    running.Add((boost, Time.time + boost.seconds));
                    break;
            }
            fun.Refresh();
        }

        internal void Tick()
        {
            if (running.RemoveAll(r => Time.time >= r.until) > 0) fun.Refresh();
        }
    }
}
