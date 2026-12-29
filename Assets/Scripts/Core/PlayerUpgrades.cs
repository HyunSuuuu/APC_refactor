using System;
using APC.Data;
using R3;

namespace APC.Core
{
    /// <summary>업그레이드 종류 (GDD 5.1 · 14.2).</summary>
    public enum PlayerUpgradeKind
    {
        /// <summary>적재량 1~5단계 (손으로 드는 상자 수, M33-2). 옛: 적재 도구(구루마 · 롤테이너, M32-1에서 카트 삭제).</summary>
        Carry,

        /// <summary>이동 속도 1~5단계 (M33-2). 옛 작업 속도(M46-7)는 M56-10 보충에서 삭제 (엑셀 v2에 없음, 사용자 2026-12-16).</summary>
        MoveSpeed,
    }

    /// <summary>
    /// 플레이어 업그레이드 단계 (사무실 업그레이드 책상, GDD 5.1 · 9.4). 단계 0 = 기본값(PlayerConfig).
    /// 다음 단계는 레벨(= 누적 번 돈 단계, M23-4)이 되고 **보유 재화**가 충분할 때만 산다 (저금통 돈은 못 씀).
    /// </summary>
    public sealed class PlayerUpgrades : IDisposable
    {
        readonly PlayerConfig config;
        readonly LogisticsConfig logistics;
        readonly Wallet wallet;
        readonly LevelProgress level;
        readonly ReactiveProperty<int> carryStep = new(0);
        readonly ReactiveProperty<int> speedStep = new(0);
        readonly ReactiveProperty<int> truckStep = new(0);

        readonly Registry<Logistics.InboundBay> inboundBays; // 하차장 수 = 하차 트럭 상한 (R3-1, 옛 정적 목록) — 없으면 0곳
        readonly Registry<Logistics.OutboundBay> outboundBays; // 상차 칸 수 = 상차 트럭 상한

        readonly Func<int> centerLevel; // 새 물류센터의 센터 레벨 (GDD 7.5). 다른 씬은 null = 표의 해금 레벨

        public PlayerUpgrades(PlayerConfig config, LogisticsConfig logistics, Wallet wallet, LevelProgress level, Registry<Logistics.InboundBay> inboundBays = null, Registry<Logistics.OutboundBay> outboundBays = null, Func<int> centerLevel = null)
        {
            this.centerLevel = centerLevel;
            this.inboundBays = inboundBays;
            this.outboundBays = outboundBays;
            this.config = config;
            this.logistics = logistics;
            this.wallet = wallet;
            this.level = level;
        }

        public ReadOnlyReactiveProperty<int> CarryStep => carryStep;
        public ReadOnlyReactiveProperty<int> SpeedStep => speedStep;


        /// <summary>가진 상차 트럭 수 (0 = 아직 안 삼). M56-5: 색 없이 산다 — 들어간 상차장 색을 따름.</summary>
        public ReadOnlyReactiveProperty<int> TruckStep => truckStep;

        // ── 상차 트럭 (M56-5, 레벨디자인 v2 `트럭`): 색 없이 대수 하나 · 단계 하나 (모든 트럭 같이). 옛 2026-12-12: 색마다 대수 · 단계 ──
        int loadStage = 1;
        readonly ReactiveProperty<int> trucksVersion = new(0);

        /// <summary>대수 · 단계가 바뀔 때마다 오른다 (트럭 탭 다시 그림).</summary>
        public ReadOnlyReactiveProperty<int> TrucksChanged => trucksVersion;

        /// <summary>가진 상차 트럭 수.</summary>
        public int LoadTrucks => truckStep.Value;

        /// <summary>상차 트럭 단계 1 ~ 4 (모든 트럭 같이).</summary>
        public int LoadStage => Math.Max(1, loadStage);

        int LevelIndex(int[] perLevel) => Math.Clamp(level.Level.CurrentValue - 1, 0, perLevel.Length - 1);

        /// <summary>상차장 1곳에 들어오는 최대 대수 (지금 레벨).</summary>
        public int LoadTrucksPerDock => config.OutboundTrucksPerDock[LevelIndex(config.OutboundTrucksPerDock)];

        /// <summary>지금 레벨 최대 대수.</summary>
        public int LoadTruckLevelMax => config.OutboundTruckMax[LevelIndex(config.OutboundTruckMax)];

        /// <summary>살 수 있는 최대 = min(레벨 최대, 놓인 상차장 × 1곳 최대). 첫 1대(선물)는 상차장 전에도 받음</summary>
        public int LoadTruckCap => Math.Max(1, Math.Min(LoadTruckLevelMax, (outboundBays?.Count ?? 0) * LoadTrucksPerDock));

        /// <summary>다음 1대 값: 첫 1대 무료(시작 세트), n번째 유료 = 기본 × 비율^(n−1).</summary>
        public int LoadTruckCost => LoadTruckCostAt(LoadTrucks);

        /// <summary>owned대를 가졌을 때 다음 1대 값.</summary>
        public int LoadTruckCostAt(int owned) => owned == 0 ? 0 : (int)Math.Round(config.OutboundTruckPrice * Math.Pow(config.OutboundTruckRate, owned - 1));

        public bool CanBuyLoadTruck => LoadTrucks < LoadTruckCap && wallet.Cash.CurrentValue >= LoadTruckCost;

        public bool TryBuyLoadTruck()
        {
            if (!CanBuyLoadTruck || !wallet.TrySpend(LoadTruckCost, what: "상차 트럭")) return false;
            truckStep.Value++;
            trucksVersion.Value++;
            return true;
        }

        /// <summary>트럭 단계가 열리는 레벨: 새 물류센터는 N단계 = 센터 레벨 N, 다른 씬은 표(`truckSteps`)의 해금 레벨.</summary>
        public int TruckStageLevel(int stage) => centerLevel != null ? stage : config.TruckSteps[stage - 1].unlockLevel;

        /// <summary>그 트럭 단계가 아직 안 열렸나.</summary>
        public bool TruckStageLocked(int stage) => (centerLevel?.Invoke() ?? level.Level.CurrentValue) < TruckStageLevel(stage);

        /// <summary>다음 단계. 최대면 false.</summary>
        public bool TryGetNextLoadStage(out PlayerUpgradeStep next)
        {
            var steps = config.TruckSteps;
            next = LoadStage < steps.Length ? steps[LoadStage] : default;
            return LoadStage < steps.Length;
        }

        /// <summary>트럭이 1대 이상 · 다음 단계가 있고 · 레벨 · 보유 재화가 될 때.</summary>
        public bool CanUpgradeLoadTrucks
            => LoadTrucks > 0 && TryGetNextLoadStage(out var next) && !TruckStageLocked(LoadStage + 1) && wallet.Cash.CurrentValue >= next.cost;

        public bool TryUpgradeLoadTrucks()
        {
            if (!CanUpgradeLoadTrucks) return false;
            TryGetNextLoadStage(out var next);
            if (!wallet.TrySpend(next.cost, what: "상차 트럭 강화")) return false;
            loadStage = LoadStage + 1;
            trucksVersion.Value++;
            return true;
        }

        // ── 하차 트럭 (M56-6): 색 없이 대수 · 단계. 새 게임 0대 · 첫 1대 무료(시작 세트, 튜토리얼에서 받음 — M56-12 사용자 2026-12-16) ──
        int unloadTrucks;
        int unloadStage = 1;

        /// <summary>가진 하차 트럭 수 (새 게임 = 0, 전화기 [트럭]에서 첫 1대 ₩0).</summary>
        public int UnloadTrucks => unloadTrucks;

        /// <summary>하차 트럭 단계 1 ~ 4 (모든 트럭 같이, M56-7 강화).</summary>
        public int UnloadStage => Math.Max(1, unloadStage);

        /// <summary>살 수 있는 최대 = max(1, 놓인 하차장 × 1곳 최대).</summary>
        public int UnloadTruckCap => Math.Max(1, (inboundBays?.Count ?? 0) * logistics.InboundTrucksPerDock);

        /// <summary>다음 1대 값: 첫 1대 무료, n번째 유료 = 기본 × 비율^(n−1).</summary>
        public int UnloadTruckCost => UnloadTruckCostAt(unloadTrucks);

        /// <summary>owned대를 가졌을 때 다음 1대 값.</summary>
        public int UnloadTruckCostAt(int owned) => owned == 0 ? 0 : (int)Math.Round(logistics.InboundTruckPrice * Math.Pow(logistics.InboundTruckRate, owned - 1));

        public bool CanBuyUnloadTruck => unloadTrucks < UnloadTruckCap && wallet.Cash.CurrentValue >= UnloadTruckCost;

        public bool TryBuyUnloadTruck()
        {
            if (!CanBuyUnloadTruck || !wallet.TrySpend(UnloadTruckCost, what: "하차 트럭")) return false;
            unloadTrucks++;
            trucksVersion.Value++;
            return true;
        }

        /// <summary>하차 다음 단계 — 레벨 · 비용은 상차와 같은 표(`truckSteps`, 엑셀 같은 값 · 따로 삼, M56-7). 최대면 false.</summary>
        public bool TryGetNextUnloadStage(out PlayerUpgradeStep next)
        {
            var steps = config.TruckSteps;
            next = UnloadStage < steps.Length ? steps[UnloadStage] : default;
            return UnloadStage < steps.Length;
        }

        public bool CanUpgradeUnloadTrucks
            => unloadTrucks > 0 && TryGetNextUnloadStage(out var next) && !TruckStageLocked(UnloadStage + 1) && wallet.Cash.CurrentValue >= next.cost;

        public bool TryUpgradeUnloadTrucks()
        {
            if (!CanUpgradeUnloadTrucks) return false;
            TryGetNextUnloadStage(out var next);
            if (!wallet.TrySpend(next.cost, what: "하차 트럭 강화")) return false;
            unloadStage = UnloadStage + 1;
            trucksVersion.Value++;
            return true;
        }

        /// <summary>세이브용 [상차, 하차] (`truckCounts` · `truckStages` 칸, 세이브 11).</summary>
        public int[] TruckCounts => new[] { LoadTrucks, unloadTrucks };
        public int[] TruckStages => new[] { LoadStage, UnloadStage };

        /// <summary>세이브 불러오기 · 디버그: [0] 상차 · [1] 하차 대수 · 단계. 하차가 없으면 1대 · 1단계.</summary>
        public void RestoreTrucks(int[] counts, int[] stages)
        {
            truckStep.Value = counts != null && counts.Length > 0 ? Math.Max(0, counts[0]) : 0;
            unloadTrucks = counts != null && counts.Length > 1 ? Math.Max(0, counts[1]) : 1;
            loadStage = Math.Clamp(stages != null && stages.Length > 0 ? stages[0] : 1, 1, config.TruckSteps.Length);
            unloadStage = Math.Clamp(stages != null && stages.Length > 1 ? stages[1] : 1, 1, config.TruckSteps.Length);
            trucksVersion.Value++;
        }

        /// <summary>지금 최대 적재 수.</summary>
        public int Capacity => carryStep.Value == 0 ? config.MaxCarry : (int)config.CarrySteps[carryStep.Value - 1].value;

        /// <summary>지금 이동 속도 (m/s).</summary>
        public float MoveSpeed => speedStep.Value == 0 ? config.MoveSpeed : config.SpeedSteps[speedStep.Value - 1].value;

        /// <summary>그 종류의 이름 · 값 (단계 0 = 기본). 팝업 표시용.</summary>
        public string CurrentName(PlayerUpgradeKind kind)
        {
            var step = Step(kind).Value;
            if (step > 0) return Steps(kind)[step - 1].name;
            return kind == PlayerUpgradeKind.Carry ? "기본" : "기본 속도";
        }

        /// <summary>다음 단계. 없으면(최대) false.</summary>
        public bool TryGetNext(PlayerUpgradeKind kind, out PlayerUpgradeStep next)
        {
            var steps = Steps(kind);
            var step = Step(kind).Value;
            next = step < steps.Length ? steps[step] : default;
            return step < steps.Length;
        }

        /// <summary>다음 단계가 있고, 레벨이 됐고, 보유 재화가 충분한가.</summary>
        public bool CanBuy(PlayerUpgradeKind kind)
            => TryGetNext(kind, out var next) && level.Level.CurrentValue >= next.unlockLevel && wallet.Cash.CurrentValue >= next.cost;

        public bool TryBuy(PlayerUpgradeKind kind)
        {
            if (!CanBuy(kind)) return false;
            TryGetNext(kind, out var next);
            if (!wallet.TrySpend(next.cost, what: kind == PlayerUpgradeKind.Carry ? "힘 업그레이드" : "이동 속도 업그레이드")) return false;
            Step(kind).Value++;
            return true;
        }

        PlayerUpgradeStep[] Steps(PlayerUpgradeKind kind) => kind switch
        {
            PlayerUpgradeKind.Carry => config.CarrySteps,
            _ => config.SpeedSteps,
        };

        ReactiveProperty<int> Step(PlayerUpgradeKind kind) => kind switch
        {
            PlayerUpgradeKind.Carry => carryStep,
            _ => speedStep,
        };

        /// <summary>세이브 불러오기 (M31-9): 적재 · 이동 속도를 바로 넣는다 (돈 · 연출 없음). 트럭은 `RestoreTrucks`.</summary>
        public void Restore(int carry, int speed)
        {
            carryStep.Value = System.Math.Clamp(carry, 0, config.CarrySteps.Length); // M56-10 5 → 4단계 — 옛 값이 넘지 않게
            speedStep.Value = System.Math.Clamp(speed, 0, config.SpeedSteps.Length);
        }

        public void Dispose()
        {
            carryStep.Dispose();
            speedStep.Dispose();
            truckStep.Dispose();
            trucksVersion.Dispose();
        }
    }
}
