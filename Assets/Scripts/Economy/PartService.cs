using System.Collections.Generic;
using APC.Contracts;
using APC.Core;
using APC.Site;
using APC.Staff;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Economy
{
    /// <summary>하루 끝 영수증 내역 (정산 팝업에 표시, M26-3 · 4 · 5 · 6). [확인] 때 PartService.Confirm이 그대로 적용한다.</summary>
    public sealed class SettlementResult
    {
        public int Day { get; internal set; }

        /// <summary>튜토리얼 끝 정산 (일차 · 공과금에 안 셈, 영수증 `튜토리얼`).</summary>
        public bool Tutorial { get; internal set; }

        /// <summary>오늘 수입 = 저금통 (주운 돈).</summary>
        public int Income { get; internal set; }

        /// <summary>오늘 떠난 상차 트럭 수 · 실린 상자 수.</summary>
        public int Trucks { get; internal set; }
        public int Boxes { get; internal set; }

        /// <summary>낸 알바비 (그날 근무한 파트 수 × 파트 시급).</summary>
        public int Wages { get; internal set; }

        /// <summary>오늘 쓴 돈 중 알바비가 아닌 것 (새 물류센터만).</summary>
        public int Other { get; internal set; }

        /// <summary>
        /// 일급을 못 받은 알바와 못 준 금액(`밀린 + 오늘`) (M50-11): 고용 순서로 전부 낼 수 있는 알바만 받고(부분 없음, 뒤 알바는 받을 수 있음),
        /// 못 받으면 [확인] 때 밀린 일급 · 날 수 +1 → 출근 때 도망 확률. 옛 스트레스 급등(M44-2) · 벌금 · 고용청 딱지(M26-5)는 삭제.
        /// </summary>
        public List<(StaffWorker worker, int owed)> Unpaid { get; } = new();

        /// <summary>오늘 공과금 (공과금 날만, 밀린 것 빼고): 토지세 · 전기세 · 수도세.</summary>
        public int Land { get; internal set; }
        public int Electricity { get; internal set; }
        public int Water { get; internal set; }
        public int UtilityToday => Land + Electricity + Water;

        /// <summary>오늘 청구 = (밀린 금액 + 이자) + 오늘 공과금. 0이면 낼 것 없음.</summary>
        public int Charge { get; internal set; }

        /// <summary>청구를 다 냈다 (부분 납부 없음).</summary>
        public bool ChargePaid { get; internal set; }

        /// <summary>[확인] 뒤 남는 미납 금액 (다음 날 이자 붙어 다시 청구).</summary>
        public int Arrears { get; internal set; }

        /// <summary>[확인] 뒤 공과금을 못 낸 횟수 (이만큼 = 파산 기준 횟수면 파산).</summary>
        public int Misses { get; internal set; }

        /// <summary>미납이면 파산까지 남은 날 (0 = 없음).</summary>
        public int DaysToBankrupt { get; internal set; }

        /// <summary>다음 공과금까지 남은 날 · 지금 기준 금액.</summary>
        public int NextUtilityDays { get; internal set; }
        public int NextUtilityAmount { get; internal set; }

        /// <summary>이번 [확인]으로 파산한다 (재화 음수 · 알바 0 · 불 꺼짐, M26-6).</summary>
        public bool GoBankrupt { get; internal set; }

        /// <summary>파산 중 (이번에 됐거나 아직 못 갚음).</summary>
        public bool Bankrupt { get; internal set; }

        /// <summary>[확인] 뒤 보유 재화 (파산이면 음수).</summary>
        public int CashAfter { get; internal set; }

        /// <summary>보유 재화 변화.</summary>
        public int Total { get; internal set; }
    }

    /// <summary>
    /// 시간 흐름 · 하루 끝 영수증 (M26, 콘텐츠 기획 엑셀). 씬에 하나 둔다 (Site/Logistics).
    /// 하루 = 오전(1) → 오후(2) → 새벽(3) 파트, 파트마다 `partLengthSeconds`(180초). `Time.deltaTime`으로 흐르므로 팝업 · 일시정지 중엔 멈춘다.
    /// **모든 파트에 하차 · 상차**가 함께 열리고, 파트가 바뀌어도 정차한 트럭은 다 끝낼 때까지 남는다 (파트 = 시간 표시 · 근무 교대).
    /// 파트가 바뀔 때 OnShift(교대 배너), 근무 파트가 아닌 알바는 퇴근 · 근무 파트인 알바는 출근 (StaffService가 Part를 구독).
    /// 새벽이 끝나면 영수증(OnSettlementReady → 정산 팝업, 게임 멈춤) → [확인] Confirm → 저금통을 지갑으로 · 알바비 · 공과금 · 벌금 · 파산 적용 → 다음 날 오전.
    /// 공과금(`utilityIntervalDays`일마다) = 토지세(열린 칸) + 전기세(벨트 칸) + 수도세(알바 수). 못 내면 밀린 금액에 하루 이자를 붙여 매일 청구,
    /// 공과금 날에 `bankruptMisses`번 못 내면 파산 — 밀린 금액만큼 재화가 음수가 되고 알바가 모두 떠나고 불이 꺼진다. 계속 플레이, 재화가 0 이상이 되면 불이 다시 켜진다.
    /// 튜토리얼(사무실 전, 2026-11-20): 트럭 뒷문 단계에서 시계 없는 1파트(BeginTutorialPart, 하차만) → 선반에 놓으면 2파트(ShiftTutorial, 상차만) → 튜토리얼이 EndPart → 튜토리얼 영수증 → [확인] → 진짜 1일차 오전.
    /// </summary>
    public sealed class PartService : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Logistics.ConveyorBelt> conveyorBelts; // R3-1
        [Inject] APC.Visuals.DayLighting dayLighting; // R2-5
        [Inject] APC.Core.Toasts toasts; // R5-2: 옛 정적 UI.ToastQueue
        [Inject] APC.Rules.IMetrics metrics; // R5-2
        [Inject] APC.Core.Wallet playerWallet; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [Inject] Contracts.ContractService contracts; // R2-5
        [Inject] Site.FullMap fullMap; // 새 물류센터에만 (N0-2) — 파트 시계가 멈춰 있다
        /// <summary>하루 파트 수 (오전 · 오후 · 새벽).</summary>
        public const int PartsPerDay = 3;

        static readonly string[] PartNames = { "", "오전", "오후", "새벽" };

        readonly ReactiveProperty<int> part = new(0);
        readonly ReactiveProperty<float> remaining = new(0f);
        readonly Subject<SettlementResult> settlementReady = new();
        readonly Subject<Unit> shift = new();
        readonly Subject<Unit> newDay = new();

        SettlementResult pending;
        int settled; // 끝낸 하루 수 (튜토리얼 제외)
        int dayTrucks, dayBoxes; // 하루 집계, [확인] 때 0
        int dayIncome; // 오늘 주운 돈 (M28-1: 주운 돈은 바로 지갑 — 영수증 '오늘 수입' 줄)

        // 고정지출 · 파산 (M26-4 · 5 · 6)
        int arrears;
        int misses;

        /// <summary>튜토리얼 하차 트럭 상자 수 = 첫 상차 트럭 싣는 수 (튜토리얼_1 설정 8, M46-11).</summary>
        public const int TutorialBoxes = 8;

        /// <summary>사무실 전 튜토리얼 구간 (파트 0 또는 튜토리얼 파트): 하차 트럭은 첫 대만 받는다.</summary>
        public static bool TutorialPhase(PartService parts) => parts != null && !Site.StartSequence.OfficeBuilt && (parts.Tutorial || parts.part.Value == 0); // R2-5: 옛 정적 속성 — 서비스를 인자로

        /// <summary>현재 파트 번호 (1 오전 · 2 오후 · 3 새벽). 0이면 아직 시작 전 (사무실 전).</summary>
        public ReadOnlyReactiveProperty<int> Part => part;

        /// <summary>이번 파트 남은 시간 (초).</summary>
        public ReadOnlyReactiveProperty<float> Remaining => remaining;

        /// <summary>하루가 끝나 영수증 내역이 나왔다 (정산 팝업이 구독).</summary>
        public Observable<SettlementResult> OnSettlementReady => settlementReady;

        /// <summary>하루 안에서 다음 파트로 넘어갔다 (파트 교대 배너가 구독).</summary>
        public Observable<Unit> OnShift => shift;

        public bool IsRunning => part.Value > 0 && pending == null;

        /// <summary>새 물류센터는 파트가 없다 (GDD 8.2): 하루가 1파트로 쭉 흐르고, 끝나면 일급만 나가고 바로 다음 날. 교대 · 공과금 · 파산은 없다. 조명도 늘 낮.</summary>
        public bool Partless => fullMap.IsCenter();

        /// <summary>파트 없는 하루가 끝나 다음 날이 됐다.</summary>
        public Observable<Unit> OnNewDay => newDay;

        /// <summary>날마다 쓴 돈 (달력).</summary>
        public SpendLedger Spends { get; } = new();

        const int DayMinutes = 24 * 60, ClockStep = 10;
        const float FirstDayStart = 6f / 24f; // 첫날은 06:00(오전)부터 `임시`

        /// <summary>파트 없는 하루의 시계 (분, 10분 단위).</summary>
        public int ClockMinute => CurrentPartLength <= 0f ? 0
            : Mathf.Min(DayMinutes - ClockStep, Mathf.FloorToInt((1f - remaining.Value / CurrentPartLength) * DayMinutes / ClockStep) * ClockStep);

        /// <summary>파트 없는 하루의 시간대 — HUD 그림에만 쓴다 (1 오전 06시 · 2 오후 12시 · 3 새벽 0시부터).</summary>
        public int ClockPhase => ClockMinute < 6 * 60 ? 3 : ClockMinute < 12 * 60 ? 1 : 2;

        /// <summary>튜토리얼 파트 중 (시계가 흐르지 않음).</summary>
        public bool Tutorial { get; private set; }

        /// <summary>지금 일차 = 끝낸 하루 + 1 (튜토리얼은 세지 않음).</summary>
        public int Day => settled + 1;

        /// <summary>파산 중 (M26-6): 재화가 0 이상이 될 때까지 불이 꺼져 있다.</summary>
        public bool Bankrupt { get; private set; }

        /// <summary>밀린 공과금 (다음 영수증에 이자를 붙여 청구).</summary>
        public int Arrears => arrears;

        /// <summary>파트 이름 (오전 · 오후 · 새벽). 0이면 빈 글자.</summary>
        public static string PartName(int number) => number >= 1 && number <= PartsPerDay ? PartNames[number] : "";

        /// <summary>튜토리얼 하차 파트를 시작한다 (파트 0일 때만, 시계 없음).</summary>
        public void BeginTutorialPart()
        {
            if (part.Value != 0) return;
            Tutorial = true;
            remaining.Value = 0f;
            part.Value = InboundPart;
        }

        /// <summary>튜토리얼: 하차 파트 → 상차 파트 (파트 교대 배너).</summary>
        public void ShiftTutorial()
        {
            if (!Tutorial || part.Value != InboundPart) return;
            part.Value = OutboundPart;
            shift.OnNext(Unit.Default);
        }

        /// <summary>알바가 스트레스로 도망갔다 (M27-3): 영수증에 탈주처럼 벌금 · 딱지.</summary>

        /// <summary>상차 트럭이 떠났다 (OutboundBay).</summary>
        public void CountShipment(int boxes, int reward)
        {
            dayTrucks++;
            dayBoxes += boxes;
        }

        /// <summary>튜토리얼 하차 파트 번호 (튜토리얼은 하차 → 상차 순서로만 연다).</summary>
        public const int InboundPart = 1;

        /// <summary>튜토리얼 상차 파트 번호.</summary>
        public const int OutboundPart = 2;

        /// <summary>줄의 하차 트럭이 하차장에 들어가도 되는가: 사무실 전, 파트 진행 중 (튜토리얼은 하차 파트만).</summary>
        public static bool InboundOpen(PartService parts) => IsOpen(parts, InboundPart);

        /// <summary>새 상차 트럭이 들어와도 되는가: 사무실 전, 파트 진행 중 (튜토리얼은 상차 파트만).</summary>
        public static bool OutboundOpen(PartService parts) => IsOpen(parts, OutboundPart);

        static bool IsOpen(PartService parts, int number) => AlwaysOpen || parts == null || parts.part.Value == 0 || (parts.IsRunning && (!parts.Tutorial || parts.part.Value == number));

        /// <summary>타이쿤 시험 씬(TycoonTest): 하차 · 상차를 둘 다 열고 파트 시간도 흐르지 않는다 (정산 없음).</summary>
        public static bool AlwaysOpen;

        /// <summary>직전 하루 순수익 (저금통 가득 기준용).</summary>
        public int LastSettlement { get; private set; }

        /// <summary>이번 파트 길이 (초). 고용한 파트의 시급 비율에 쓴다.</summary>
        public float CurrentPartLength { get; private set; }

        /// <summary>사무실 저금통이 가득 찬 것으로 보는 금액 = MAX(최소값, 직전 순수익 × 배율).</summary>
        public int PiggyFullAmount
        {
            get
            {
                var economy = database.Economy;
                return Mathf.Max(economy.PiggyFullMin, Mathf.RoundToInt(LastSettlement * economy.PiggyFullRatio));
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            AlwaysOpen = false;
        }

        void Awake()
        {
            if (dayLighting == null) Spawn.Resolver?.Inject(gameObject.AddComponent<Visuals.DayLighting>()); // R2-5 주입 (Start부터 씀) // 시간대 조명 — 씬에 따로 두면 그쪽 값
        }

        void Start()
        {
            // 첫 회사(A사) 입고가 시작되는 순간 = 게임 시작에 1파트 시작 (GDD 10.6)
            contracts.OnContracted
                .Subscribe(_ =>
                {
                    if ((part.Value == 0 || Tutorial) && Site.StartSequence.OfficeBuilt) BeginPart(1);
                })
                .AddTo(this);
            playerWallet.Spent.Subscribe(s => Spends.Add(Day, s.kind, s.amount)).AddTo(this);
            playerWallet.Earned.Subscribe(amount => dayIncome += amount).AddTo(this);
            // 파산 복구: 재화가 0 이상이 되면 불이 다시 켜진다 (M26-6)
            playerWallet.Cash.Subscribe(cash =>
            {
                if (Bankrupt && cash >= 0) SetBankrupt(false);
            }).AddTo(this);
        }

        /// <summary>사무실을 지었을 때 (StartSequence, 옛 GDD 9.6): 파트 시계가 멈춰 있었으면 1파트를 시작한다.</summary>
        public void BeginFirstPart()
        {
            if ((part.Value == 0 || Tutorial) && contracts != null && contracts.HasAnyContract) BeginPart(1);
        }

        void OnDestroy()
        {
            part.Dispose();
            remaining.Dispose();
            settlementReady.Dispose();
            shift.Dispose();
            newDay.Dispose();
        }

        void Update()
        {
            if (!IsRunning || Tutorial || AlwaysOpen) return; // 타이쿤 시험: 교대하면 1파트 직무만 있는 알바가 모두 퇴근한다
            remaining.Value = Mathf.Max(0f, remaining.Value - Time.deltaTime);
            if (remaining.Value <= 0f) EndPart();
        }

        /// <summary>파트를 지금 끝낸다 (디버그 'End Part'). 새벽(또는 튜토리얼 상차 파트)이면 하루 끝 영수증.</summary>
        public void EndPart()
        {
            if (!IsRunning) return;
            if (Partless)
            {
                EndDay();
                return;
            }
            if (Tutorial && part.Value == InboundPart)
            {
                ShiftTutorial(); // 디버그 'End Part'
                return;
            }
            if (staffService != null) staffService.CountPartWorked(); // 이 파트 근무 = 알바비 1파트 몫
            if (!Tutorial && part.Value < PartsPerDay)
            {
                BeginPart(part.Value + 1);
                shift.OnNext(Unit.Default);
                return;
            }
            pending = BuildReceipt();
            settlementReady.OnNext(pending);
        }

        /// <summary>파트 없는 하루의 끝 (GDD 8.2): 일급을 주고 바로 다음 날로 넘긴 뒤, 끝난 하루의 정산을 보여 준다 (보기만 — `Confirm`할 것이 없다).</summary>
        void EndDay()
        {
            var unpaid = staffService != null ? staffService.PayWages() : new List<(StaffWorker, int)>();
            if (unpaid.Count > 0) toasts.Show(APC.Core.ToastKind.Unpaid, database.AlbaMessage("msg_unpaid", unpaid.Count));
            var wages = Spends.Of(Day, Core.SpendKind.Wage);
            var spent = Spends.Total(Day);
            var result = new SettlementResult
            {
                Day = Day, Income = dayIncome, Trucks = dayTrucks, Boxes = dayBoxes,
                Wages = wages, Other = spent - wages, Total = dayIncome - spent, CashAfter = playerWallet.Cash.CurrentValue,
            };
            result.Unpaid.AddRange(unpaid);
            settled++;
            dayTrucks = dayBoxes = dayIncome = 0;
            BeginPart(1);
            newDay.OnNext(Unit.Default);
            settlementReady.OnNext(result);
        }

        /// <summary>
        /// 영수증 계산 (M26-5, 순서 바뀜 2026-11-30): 쓸 수 있는 돈 = 보유 재화. (밀린 금액 + 이자) + 오늘 공과금을 먼저 한 번에 내고
        /// (모자라면 전액 미납), 남은 돈으로 알바비를 고용 순서로 낸다(못 받은 알바 = 탈주 + 벌금). 벌금은 마지막, 모자라면 미납에 더한다. 상태는 Confirm 전엔 바꾸지 않는다.
        /// </summary>
        SettlementResult BuildReceipt()
        {
            var economy = database.Economy;
            var wallet = playerWallet;
            var staff = staffService;
            var result = new SettlementResult
            {
                Day = Day,
                Tutorial = Tutorial,
                Income = dayIncome,
                Trucks = dayTrucks,
                Boxes = dayBoxes,
            };
            var pool = wallet.Cash.CurrentValue; // 주운 돈은 이미 지갑에 (M28-1)

            // 공과금 먼저 (2026-11-30): (밀린 금액 + 이자) + 오늘 공과금을 한 번에 — 모자라면 전액 미납
            var utilityDay = !Tutorial && !Bankrupt && Day % economy.UtilityIntervalDays == 0;
            if (utilityDay)
            {
                result.Land = UtilityLand(database.Economy, siteGrid);
                result.Electricity = UtilityElectricity(database.Economy, conveyorBelts);
                result.Water = UtilityWater(database.Economy, staffService); // 공과금이 먼저라 오늘 탈주할 알바도 수도 낸다
            }
            var interest = Mathf.CeilToInt(arrears * economy.ArrearsInterest);
            var utilityCharge = arrears + interest + result.UtilityToday;
            var utilityPaid = utilityCharge <= Mathf.Max(0, pool);
            if (utilityPaid) pool -= utilityCharge;

            // 남은 돈으로 알바비 (고용 순서): 밀린 일급 + 오늘을 전부 낼 수 있을 때만 (M50-11)
            if (staff != null)
            {
                foreach (var worker in staff.Workers)
                {
                    var owed = worker.Duty.UnpaidWage + staff.GetDayWage(worker);
                    if (owed <= 0) continue;
                    if (owed <= Mathf.Max(0, pool))
                    {
                        pool -= owed;
                        result.Wages += owed;
                    }
                    else result.Unpaid.Add((worker, owed));
                }
            }
            result.Charge = utilityCharge;
            result.ChargePaid = utilityPaid;
            result.Arrears = utilityPaid ? 0 : utilityCharge;
            result.Misses = utilityPaid ? 0 : misses + (utilityDay ? 1 : 0);

            result.GoBankrupt = !Bankrupt && result.Misses >= economy.BankruptMisses;
            if (result.GoBankrupt)
            {
                pool -= result.Arrears; // 밀린 금액만큼 재화가 음수로 (M26-6)
                result.Arrears = 0;
                result.Misses = 0;
            }
            result.Bankrupt = Bankrupt || result.GoBankrupt;
            result.CashAfter = pool;
            result.Total = pool - wallet.Cash.CurrentValue;

            var interval = economy.UtilityIntervalDays;
            result.NextUtilityDays = interval - Day % interval;
            var staffLeft = result.GoBankrupt || staff == null ? 0 : staff.Workers.Count; // 미납 알바도 남는다 (M44-2)
            result.NextUtilityAmount = UtilityLand(database.Economy, siteGrid) + UtilityElectricity(database.Economy, conveyorBelts) + staffLeft * economy.WaterPerStaff;
            if (result.Arrears > 0)
                result.DaysToBankrupt = (economy.BankruptMisses - result.Misses - 1) * interval + result.NextUtilityDays;
            return result;
        }

        static int UtilityLand(Data.EconomyConfig economy, Site.SiteGrid siteGrid)
            => siteGrid != null ? siteGrid.OpenedCells.Count * economy.LandTaxPerCell : 0;

        static int UtilityElectricity(Data.EconomyConfig economy, Core.Registry<Logistics.ConveyorBelt> belts)
        {
            var tiles = 0;
            if (belts != null) foreach (var belt in belts) tiles += Mathf.CeilToInt(belt.Length / economy.BeltTileLength - 0.01f);
            return tiles * economy.ElectricityPerBeltTile;
        }

        static int UtilityWater(Data.EconomyConfig economy, StaffService staffService)
            => staffService != null ? staffService.Workers.Count * economy.WaterPerStaff : 0;

        /// <summary>현재 부지 · 벨트 · 알바 기준 1회 공과금 총액 (오프라인 일평균 공과금 계산용).</summary>
        public static int EstimateUtilityPerCycle(Data.EconomyConfig economy, Site.SiteGrid siteGrid, StaffService staffService, Core.Registry<Logistics.ConveyorBelt> belts) => UtilityLand(economy, siteGrid) + UtilityElectricity(economy, belts) + UtilityWater(economy, staffService); // R2-5: 설정 · 부지 · 알바를 인자로

        /// <summary>영수증 [확인]: 계산한 대로 지갑 · 알바 · 미납 · 파산을 적용하고 다음 날 오전을 시작한다.</summary>
        public void Confirm()
        {
            if (pending == null) return;
            var result = pending;
            pending = null;

            var staff = staffService;
            if (staff != null)
            {
                foreach (var worker in staff.Workers) // 다 받은 알바는 0, 못 받은 알바는 밀린 일급 · 날 수 +1 (M50-11)
                {
                    var owed = 0;
                    foreach (var (who, amount) in result.Unpaid)
                    {
                        if (who == worker) owed = amount;
                    }
                    worker.Duty.UnpaidWage = owed;
                    worker.Duty.UnpaidDays = owed > 0 ? worker.Duty.UnpaidDays + 1 : 0;
                }
                if (result.Unpaid.Count > 0 && !result.GoBankrupt) toasts.Show(APC.Core.ToastKind.Unpaid, database.AlbaMessage("msg_unpaid", result.Unpaid.Count)); // 다음 날 시작 직후 (M50-15 · 16)
                if (result.GoBankrupt)
                {
                    foreach (var worker in new List<StaffWorker>(staff.Workers)) worker.Quit(); // 알바 0명 (M26-6)
                }
                staff.ResetDay();
            }
            arrears = result.Arrears;
            misses = result.Misses;
            playerWallet.SettleDay(result.CashAfter);
            if (result.GoBankrupt)
            {
                SetBankrupt(true);
                metrics.Log(APC.Rules.MetricEvents.Bankrupt, ("day", Day), ("cash", result.CashAfter));
            }
            else if (Bankrupt && result.CashAfter >= 0) SetBankrupt(false);
            LastSettlement = result.Total;
            if (!result.Tutorial) settled++;
            dayTrucks = dayBoxes = dayIncome = 0;
            BeginPart(1);
            if (!result.Tutorial) shift.OnNext(Unit.Default);
        }

        /// <summary>파산 상태 (M26-6). 불 꺼짐 연출은 Visuals.DayLighting이 이 값을 보고 한다 (2026-11-30). public = 디버그 토글.</summary>
        public void SetBankrupt(bool value) => Bankrupt = value;

        /// <summary>세이브용 하루 · 파트 상태 (M31-9).</summary>
        [System.Serializable]
        public sealed class State
        {
            public int settled, part, arrears, misses, dayIncome, dayTrucks, dayBoxes, lastSettlement;
            public float remaining;
            public bool bankrupt;
        }

        public State Capture() => new()
        {
            settled = settled, part = part.Value, remaining = remaining.Value, arrears = arrears, misses = misses,
            dayIncome = dayIncome, dayTrucks = dayTrucks, dayBoxes = dayBoxes,
            lastSettlement = LastSettlement, bankrupt = Bankrupt,
        };

        /// <summary>세이브 불러오기 (M31-9): 저장한 파트를 남은 시간부터 이어 한다. 영수증 대기 중(새벽 0초)이었으면 바로 다시 영수증.</summary>
        public void Restore(State state)
        {
            if (state == null || state.part <= 0) return;
            settled = state.settled;
            arrears = state.arrears;
            misses = state.misses;
            dayIncome = state.dayIncome;
            dayTrucks = state.dayTrucks;
            dayBoxes = state.dayBoxes;
            LastSettlement = state.lastSettlement;
            BeginPart(Mathf.Clamp(state.part, 1, PartsPerDay));
            remaining.Value = Mathf.Clamp(state.remaining, 0f, CurrentPartLength);
            SetBankrupt(state.bankrupt);
        }

        void BeginPart(int number)
        {
            Tutorial = false;
            CurrentPartLength = database.Economy.PartLengthSeconds * (Partless ? PartsPerDay : 1);
            remaining.Value = CurrentPartLength * (Partless && settled == 0 ? 1f - FirstDayStart : 1f);
            part.Value = number;
        }
    }
}
