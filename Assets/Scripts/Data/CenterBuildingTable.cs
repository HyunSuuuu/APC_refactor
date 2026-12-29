using System.Collections.Generic;
using MyCSVSystem;
using UnityEngine;

namespace APC.Data
{
    /// <summary>건물 갈래 (GDD v0.5 4.3 · 4.5). 갈래마다 놓을 수 있는 자리가 다르다.</summary>
    public enum CenterBuildingKind
    {
        Main, // 주요 건물 — 땅 어디나
        Sub,  // 하위 건물 · 선반 — 주요 건물(parent)의 본체 · 범위 안
        Gate, // 게이트 — 바깥 벽
        Rail, // 기찻길과 그 위에 놓는 것
    }

    /// <summary>
    /// 새 물류센터 건물 표 (N0-4, GDD v0.5 4.3 · 4.7 · 9.2 · 10.3): 본체 · 범위 · 자리 수 · 하위 관계 · 열리는 레벨 · 값.
    /// 값은 `Assets/Data/Tables/CenterBuilding.csv`에서 고친다 — 옛 Game의 `Balance/Price.csv`와 따로다. id = `ObjectCatalog` id.
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Center Building Table", fileName = "CenterBuildingTable")]
    public sealed class CenterBuildingTable : CsvTableAsset<CenterBuildingRow>
    {
        protected override string KeyOf(CenterBuildingRow row) => row.id;

        protected override void Validate(IReadOnlyList<CenterBuildingRow> rows, CsvImportContext context)
        {
            var kinds = new Dictionary<string, CenterBuildingKind>();
            foreach (var row in rows)
                if (string.IsNullOrEmpty(row.id) || !kinds.TryAdd(row.id, row.kind)) context.Error($"CenterBuilding: id '{row.id}'가 비었거나 겹침");
            foreach (var row in rows)
            {
                if (row.width <= 0f || row.depth <= 0f || row.range < 0f || row.seats < 0 || row.price < 0 || row.rate < 1f || row.level < 1 || row.max < 0)
                    context.Error($"CenterBuilding {row.id}: 크기 · 범위 · 자리 · 값 · 비율(1 이상) · 레벨을 확인");
                var needsParent = row.kind is CenterBuildingKind.Sub or CenterBuildingKind.Rail;
                if (needsParent == string.IsNullOrEmpty(row.parent)) context.Error($"CenterBuilding {row.id}: parent는 Sub · Rail에만 적는다");
                else if (needsParent && (!kinds.TryGetValue(row.parent, out var kind) || kind != CenterBuildingKind.Main)) context.Error($"CenterBuilding {row.id}: 주요 건물이 아닌 parent '{row.parent}'");
            }
        }
    }
}
