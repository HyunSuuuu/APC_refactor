using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Staff;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Economy
{
    /// <summary>끝난 하루의 정산 내역 (정산 영수증).</summary>
    public sealed class SettlementResult
    {
        public int Day { get; internal set; }

        /// <summary>그날 번 돈.</summary>
        public int Income { get; internal set; }

        /// <summary>그날 떠난 상차 트럭 수 · 실린 상자 수.</summary>
        public int Trucks { get; internal set; }
        public int Boxes { get; internal set; }

        /// <summary>준 일급, 그 밖에 쓴 돈.</summary>
        public int Wages { get; internal set; }
        public int Other { get; internal set; }

        /// <summary>일급을 못 받은 알바와 밀린 금액 (M50-11) — 고용 순서로 전액 줄 수 있는 알바만 받는다 (부분 지급 없음).</summary>
        public List<(StaffWorker worker, int owed)> Unpaid { get; internal set; }

        /// <summary>번 돈 − 쓴 돈, 정산 뒤 보유 재화.</summary>
        public int Total { get; internal set; }
        public int CashAfter { get; internal set; }
    }

    /// <summary>
    /// 하루 시계와 정산 (GDD 8.1 · 8.2). 씬에 하나 둔다 (Site/Logistics).
    /// 하루 = `EconomyConfig.DayLengthSeconds`초. `Time.deltaTime`으로 흐르므로 시간을 멈추는 창 · 일시정지 중엔 멈춘다. 첫날은 `CenterConfig.FirstDayHour`시에 시작한다.
    /// 하루가 끝나면 일급을 주고 바로 다음 날로 넘긴 뒤, 끝난 하루의 정산을 보여 준다 (보기만 하는 영수증).
    /// </summary>
    public sealed class DayService : MonoBehaviour
    {
        const int DayMinutes = 24 * 60, ClockStep = 10;

        /// <summary>측정 도구: 시계를 멈춘다 (정산 창이 뜨지 않게).</summary>
        public static bool Frozen;

        [Inject] Visuals.DayLighting dayLighting;
        [Inject] Toasts toasts;
        [Inject] Wallet wallet;
        [Inject] GameDatabase database;
        [Inject] StaffService staff;

        readonly ReactiveProperty<bool> started = new(false);
        readonly ReactiveProperty<float> remaining = new(0f);
        readonly Subject<SettlementResult> settlementReady = new();
        readonly Subject<Unit> newDay = new();

        int settled; // 끝낸 하루 수
        int dayTrucks, dayBoxes, dayIncome; // 오늘 집계

        /// <summary>첫날 시계가 돌기 시작했나.</summary>
        public ReadOnlyReactiveProperty<bool> Started => started;

        /// <summary>오늘 남은 시간 (초).</summary>
        public ReadOnlyReactiveProperty<float> Remaining => remaining;

        /// <summary>하루가 끝나 정산 내역이 나왔다 (정산 팝업이 구독).</summary>
        public Observable<SettlementResult> OnSettlementReady => settlementReady;

        /// <summary>다음 날이 됐다.</summary>
        public Observable<Unit> OnNewDay => newDay;

        /// <summary>날마다 쓴 돈 (달력).</summary>
        public SpendLedger Spends { get; } = new();

        /// <summary>지금 며칠째인가 (1 = 첫날).</summary>
        public int Day => settled + 1;

        float Length => database.Economy.DayLengthSeconds;

        /// <summary>지금 시각 (분, 10분 단위).</summary>
        public int ClockMinute => !started.Value ? 0
            : Mathf.Min(DayMinutes - ClockStep, Mathf.FloorToInt((1f - remaining.Value / Length) * DayMinutes / ClockStep) * ClockStep);

        /// <summary>시간대 — HUD 그림에만 쓴다 (1 오전 06시 · 2 오후 12시 · 3 새벽 0시부터).</summary>
        public int ClockPhase => ClockMinute < 6 * 60 ? 3 : ClockMinute < 12 * 60 ? 1 : 2;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Frozen = false;

        void Awake()
        {
            if (dayLighting == null) Spawn.Resolver?.Inject(gameObject.AddComponent<Visuals.DayLighting>()); // 시간대 조명 — 씬에 따로 두면 그쪽 값
        }

        void Start()
        {
            wallet.Spent.Subscribe(s => Spends.Add(Day, s.kind, s.amount)).AddTo(this);
            wallet.Earned.Subscribe(amount => dayIncome += amount).AddTo(this);
        }

        void OnDestroy()
        {
            started.Dispose();
            remaining.Dispose();
            settlementReady.Dispose();
            newDay.Dispose();
        }

        void Update()
        {
            if (!started.Value || Frozen) return;
            remaining.Value = Mathf.Max(0f, remaining.Value - Time.deltaTime);
            if (remaining.Value <= 0f) EndDay();
        }

        /// <summary>첫날 시계를 돌린다 (새 게임). 이미 돌고 있으면 아무 일 없다.</summary>
        public void Begin()
        {
            if (!started.Value) StartDay();
        }

        void StartDay()
        {
            remaining.Value = settled == 0 ? Length * (1f - database.Center.FirstDayHour / 24f) : Length;
            started.Value = true;
        }

        /// <summary>상차 트럭이 떠났다 (OutboundBay).</summary>
        public void CountShipment(int boxes)
        {
            dayTrucks++;
            dayBoxes += boxes;
        }

        /// <summary>하루를 지금 끝낸다 (GDD 8.2, 디버그도 부름): 일급을 주고 바로 다음 날로 넘긴 뒤, 끝난 하루의 정산을 알린다.</summary>
        public void EndDay()
        {
            if (!started.Value) return;
            var unpaid = staff.PayWages();
            if (unpaid.Count > 0) toasts.Show(ToastKind.Unpaid, database.AlbaMessage("msg_unpaid", unpaid.Count));
            var wages = Spends.Of(Day, SpendKind.Wage);
            var spent = Spends.Total(Day);
            var result = new SettlementResult
            {
                Day = Day, Income = dayIncome, Trucks = dayTrucks, Boxes = dayBoxes, Unpaid = unpaid,
                Wages = wages, Other = spent - wages, Total = dayIncome - spent, CashAfter = wallet.Cash.CurrentValue,
            };
            settled++;
            dayTrucks = dayBoxes = dayIncome = 0;
            StartDay();
            newDay.OnNext(Unit.Default);
            settlementReady.OnNext(result);
        }

        /// <summary>세이브용 하루 상태 (M31-9).</summary>
        [System.Serializable]
        public sealed class State
        {
            public int settled, dayIncome, dayTrucks, dayBoxes;
            public float remaining;
        }

        public State Capture() => new() { settled = settled, remaining = remaining.Value, dayIncome = dayIncome, dayTrucks = dayTrucks, dayBoxes = dayBoxes };

        /// <summary>세이브 불러오기 (M31-9): 저장한 날을 남은 시간부터 이어 한다.</summary>
        public void Restore(State state)
        {
            settled = state.settled;
            dayIncome = state.dayIncome;
            dayTrucks = state.dayTrucks;
            dayBoxes = state.dayBoxes;
            StartDay();
            remaining.Value = Mathf.Clamp(state.remaining, 0f, Length);
        }
    }
}
