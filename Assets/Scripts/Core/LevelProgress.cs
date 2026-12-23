using System;
using APC.Data;
using R3;

namespace APC.Core
{
    /// <summary>
    /// 레벨 (GDD 10). **M46-1 (2026-12-11, 레벨 디자인 엑셀)**: 레벨 = 장(Lv.1~5 = 3×3 → 5×5). 누적으로 번 돈(`Wallet.Earned`, GameManager가 연결)은
    /// 장 확장 저금통을 켜는 조건일 뿐이고, 레벨은 장이 넓어질 때(SiteExpansion.Expand → ReachLevel) 오른다. 마지막 장 = 최대 레벨.
    /// 이름(Xp · TotalXp)은 그대로 두고 단위만 ₩ — Xp = 처음부터 번 돈.
    /// </summary>
    public sealed class LevelProgress : IDisposable
    {
        readonly SiteLayout site;
        readonly ReactiveProperty<int> level = new(1);
        readonly ReactiveProperty<int> xp = new(0);
        readonly Subject<int> leveledUp = new();

        readonly Func<int> dayOf; // 지표 `level_up`의 day (R2-5: 옛 PartService.Instance)
        readonly APC.Rules.IMetrics metrics; // R5-2: 옛 정적 Server.Metrics

        readonly int maxLevel; // 0 = 장 수 (R14: 옛 FullMap.Instance 분기 → 만들 때 받음)

        public LevelProgress(SiteLayout site, APC.Rules.IMetrics metrics = null, Func<int> dayOf = null, int maxLevel = 0)
        {
            this.maxLevel = maxLevel;
            this.site = site ? site : throw new ArgumentNullException(nameof(site));
            this.metrics = metrics;
            this.dayOf = dayOf;
        }

        public ReadOnlyReactiveProperty<int> Level => level;

        /// <summary>처음부터 번 돈 (₩).</summary>
        public ReadOnlyReactiveProperty<int> Xp => xp;

        /// <summary>새 레벨 값을 보낸다. 여러 레벨을 한 번에 올리면 레벨마다 한 번씩 보낸다.</summary>
        public Observable<int> LeveledUp => leveledUp;

        /// <summary>최대 레벨 = 마지막 장. 전체 맵은 땅 단계(3)와 따로 — 시작부터 최대라 색 · 강화가 모두 열린다 (FullMapStart).</summary>
        public int MaxLevel => maxLevel > 0 ? maxLevel : Math.Max(1, site.Stages.Count);
        public bool IsMax => level.Value >= MaxLevel;

        /// <summary>그 레벨(장)이 되는 누적 번 돈 조건.</summary>
        int EarnedFor(int lv) => Rules.LevelTable.EarnedFor(site.Stages, s => s.earnedRequired, lv);

        /// <summary>지금 레벨이 시작된 누적 조건.</summary>
        public int LevelStartXp => EarnedFor(level.Value);

        /// <summary>처음부터 번 돈 (HUD `누적 / 다음 레벨 조건`).</summary>
        public int TotalXp => xp.Value;

        /// <summary>다음 레벨 저금통이 켜지는 누적 조건 (최대 레벨이면 지금 누적).</summary>
        public int NextLevelXp => IsMax ? TotalXp : EarnedFor(level.Value + 1);
        public int XpToNext => NextLevelXp - LevelStartXp;

        public void AddXp(int amount)
        {
            if (amount > 0) xp.Value += amount;
        }

        /// <summary>장이 넓어졌다: 그 레벨까지 올린다 (낮거나 같으면 무시 — 세이브 불러오기 때 이벤트 안 보냄).</summary>
        public void ReachLevel(int to)
        {
            for (var l = level.Value + 1; l <= Math.Min(to, MaxLevel); l++)
            {
                level.Value = l;
                leveledUp.OnNext(l);
                metrics?.Log(APC.Rules.MetricEvents.LevelUp, ("level", l), ("day", dayOf != null ? dayOf() : 0));
            }
        }

        /// <summary>세이브 불러오기 (M31-9): 레벨 · 누적 번 돈을 바로 넣는다. 레벨업 이벤트(배너)는 보내지 않는다.</summary>
        public void Restore(int savedLevel, int savedXp)
        {
            xp.Value = Math.Max(0, savedXp);
            level.Value = Math.Clamp(savedLevel, 1, MaxLevel);
        }

        /// <summary>디버그용: 다음 장 조건만큼 벌고 넓힌다 (부지가 없으면 레벨만).</summary>
        public void LevelUpNow(Site.SiteExpansion expansion)
        {
            if (IsMax) return;
            AddXp(NextLevelXp - TotalXp);
            if (expansion != null) expansion.Expand();
            else ReachLevel(level.Value + 1);
        }

        public void Dispose()
        {
            level.Dispose();
            xp.Dispose();
            leveledUp.Dispose();
        }
    }
}
