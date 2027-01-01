using System;
using R3;
using UnityEngine;

namespace APC.Core
{
    /// <summary>쓴 돈의 종류 (달력 지출 말풍선, UI 문서 23).</summary>
    public enum SpendKind { Facility, Hire, Wage, Training, Repair }

    /// <summary>돈 (GDD 8.1) — 보유 재화 하나. 주운 돈은 바로 들어오고, 처음부터 번 돈을 따로 센다.</summary>
    public sealed class Wallet : IDisposable
    {
        readonly ReactiveProperty<int> cash;
        readonly ReactiveProperty<int> totalEarned = new(0);
        readonly Subject<int> earned = new();
        readonly Subject<(SpendKind kind, int amount, string what)> spent = new();

        public Wallet(int startingCash)
        {
            cash = new ReactiveProperty<int>(Mathf.Max(0, startingCash));
        }

        /// <summary>보유 재화.</summary>
        public ReadOnlyReactiveProperty<int> Cash => cash;

        /// <summary>처음부터 번 돈 (₩).</summary>
        public ReadOnlyReactiveProperty<int> TotalEarned => totalEarned;

        /// <summary>번 돈 (주운 현금 = 상차 보상 · 금 · 보너스). 환불 · 디버그는 아님.</summary>
        public Observable<int> Earned => earned;

        /// <summary>쓴 돈 (환불이면 음수). `what` = 산 것의 이름 (빠른 영수증, 없으면 null). 디버그는 아님.</summary>
        public Observable<(SpendKind kind, int amount, string what)> Spent => spent;

        /// <summary>쓴 돈을 돌려준다 — 그날 지출에서도 뺀다.</summary>
        public void Refund(int amount, SpendKind kind)
        {
            Add(amount);
            spent.OnNext((kind, -amount, null));
        }

        /// <summary>번 돈으로 세지 않고 더한다 (판매 · 오프라인 수익 · 디버그).</summary>
        public void Add(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), "음수는 Spend로 처리하세요.");
            cash.Value += amount;
        }

        /// <summary>주운 돈을 받는다 — 번 돈으로 센다.</summary>
        public void Earn(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            cash.Value += amount;
            totalEarned.Value += amount;
            if (amount > 0) earned.OnNext(amount);
        }

        /// <summary>전액을 낼 수 있을 때만 차감한다 (고용금, 시급).</summary>
        public bool TrySpend(int amount, SpendKind kind = SpendKind.Facility, string what = null)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (cash.Value < amount) return false;
            cash.Value -= amount;
            if (amount > 0) spent.OnNext((kind, amount, what));
            return true;
        }

        /// <summary>가진 만큼만 차감하고 실제로 낸 금액을 돌려준다 (구매 패드의 부분 투입, GDD 4.4).</summary>
        public int SpendUpTo(int amount)
        {
            var paid = Mathf.Clamp(amount, 0, cash.Value);
            cash.Value -= paid;
            if (paid > 0) spent.OnNext((SpendKind.Facility, paid, null));
            return paid;
        }

        /// <summary>세이브 불러오기 (M31-9).</summary>
        public void Restore(int savedCash, int savedEarned)
        {
            cash.Value = savedCash;
            totalEarned.Value = Mathf.Max(0, savedEarned);
        }

        public void Dispose()
        {
            cash.Dispose();
            totalEarned.Dispose();
            earned.Dispose();
            spent.Dispose();
        }
    }
}
