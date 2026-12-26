using System;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Economy;
using APC.Logistics;
using APC.Orders;
using APC.Site;
using APC.Staff;
using APC.Workshop;
using R3;
using UnityEngine;
using VContainer.Unity;
using Random = UnityEngine.Random;

namespace APC.Fun
{
    /// <summary>
    /// 재미 기능 묶음 (2026-12-27 사용자 "원하는 대로 아이디어를 넣어 봐 — 단 알바가 무의미해지지 않게") — 성 맵 씬 서비스, 다른 씬은 null.
    /// 하나만 등록하고 기능 여덟은 여기서 만든다. 알바 · 트럭 · 일급은 기능을 모르고 아래 배율만 읽는다.
    /// 효과는 모두 알바의 이동 · 힘 · 손을 거친다 — 기계가 대신 나르거나 만들지 않는다. 기능 스위치 · 값은 `FunConfig`.
    /// </summary>
    public sealed class FunPack : ITickable, IDisposable
    {
        readonly CompositeDisposable subscriptions = new();
        readonly Subject<Unit> changed = new();
        bool dirty;

        public FunPack(GameDatabase database, Registry<StaffWorker> workers, StaffService staff, OrderService orders, PartService parts, Wallet wallet, Toasts toasts, GrowthPerks perks, TraitService traits,
            WorkshopService workshop, CannonShow show, SiteGrid grid, SiteExpansion site, Warehouse warehouse, Characters.PlayerMover player, Cameras.CameraRig rig, GameManager game)
        {
            Database = database;
            Workers = workers;
            Staff = staff;
            Orders = orders;
            Parts = parts;
            Wallet = wallet;
            Toasts = toasts;
            Perks = perks;
            Traits = traits;
            Workshop = workshop;
            Show = show;
            Grid = grid;
            Site = site;
            Warehouse = warehouse;
            Player = player;
            Rig = rig;
            Game = game;
            Boosts = new Boosts(this);
            Combo = new ShipCombo(this);
            Team = new Teamwork(this);
            Policy = new DayPolicy(this);
            Quests = new QuestBoard(this);
            Golden = new GoldenParcel(this);
            Thief = new ParcelThief(this);
            Awards = new StaffAwards(this);
            staff.Fun = this; // 서로 필요해 주입하면 돌고 돈다
            subscriptions.Add(orders.OnRemoved.Subscribe(OnShipped));
            subscriptions.Add(parts.OnSettlementReady.Subscribe(_ => Awards.Count()));
        }

        internal GameDatabase Database { get; }
        internal Registry<StaffWorker> Workers { get; }
        internal StaffService Staff { get; }
        internal OrderService Orders { get; }
        public PartService Parts { get; }
        internal Wallet Wallet { get; }
        internal Toasts Toasts { get; }
        internal GrowthPerks Perks { get; }
        internal TraitService Traits { get; }
        internal WorkshopService Workshop { get; }
        internal CannonShow Show { get; }
        internal SiteGrid Grid { get; }
        internal SiteExpansion Site { get; }
        internal Warehouse Warehouse { get; }
        internal Characters.PlayerMover Player { get; }
        internal Cameras.CameraRig Rig { get; }
        internal GameManager Game { get; }

        public FunConfig Config => Database.Fun;

        public Boosts Boosts { get; }
        public ShipCombo Combo { get; }
        public Teamwork Team { get; }
        public DayPolicy Policy { get; }
        public QuestBoard Quests { get; }
        public GoldenParcel Golden { get; }
        public ParcelThief Thief { get; }
        public StaffAwards Awards { get; }

        /// <summary>화면이 다시 그릴 일이 생겼다.</summary>
        public Observable<Unit> Changed => changed;

        /// <summary>시작 배치가 끝나 대포가 섰다 — 그 전에는 아무 기능도 돌지 않는다.</summary>
        public bool Running => Show != null && Show.Running;

        public void Tick()
        {
            if (!Running) return;
            if (canvas != null) canvas.enabled = !Game.IsGameplayInputBlocked;
            Team.Tick();
            Policy.Tick();
            Quests.Tick();
            Boosts.Tick();
            Combo.Tick();
            Golden.Tick();
            Thief.Tick();
            if (!dirty) return;
            dirty = false;
            foreach (var worker in Workers) worker.ApplyFun(); // 여러 기능이 한 프레임에 바뀌어도 한 번만
            changed.OnNext(Unit.Default);
        }

        /// <summary>효과가 바뀌었다: 이번 프레임 끝에 모든 알바의 이동 · 드는 수 · 손 속도를 다시 잰다.</summary>
        internal void Refresh() => dirty = true;

        /// <summary>상자 이름 · 값 = 그 색 회사 것 (`빨강`, 싣고 받는 돈).</summary>
        internal string NameOf(ItemDefinition item) => Database.GetCompanyOf(item) is { } company ? company.DisplayName : item.DisplayName;
        internal int PriceOf(ItemDefinition item) => Database.GetCompanyOf(item) is { } company ? company.ContractUnitPrice : item.UnitPrice;

        /// <summary>작업대가 다 놓인 작업장이 하나라도 있다.</summary>
        internal bool WorkshopOpen
        {
            get
            {
                foreach (var line in Workshop.Config.Lines) if (Workshop.LineReady(line)) return true;
                return false;
            }
        }

        Canvas canvas;

        /// <summary>맵 위에 뜨는 이름표 · 버튼 (황금 택배 · 너구리). 컴퓨터 창이 열리면 숨긴다.</summary>
        internal Canvas Labels
        {
            get
            {
                if (canvas == null) canvas = ShowLabel.NewCanvas(Show.transform);
                return canvas;
            }
        }

        /// <summary>맵 위 한 점을 가리키는 이름표를 화면에 놓는다. 화면 밖이면 가장자리에 붙는다 — 어느 쪽인지 보이게.</summary>
        internal static void Pin(RectTransform label, Vector3 at, float beat)
        {
            var camera = Camera.main;
            if (camera == null) return;
            var unit = ShowLabel.Unit;
            var p = (Vector2)camera.WorldToScreenPoint(at);
            p.x = Mathf.Clamp(p.x, 150f * unit, Screen.width - 150f * unit);
            p.y = Mathf.Clamp(p.y, 260f * unit, Screen.height - 300f * unit); // 위 돈 · 시계, 아래 단추 줄을 피한다
            label.position = p;
            label.localScale = Vector3.one * (unit * (1f + 0.07f * Mathf.Sin(Time.unscaledTime * beat)));
        }

        /// <summary>플레이어가 그 점에 닿았다.</summary>
        internal bool PlayerNear(Vector3 at, float reach) => (Flat(Player.transform.position) - Flat(at)).sqrMagnitude < reach * reach;

        internal static Vector2 Flat(Vector3 p) => new(p.x, p.z);

        void OnShipped(Order order)
        {
            if (!order.IsFulfilled || order.LoadedCount == 0) return;
            Combo.OnShipped(order);
            Quests.OnShipped(order);
            Golden.Wake();
        }

        // ── 알바가 읽는 배율 ─────────────────────────────

        /// <summary>이동 배율: 경력 · 팀워크 · 황금 택배 · 왕관은 서로 더하고, 방침은 곱한다.</summary>
        internal float WalkScale(StaffWorker worker)
        {
            var career = worker.Career;
            var team = career.Team;
            var bonus = Config.WalkPerRank * (career.Rank - 1) + Boosts.Value(BoostKind.Walk) + (career.Crowned ? Config.CrownBonus : 0f);
            if (team != null) bonus += team.Walk + (Parts.Part.CurrentValue == PartService.PartsPerDay ? team.NightWalk : 0f);
            return (1f + bonus) * Policy.Scale(p => p.walk);
        }

        /// <summary>싣고 내리는 속도 배율.</summary>
        internal float HandScale(StaffWorker worker) => (1f + Skill(worker)) * Policy.Scale(p => p.hand);

        /// <summary>개봉대 · 조합대에서 일하는 속도 배율.</summary>
        internal float StationScale(StaffWorker worker) => (1f + Skill(worker)) * Policy.Scale(p => p.station);

        float Skill(StaffWorker worker)
        {
            var career = worker.Career;
            return Config.HandAt(worker.Stats.accuracy) + Config.HandPerRank * (career.Rank - 1) + Boosts.Value(BoostKind.Hand) + (career.Crowned ? Config.CrownBonus : 0f) + (career.Team != null ? career.Team.Hand : 0f);
        }

        /// <summary>더 드는 상자 수.</summary>
        internal int CarryBonus(StaffWorker worker)
        {
            var career = worker.Career;
            return (Config.Career ? Config.CarryAt(career.Rank) : 0) + (int)Boosts.Value(BoostKind.Carry) + (career.Team != null ? career.Team.Carry : 0) + (Policy.Current != null ? Policy.Current.carry : 0);
        }

        /// <summary>경험치 배율.</summary>
        internal float ExperienceScale(StaffWorker worker) => (1f + (worker.Career.Team != null ? worker.Career.Team.Experience : 0f)) * Policy.Scale(p => p.experience);

        /// <summary>일급: 경력만큼 오르고 방침이 곱한다.</summary>
        internal float Wage(StaffWorker worker, float wage) => (wage + Config.WagePerRank * (worker.Career.Rank - 1)) * Policy.Scale(p => p.wage);

        /// <summary>상자를 실을 때 값에 더 붙는 비율 (오늘의 방침).</summary>
        internal float PriceBonusFor(ItemDefinition item) => Policy.Current == null ? 0f : Workshop.Makes(item) ? Policy.Current.craftedPrice : Policy.Current.price;

        /// <summary>한꺼번에 뽑는 알바의 능력치: 3에서 한 단계씩 벗어나되 합은 그대로라 값이 같다. 가끔 타고난 알바(하나가 5)가 온다.</summary>
        internal StaffStats Vary(StaffStats stats)
        {
            if (!Config.Variety) return stats;
            var values = new[] { stats.moveSpeed, stats.carry, stats.accuracy };
            var up = Random.Range(0, values.Length);
            if (Random.value < Config.GiftedChance) values[up] = Database.Staff.StatMax;
            else if (Random.value < Config.SpreadChance)
            {
                values[up]++;
                values[(up + Random.Range(1, values.Length)) % values.Length]--;
            }
            (stats.moveSpeed, stats.carry, stats.accuracy) = (values[0], values[1], values[2]);
            return stats;
        }

        public void Dispose()
        {
            subscriptions.Dispose();
            changed.Dispose();
            Quests.Dispose();
        }
    }
}
