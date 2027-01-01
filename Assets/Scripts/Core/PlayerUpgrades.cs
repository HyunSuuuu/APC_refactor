using System;
using APC.Data;
using R3;

namespace APC.Core
{
    /// <summary>플레이어 강화 종류 (GDD 5.1 · 14.2).</summary>
    public enum PlayerUpgradeKind
    {
        /// <summary>손으로 드는 상자 수 (M33-2).</summary>
        Carry,

        /// <summary>이동 속도 (M33-2).</summary>
        MoveSpeed,
    }

    /// <summary>
    /// 플레이어 · 트럭 강화 단계 (GDD 5.1 · 7.5). 플레이어 단계 0 = 기본값(`PlayerConfig`), 트럭은 1 ~ 4단계 — 같은 종류 트럭이 모두 같이 오른다.
    /// 트럭을 더 두는 것은 상하차 게이트를 사는 것과 같고(게이트마다 1대), 트럭 N단계는 센터 레벨 N에 열린다 (N2-6).
    /// </summary>
    public sealed class PlayerUpgrades : IDisposable
    {
        readonly PlayerConfig config;
        readonly Wallet wallet;
        readonly Func<int> centerLevel; // 지금 센터 레벨 — 부를 때 꺼낸다
        readonly ReactiveProperty<int> carryStep = new(0);
        readonly ReactiveProperty<int> speedStep = new(0);
        readonly ReactiveProperty<int> trucksVersion = new(0);

        public PlayerUpgrades(PlayerConfig config, Wallet wallet, Func<int> centerLevel)
        {
            this.config = config;
            this.wallet = wallet;
            this.centerLevel = centerLevel;
        }

        // ── 플레이어 ──

        public ReadOnlyReactiveProperty<int> CarryStep => carryStep;
        public ReadOnlyReactiveProperty<int> SpeedStep => speedStep;

        /// <summary>지금 최대 적재 수.</summary>
        public int Capacity => carryStep.Value == 0 ? config.MaxCarry : (int)config.CarrySteps[carryStep.Value - 1].value;

        /// <summary>지금 이동 속도 (m/s).</summary>
        public float MoveSpeed => speedStep.Value == 0 ? config.MoveSpeed : config.SpeedSteps[speedStep.Value - 1].value;

        /// <summary>다음 단계. 없으면(최대) false.</summary>
        public bool TryGetNext(PlayerUpgradeKind kind, out PlayerUpgradeStep next)
        {
            var steps = Steps(kind);
            var step = Step(kind).Value;
            next = step < steps.Length ? steps[step] : default;
            return step < steps.Length;
        }

        /// <summary>다음 단계가 있고 돈이 되는가.</summary>
        public bool CanBuy(PlayerUpgradeKind kind) => TryGetNext(kind, out var next) && wallet.Cash.CurrentValue >= next.cost;

        public bool TryBuy(PlayerUpgradeKind kind)
        {
            if (!TryGetNext(kind, out var next) || !wallet.TrySpend(next.cost, what: kind == PlayerUpgradeKind.Carry ? "힘 업그레이드" : "이동 속도 업그레이드")) return false;
            Step(kind).Value++;
            return true;
        }

        PlayerUpgradeStep[] Steps(PlayerUpgradeKind kind) => kind == PlayerUpgradeKind.Carry ? config.CarrySteps : config.SpeedSteps;

        ReactiveProperty<int> Step(PlayerUpgradeKind kind) => kind == PlayerUpgradeKind.Carry ? carryStep : speedStep;

        /// <summary>세이브 불러오기 · 디버그 (M31-9): 돈 · 연출 없이 바로 넣는다. 단계 수가 줄어도 넘지 않게.</summary>
        public void Restore(int carry, int speed)
        {
            carryStep.Value = Math.Clamp(carry, 0, config.CarrySteps.Length);
            speedStep.Value = Math.Clamp(speed, 0, config.SpeedSteps.Length);
        }

        // ── 트럭 ──

        /// <summary>단계가 바뀔 때마다 오른다 (트럭 탭 다시 그림).</summary>
        public ReadOnlyReactiveProperty<int> TrucksChanged => trucksVersion;

        /// <summary>상차 트럭 단계 1 ~ 4.</summary>
        public int LoadStage { get; private set; } = 1;

        /// <summary>하차 트럭 단계 1 ~ 4.</summary>
        public int UnloadStage { get; private set; } = 1;

        /// <summary>그 트럭 단계가 아직 안 열렸나 — N단계 = 센터 레벨 N.</summary>
        public bool TruckStageLocked(int stage) => centerLevel() < stage;

        public bool TryGetNextLoadStage(out PlayerUpgradeStep next) => NextTruckStep(LoadStage, out next);

        /// <summary>하차도 값은 상차와 같은 표(`truckSteps`), 사는 것은 따로 (M56-7).</summary>
        public bool TryGetNextUnloadStage(out PlayerUpgradeStep next) => NextTruckStep(UnloadStage, out next);

        public bool CanUpgradeLoadTrucks => CanUpgradeTruck(LoadStage);
        public bool CanUpgradeUnloadTrucks => CanUpgradeTruck(UnloadStage);

        public bool TryUpgradeLoadTrucks()
        {
            if (!TryBuyTruckStep(LoadStage, "상차 트럭 강화")) return false;
            LoadStage++;
            trucksVersion.Value++;
            return true;
        }

        public bool TryUpgradeUnloadTrucks()
        {
            if (!TryBuyTruckStep(UnloadStage, "하차 트럭 강화")) return false;
            UnloadStage++;
            trucksVersion.Value++;
            return true;
        }

        bool NextTruckStep(int stage, out PlayerUpgradeStep next)
        {
            var steps = config.TruckSteps;
            next = stage < steps.Length ? steps[stage] : default;
            return stage < steps.Length;
        }

        bool CanUpgradeTruck(int stage) => NextTruckStep(stage, out var next) && !TruckStageLocked(stage + 1) && wallet.Cash.CurrentValue >= next.cost;

        bool TryBuyTruckStep(int stage, string what) => NextTruckStep(stage, out var next) && !TruckStageLocked(stage + 1) && wallet.TrySpend(next.cost, what: what);

        /// <summary>세이브 불러오기 · 디버그: 트럭 단계를 바로 넣는다.</summary>
        public void RestoreTrucks(int load, int unload)
        {
            LoadStage = Math.Clamp(load, 1, config.TruckSteps.Length);
            UnloadStage = Math.Clamp(unload, 1, config.TruckSteps.Length);
            trucksVersion.Value++;
        }

        public void Dispose()
        {
            carryStep.Dispose();
            speedStep.Dispose();
            trucksVersion.Dispose();
        }
    }
}
