using System;
using R3;
using UnityEngine;

namespace APC.Core
{
    /// <summary>쓴 돈의 종류 (달력 지출 말풍선, UI 문서 23).</summary>
    public enum SpendKind { Facility, Hire, Wage, Training, Repair }

    /// <summary>
    /// 돈 (GDD 8.1, 9.5). 두 칸으로 나뉜다.
    /// - <see cref="Cash"/> = **보유 재화**: 실제로 쓰는 돈 (구매 패드 · 고용).
    /// - <see cref="Piggy"/> = **저금통**: 오늘 주운 돈. 쓸 수 없고, 하루 끝 영수증 때 보유 재화로 옮겨진다 (M26-3).
    /// </summary>
    public sealed class Wallet : IDisposable
    {
        readonly ReactiveProperty<int> cash;
        readonly ReactiveProperty<int> piggy = new(0);
        readonly Subject<int> earned = new();
        readonly Subject<(SpendKind kind, int amount, string what)> spent = new();

        public Wallet(int startingCash)
        {
            cash = new ReactiveProperty<int>(Mathf.Max(0, startingCash));
        }

        /// <summary>보유 재화 (쓸 수 있는 돈).</summary>
        public ReadOnlyReactiveProperty<int> Cash => cash;

        /// <summary>저금통 (이번 파트에 주운 돈, 쓸 수 없음).</summary>
        public ReadOnlyReactiveProperty<int> Piggy => piggy;

        /// <summary>번 돈 (주운 현금 = 상차 보상 · 금 · 보너스). 누적이 레벨 진행이 된다 (M23-4, XP 대신). 환불 · 디버그 · 정산 이동은 아님.</summary>
        public Observable<int> Earned => earned;

        /// <summary>쓴 돈 (환불이면 음수). `what` = 산 것의 이름 (빠른 영수증, 없으면 null). 정산 · 디버그는 아님.</summary>
        public Observable<(SpendKind kind, int amount, string what)> Spent => spent;

        /// <summary>쓴 돈을 돌려준다 — 그날 지출에서도 뺀다.</summary>
        public void Refund(int amount, SpendKind kind)
        {
            Add(amount);
            spent.OnNext((kind, -amount, null));
        }

        /// <summary>보유 재화에 바로 더한다 (정산 · 디버그).</summary>
        public void Add(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), "음수는 Spend로 처리하세요.");
            cash.Value += amount;
        }

        /// <summary>
        /// true면 주운 돈이 저금통 대신 보유 재화로 바로 간다. **M28-1부터 늘 true** — 저금통은 확장용 하나(사장실 장 확장 발판)이고,
        /// 주운 돈은 바로 지갑으로 (옛 M26: 저금통에 모았다가 영수증 때 지갑으로).
        /// </summary>
        public bool DirectToCash { get; set; } = true;

        /// <summary>주운 현금을 저금통에 넣는다 (현금 존). DirectToCash면 보유 재화로.</summary>
        public void AddToPiggy(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (DirectToCash) cash.Value += amount;
            else piggy.Value += amount;
            if (amount > 0) earned.OnNext(amount);
        }

        /// <summary>하루 끝 영수증 [확인] (M26-3): 저금통을 비우고 보유 재화를 영수증 계산 결과로. 파산이면 음수 (M26-6).</summary>
        public void SettleDay(int cashAfter)
        {
            piggy.Value = 0;
            cash.Value = cashAfter;
        }

        /// <summary>전액을 낼 수 있을 때만 보유 재화에서 차감한다 (고용금, 시급).</summary>
        public bool TrySpend(int amount, SpendKind kind = SpendKind.Facility, string what = null)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (cash.Value < amount) return false;
            cash.Value -= amount;
            if (amount > 0) spent.OnNext((kind, amount, what));
            return true;
        }

        /// <summary>가진 만큼만 보유 재화에서 차감하고 실제로 낸 금액을 돌려준다 (구매 패드의 부분 투입, GDD 4.4).</summary>
        public int SpendUpTo(int amount)
        {
            var paid = Mathf.Clamp(amount, 0, Mathf.Max(0, cash.Value)); // 파산 중엔 음수
            cash.Value -= paid;
            if (paid > 0) spent.OnNext((SpendKind.Facility, paid, null));
            return paid;
        }

        public void Dispose()
        {
            cash.Dispose();
            piggy.Dispose();
            earned.Dispose();
            spent.Dispose();
        }
    }
}
