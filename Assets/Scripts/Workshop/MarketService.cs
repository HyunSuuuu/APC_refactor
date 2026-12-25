using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Economy;
using APC.Logistics;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace APC.Workshop
{
    /// <summary>
    /// 완성품 시세 (IdeaProposal 3.7) — 씬 서비스, 시연 씬에만 (다른 씬은 null).
    /// - 오늘의 날씨: 하루가 바뀔 때 뽑는다. 더운 날은 신선, 추운 날은 온기 상자가 비싸진다.
    /// - 급한 신선 주문: 가끔 떠서 시간 안에 그 수만큼 실으면 보너스. 못 해도 벌은 없다.
    /// - 갓 만든 보너스 (추가 아이디어): 완성 뒤 얼마 안에 실으면 값이 더 붙는다 — '녹는 상자'의 벌 없는 판.
    /// </summary>
    public sealed class MarketService : ITickable
    {
        readonly GameDatabase database;
        readonly WorkshopService workshop;
        readonly GrowthPerks perks;
        readonly System.Func<PartService> parts;
        readonly Wallet wallet;
        readonly Toasts toasts;
        readonly Subject<Unit> changed = new();

        int weatherDay = -1;
        float nextRush = -1f;
        float rushEnds;

        public MarketService(GameDatabase database, WorkshopService workshop, GrowthPerks perks, Wallet wallet, Toasts toasts, System.Func<PartService> parts)
        {
            this.database = database;
            this.workshop = workshop;
            this.perks = perks;
            this.wallet = wallet;
            this.toasts = toasts;
            this.parts = parts;
        }

        WorkshopConfig Config => database.Workshop;

        /// <summary>날씨 · 급한 주문이 바뀌었다.</summary>
        public Observable<Unit> Changed => changed;

        public WeatherDefinition Weather { get; private set; }

        // ── 급한 신선 주문 ──
        public ItemDefinition RushItem { get => workshop.Rushing; private set => workshop.Rushing = value; }
        public int RushLoaded { get; private set; }
        public int RushCount => Config.RushCount;
        public float RushRemaining => RushItem != null ? Mathf.Max(0f, rushEnds - Time.time) : 0f;
        public int RushReward => RushItem == null ? 0 : Mathf.RoundToInt(PriceOf(RushItem) * RushCount * Config.RushBonus);
        public int RushWins { get; private set; }

        /// <summary>갓 만든 보너스를 받은 상자 수 · 완성품으로 번 추가 금액 (보고 · 화면).</summary>
        public int JustMadeCount { get; private set; }
        public int BonusEarned { get; private set; }

        /// <summary>트럭에 실은 완성품 수.</summary>
        public int CraftedLoaded { get; private set; }

        public void Tick()
        {
            var part = parts();
            if (part != null && part.Day != weatherDay)
            {
                weatherDay = part.Day;
                RollWeather();
            }
            if (RushItem != null)
            {
                if (Time.time < rushEnds) return;
                RushItem = null; // 못 채움 — 벌 없음
                nextRush = Time.time + Config.RushInterval;
                changed.OnNext(Unit.Default);
                return;
            }
            if (Config.RushInterval <= 0f) return;
            if (nextRush < 0f) nextRush = Time.time + Config.RushInterval * 0.6f;
            if (Time.time >= nextRush) StartRush();
        }

        /// <summary>오늘의 날씨를 뽑는다. index가 있으면 그것 (시연 버튼).</summary>
        public void RollWeather(int index = -1)
        {
            var list = Config.Weathers;
            if (list.Count == 0) return;
            Weather = index >= 0 ? list[index % list.Count] : Rules.WeightedPick.Pick(list, w => Relevant(w) ? w.weight : 0f, Random.value);
            if (!string.IsNullOrEmpty(Weather.message)) toasts.Show(ToastKind.Info, Weather.message);
            changed.OnNext(Unit.Default);
        }

        public void NextWeather()
        {
            var list = Config.Weathers;
            for (var i = 0; i < list.Count; i++) if (list[i] == Weather) { RollWeather(i + 1); return; }
            RollWeather();
        }

        // 아직 못 만드는 상품의 날씨는 뽑지 않는다 (온기 라인을 열기 전 추운 날)
        bool Relevant(WeatherDefinition weather)
        {
            if (weather.favored.Length == 0) return true;
            foreach (var item in weather.favored) if (workshop.Makes(item)) return true;
            return false;
        }

        /// <summary>급한 주문을 바로 (시연 버튼). 만들 수 있는 완성품이 없으면 false.</summary>
        public bool StartRush()
        {
            nextRush = Time.time + 10f; // 아직 못 만들면 조금 뒤 다시
            if (RushItem != null) return false;
            var options = new List<ItemDefinition>();
            foreach (var line in Config.Lines) if (workshop.LineReady(line)) options.Add(line.product);
            if (options.Count == 0) return false;
            RushItem = options[Random.Range(0, options.Count)];
            RushLoaded = 0;
            rushEnds = Time.time + Config.RushSeconds * (perks != null ? perks.RushTimeScale : 1f);
            toasts.Show(ToastKind.Info, $"급한 주문! {RushItem.DisplayName} {RushCount}개를 {Mathf.RoundToInt(rushEnds - Time.time)}초 안에 → ₩{RushReward} 더");
            changed.OnNext(Unit.Default);
            return true;
        }

        int PriceOf(ItemDefinition item) => database.GetCompanyOf(item) is { } company ? company.ContractUnitPrice : item.UnitPrice;

        bool Crafted(ItemDefinition item)
        {
            foreach (var recipe in Config.Recipes) if (recipe.output == item) return true;
            return false;
        }

        /// <summary>상자를 트럭에 실을 때 값에 더 붙는 비율 (OutboundTruck). 급한 주문 수도 여기서 센다.</summary>
        internal float OnLoaded(in CargoInfo cargo, out bool justMade)
        {
            justMade = false;
            var item = cargo.Item;
            var crafted = Crafted(item);
            var bonus = perks != null ? perks.PriceBonus(crafted) : 0f;
            if (crafted)
            {
                CraftedLoaded++;
                if (Weather != null && System.Array.IndexOf(Weather.favored, item) >= 0) bonus += Weather.bonus;
                if (cargo.MadeAt > 0f && Time.time - cargo.MadeAt <= Config.JustMadeSeconds)
                {
                    justMade = true;
                    bonus += Config.JustMadeBonus;
                    JustMadeCount++;
                }
            }
            BonusEarned += Mathf.RoundToInt(PriceOf(item) * bonus);
            if (item == RushItem && ++RushLoaded >= RushCount)
            {
                var reward = RushReward;
                RushItem = null;
                RushWins++;
                nextRush = Time.time + Config.RushInterval;
                wallet.Add(reward);
                toasts.Show(ToastKind.Info, $"급한 주문 성공! ₩{reward} 보너스");
                changed.OnNext(Unit.Default);
            }
            else if (item == RushItem) changed.OnNext(Unit.Default);
            return bonus;
        }
    }
}
