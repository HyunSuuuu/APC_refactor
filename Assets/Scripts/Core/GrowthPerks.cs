using System;
using System.Collections.Generic;
using APC.Data;
using R3;
using Random = UnityEngine.Random;

namespace APC.Core
{
    /// <summary>
    /// 레벨업마다 셋 중 하나 고르기 (IdeaProposal 5장 추가안) — 씬 서비스, 시연 씬에만 (다른 씬은 null = 효과 없음).
    /// 레벨이 오르면 고를 차례가 하나 쌓이고, 화면(`UI.IdeaHud`)이 카드 3장을 보여 준다. 효과는 쓰는 쪽이 배율로 읽는다.
    /// </summary>
    public sealed class GrowthPerks : IDisposable
    {
        readonly GrowthConfig config;
        readonly Wallet wallet;
        readonly LevelProgress level;
        readonly Dictionary<PerkKind, int> taken = new();
        readonly List<PerkDefinition> offer = new();
        readonly Subject<Unit> changed = new();
        readonly IDisposable subscription;

        public GrowthPerks(GrowthConfig config, Wallet wallet, LevelProgress level)
        {
            this.config = config;
            this.wallet = wallet;
            this.level = level;
            subscription = level.LeveledUp.Subscribe(_ => { if (Listening) Pending++; changed.OnNext(Unit.Default); });
        }

        /// <summary>시연 준비가 끝난 뒤부터 센다 (준비하며 올린 레벨은 빼고).</summary>
        public bool Listening { get; set; }

        /// <summary>아직 안 고른 횟수.</summary>
        public int Pending { get; private set; }

        /// <summary>고를 차례가 생겼거나 골랐다.</summary>
        public Observable<Unit> Changed => changed;

        /// <summary>지금 보여 줄 카드 (고를 때까지 그대로).</summary>
        public IReadOnlyList<PerkDefinition> Offer
        {
            get
            {
                if (offer.Count == 0 && Pending > 0) Draw();
                return offer;
            }
        }

        public int Taken(PerkKind kind) => taken.TryGetValue(kind, out var n) ? n : 0;

        /// <summary>시연용: 고를 차례를 하나 더.</summary>
        public void Grant()
        {
            Pending++;
            changed.OnNext(Unit.Default);
        }

        public void Pick(PerkDefinition perk)
        {
            if (Pending <= 0 || !offer.Contains(perk)) return;
            Pending--;
            offer.Clear();
            taken[perk.kind] = Taken(perk.kind) + 1;
            if (perk.kind == PerkKind.Cash) wallet.Add((int)(perk.value * level.Level.CurrentValue));
            changed.OnNext(Unit.Default);
        }

        void Draw()
        {
            var pool = new List<PerkDefinition>();
            foreach (var perk in config.Perks) if (Taken(perk.kind) < perk.maxStack) pool.Add(perk);
            while (offer.Count < config.Choices && pool.Count > 0)
            {
                var i = Random.Range(0, pool.Count);
                offer.Add(pool[i]);
                pool.RemoveAt(i);
            }
        }

        float Sum(PerkKind kind)
        {
            var n = Taken(kind);
            if (n == 0) return 0f;
            foreach (var perk in config.Perks) if (perk.kind == kind) return perk.value * n;
            return 0f;
        }

        public float StationSpeed => 1f + Sum(PerkKind.StationSpeed);
        public float WalkScale => 1f + Sum(PerkKind.StaffWalk);
        public int CarryBonus => (int)Sum(PerkKind.StaffCarry);
        public float PriceBonus(bool crafted) => Sum(crafted ? PerkKind.FreshPrice : PerkKind.BoxPrice);
        public float TrainingScale => Math.Max(0.3f, 1f - Sum(PerkKind.Training));
        public float RushTimeScale => 1f + Sum(PerkKind.RushTime);
        public float StressScale => Math.Max(0.2f, 1f - Sum(PerkKind.Rest));

        public void Dispose()
        {
            subscription.Dispose();
            changed.Dispose();
        }
    }
}
