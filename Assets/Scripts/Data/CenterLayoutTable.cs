using System.Collections.Generic;
using MyCSVSystem;
using UnityEngine;

namespace APC.Data
{
    /// <summary>
    /// 가득 찬 센터(10 × 10) 배치표 (N1-7, 2026-12-28 사용자가 확인한 예상 배치도): 건물 · 하위 건물 · 선반 · 게이트의 가운데 자리와 기찻길 모서리.
    /// 자리는 땅 좌표(왼쪽 위 = (0, 0), m, y는 아래로) — 월드로는 `CenterMap.ToWorld`. 값은 `Assets/Data/Tables/CenterLayout.csv`에서 고치고,
    /// 겹침 · 범위 · 막힌 자리는 EditMode 테스트 `CenterLayoutTests`가 본다.
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Center Layout Table", fileName = "CenterLayoutTable")]
    public sealed class CenterLayoutTable : CsvTableAsset<CenterLayoutRow>
    {
        /// <summary>기찻길 모서리 줄의 item. 줄 차례대로 잇고 끝과 처음을 잇는다.</summary>
        public const string Rail = "Rail";

        protected override string OrderColumn => "no";

        protected override void Validate(IReadOnlyList<CenterLayoutRow> rows, CsvImportContext context)
        {
            foreach (var row in rows)
                if (string.IsNullOrEmpty(row.item) || row.yaw is not (0 or 90 or 180 or 270)) context.Error($"CenterLayout '{row.item}' ({row.x}, {row.y}): item이 비었거나 회전이 90° 단위가 아님");
        }
    }
}
