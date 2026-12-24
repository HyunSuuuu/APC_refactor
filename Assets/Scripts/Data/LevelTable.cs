using System;
using System.Collections.Generic;
using UnityEngine;

namespace APC.Data
{
    [Serializable]
    public struct LevelTableRow
    {
        public int level;
        public string unlockNote;
    }

    /// <summary>레벨 테이블 (GDD 9.2). M46-1 (2026-12-11): 레벨 = 장 — 조건 · 비용은 SiteLayout.Stages, 여기엔 레벨업 배너 해금 메모만.
    /// 2026-12-15: 둘 다 `Assets/Data/Balance/Level.csv`와 양쪽으로 맞춘다 (에디터 `BalanceSync`).</summary>
    [CreateAssetMenu(menuName = "APC/Data/Level Table", fileName = "LevelTable")]
    public sealed class LevelTable : ScriptableObject
    {
        [SerializeField] List<LevelTableRow> rows = new();

        public int Count => rows.Count;

        public string GetUnlockNote(int level)
            => level >= 1 && level <= rows.Count ? rows[level - 1].unlockNote : string.Empty;
    }
}
