using System;
using System.Collections.Generic;

namespace APC.Rules
{
    /// <summary>레벨 = 번 돈 누계 표 (R1-2에서 `LevelProgress.EarnedFor`에서 떼어냄).</summary>
    public static class LevelTable
    {
        /// <summary>레벨 lv(1부터)에 필요한 누적 번 돈. 표 밖이면 0.</summary>
        public static int EarnedFor<T>(IReadOnlyList<T> stages, Func<T, int> earnedRequired, int lv)
            => lv >= 1 && lv <= stages.Count ? earnedRequired(stages[lv - 1]) : 0;
    }
}
