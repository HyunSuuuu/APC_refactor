using System.Collections.Generic;
using APC.Core;
using R3;

namespace APC.Economy
{
    /// <summary>날마다 어디에 돈을 썼는지 (달력 · 지출 말풍선, UI 문서 22 · 23). `PartService`가 지갑의 지출을 그날 칸에 적는다.</summary>
    /// shortcut: 세이브에 안 들어간다 — 새 물류센터(`NewGame`)가 저장을 시작하면 `User.csv`에 칸을 더한다
    public sealed class SpendLedger
    {
        readonly Dictionary<(int day, SpendKind kind), int> amounts = new();
        readonly Subject<Unit> changed = new();

        /// <summary>적힌 금액이 바뀌었다.</summary>
        public Observable<Unit> OnChanged => changed;

        /// <summary>그날 그 종류로 쓴 돈. 환불은 음수로 적히므로 0 밑으로는 보이지 않는다.</summary>
        public int Of(int day, SpendKind kind) => amounts.TryGetValue((day, kind), out var amount) && amount > 0 ? amount : 0;

        /// <summary>그날 쓴 돈 합계 (0 = 지출 없음).</summary>
        public int Total(int day)
        {
            var sum = 0;
            foreach (var kind in Kinds) sum += Of(day, kind);
            return sum;
        }

        /// <summary>말풍선에 보이는 순서.</summary>
        public static readonly SpendKind[] Kinds = { SpendKind.Wage, SpendKind.Hire, SpendKind.Training, SpendKind.Repair, SpendKind.Facility };

        public static string Label(SpendKind kind) => kind switch
        {
            SpendKind.Wage => "알바 일급",
            SpendKind.Hire => "알바 고용",
            SpendKind.Training => "알바 교육",
            SpendKind.Repair => "선반 수리",
            _ => "시설 · 확장",
        };

        public void Add(int day, SpendKind kind, int amount)
        {
            if (amount == 0) return;
            amounts.TryGetValue((day, kind), out var before);
            amounts[(day, kind)] = before + amount;
            changed.OnNext(Unit.Default);
        }
    }
}
