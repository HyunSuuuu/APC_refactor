using System;
using System.Collections.Generic;
using APC.Data;
using Random = UnityEngine.Random;

namespace APC.Fun
{
    /// <summary>
    /// 오늘의 방침 (PlateUp! · Slay the Spire의 카드 고르기): 아침마다 셋 중 하나를 골라 그날 하루를 다르게 굴린다. 카드마다 좋은 점과 나쁜 점이 함께 있다.
    /// 안 고르면 평범한 하루. 첫날은 알바가 몇 명 모인 뒤에 묻는다. 고르는 화면은 `UI.IdeaHud`.
    /// </summary>
    public sealed class DayPolicy
    {
        const int Choices = 3;

        readonly FunPack fun;
        readonly List<PolicyDefinition> offer = new();
        int day = -1;

        internal DayPolicy(FunPack fun) => this.fun = fun;

        /// <summary>오늘 고른 방침. 안 골랐으면 null.</summary>
        public PolicyDefinition Current { get; private set; }

        /// <summary>아직 안 고른 카드 (고르거나 하루가 지나면 비운다).</summary>
        public IReadOnlyList<PolicyDefinition> Offer => offer;

        /// <summary>화면이 저절로 한 번 띄울 차례.</summary>
        public bool Asking { get; set; }

        internal float Scale(Func<PolicyDefinition, float> value) => Current != null ? Math.Max(0.1f, 1f + value(Current)) : 1f;

        internal void Tick()
        {
            if (!fun.Config.Policy || !fun.Parts.IsRunning || day == fun.Parts.Day) return;
            if (fun.Staff.Workers.Count < fun.Config.PolicyStaff) return;
            day = fun.Parts.Day;
            Deal();
        }

        /// <summary>새 카드를 나눠 준다. 어제 고른 것은 빼고 뽑는다 — 이틀 연속 같은 하루가 되지 않게.</summary>
        public void Deal()
        {
            var pool = new List<PolicyDefinition>(fun.Config.Policies);
            pool.Remove(Current);
            if (!fun.WorkshopOpen) pool.RemoveAll(p => p.needsWorkshop);
            Current = null;
            offer.Clear();
            while (offer.Count < Choices && pool.Count > 0)
            {
                var i = Random.Range(0, pool.Count);
                offer.Add(pool[i]);
                pool.RemoveAt(i);
            }
            Asking = offer.Count > 0;
            fun.Refresh();
        }

        public void Choose(PolicyDefinition policy)
        {
            if (!offer.Contains(policy)) return;
            Current = policy;
            offer.Clear();
            Asking = false;
            fun.Refresh();
        }
    }
}
