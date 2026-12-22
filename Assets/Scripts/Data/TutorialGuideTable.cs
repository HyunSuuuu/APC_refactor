using System.Collections.Generic;
using MyCSVSystem;
using UnityEngine;

namespace APC.Data
{
    /// <summary>
    /// 열림 안내 목록 (R7-3, `Assets/Data/Tables/TutorialGuide.csv`). 한 줄 = 안내 하나(저장 키 · 단계 묶음 · 지역 · 열림 조건 AND · 가짐 조건 OR), 파일 순서 = 같이 열릴 때 순서.
    /// 조건은 `종류:인자` — 종류는 `TutorialCondition`, 뜻은 `TutorialGuide.Unlock.cs`.
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Tutorial Guide Table", fileName = "TutorialGuideTable")]
    public sealed class TutorialGuideTable : CsvTableAsset<TutorialGuideRow>
    {
        protected override string KeyOf(TutorialGuideRow row) => row.key;

        protected override void Validate(IReadOnlyList<TutorialGuideRow> rows, CsvImportContext context)
        {
            var keys = new HashSet<string>();
            foreach (var row in rows)
            {
                if (string.IsNullOrEmpty(row.key) || !keys.Add(row.key)) context.Error($"TutorialGuide: key '{row.key}'가 비었거나 겹침");
                if (string.IsNullOrEmpty(row.guide)) context.Error($"TutorialGuide {row.key}: guide가 빔");
                Check(row.key, row.opened, context);
                Check(row.key, row.owned, context);
            }
        }

        static void Check(string key, string[] tokens, CsvImportContext context)
        {
            if (tokens == null) return;
            foreach (var token in tokens)
            {
                if (!TutorialConditions.TryParse(token, out _, out _)) context.Error($"TutorialGuide {key}: 모르는 조건 '{token}'");
            }
        }
    }
}
