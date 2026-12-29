using System.Collections.Generic;
using MyCSVSystem;
using UnityEngine;

namespace APC.Data
{
    /// <summary>센터 레벨 표 (N0-4, GDD v0.5 4.1 · 9.1): 땅 크기 · 넓히는 값. 열리는 건물은 `CenterBuildingRow.level`. 값은 `Assets/Data/Tables/CenterLevel.csv`에서 고친다.</summary>
    [CreateAssetMenu(menuName = "APC/Data/Center Level Table", fileName = "CenterLevelTable")]
    public sealed class CenterLevelTable : CsvTableAsset<CenterLevelRow>
    {
        protected override void Validate(IReadOnlyList<CenterLevelRow> rows, CsvImportContext context)
        {
            for (var i = 0; i < rows.Count; i++)
            {
                if (rows[i].level != i + 1) context.Error($"CenterLevel: {i + 1}번째 줄의 레벨이 {rows[i].level}");
                if (rows[i].price < 0 || rows[i].cells <= (i == 0 ? 0 : rows[i - 1].cells)) context.Error($"CenterLevel {rows[i].level}: 땅은 레벨마다 커지고 값은 0 이상");
            }
        }
    }
}
