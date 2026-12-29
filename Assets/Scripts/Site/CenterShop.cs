using System.Collections.Generic;
using APC.Core;
using APC.Data;

namespace APC.Site
{
    /// <summary>
    /// 새 물류센터 상점 규칙 (N1-5, GDD 4.6 · 9.2): 어느 탭 · 묶음에 보이나, 왜 잠겼나, 최대 몇 개인가. 값은 `CenterBuilding.csv`.
    /// 표에 없는 것(꾸미기)은 잠기지 않고 카탈로그 값을 쓴다. 다른 씬은 null.
    /// </summary>
    public sealed class CenterShop
    {
        readonly GameDatabase database;
        readonly SiteExpansion expansion;
        readonly Registry<PlacedObject> placed;

        public CenterShop(GameDatabase database, SiteExpansion expansion, Registry<PlacedObject> placed)
        {
            this.database = database;
            this.expansion = expansion;
            this.placed = placed;
        }

        /// <summary>잠긴 구역을 열었나 (`LockedArea`). 열기 전에는 상차 게이트가 1개까지다.</summary>
        public bool AreaOpen { get; set; }

        public static bool IsLoadGate(CenterBuildingRow row) => row.kind == CenterBuildingKind.Gate && row.priceGroup == "Load";

        CenterBuildingTable Table => database.Center.Buildings;

        public bool IsMain(string id) => Table.TryGet(id, out var row) && row.kind == CenterBuildingKind.Main;

        /// <summary>카드 묶음 이름과 차례 = 딸린 주요 건물. 게이트가 맨 앞.</summary>
        public (string title, int order) GroupOf(string id)
        {
            if (!Table.TryGet(id, out var row)) return ("꾸미기", int.MaxValue);
            if (row.kind == CenterBuildingKind.Main) return ("주요 건물", 0);
            if (row.kind == CenterBuildingKind.Gate) return ("게이트", 0);
            for (var i = 0; i < Table.Rows.Count; i++) if (Table.Rows[i].id == row.parent) return (Table.Rows[i].name, i + 1);
            return (row.parent, int.MaxValue); // 표 검사가 막는다
        }

        /// <summary>열리는 센터 레벨 (카드 차례).</summary>
        public int LevelOf(string id) => Table.TryGet(id, out var row) ? row.level : 1;

        /// <summary>잠긴 까닭. 살 수 있으면 null. owned = 가진 개수(보관함 + 놓인 것).</summary>
        public string LockOf(string id, System.Func<string, int> owned)
        {
            if (!Table.TryGet(id, out var row)) return null;
            if (expansion.Stage.CurrentValue < row.level) return $"센터 Lv.{row.level}에 열려요";
            if (!AreaOpen && (row.afterArea || IsLoadGate(row) && LoadGates(owned) > 0)) return "잠긴 구역을 먼저 여세요";
            if (!string.IsNullOrEmpty(row.parent) && placed.CountPlaced(row.parent) == 0 && Table.TryGet(row.parent, out var main))
                return $"{Korean.Object(main.name)} 먼저 놓으세요";
            return null;
        }

        /// <summary>그 색이 열렸나 — 그 색 상차 게이트가 열리는 센터 레벨 · 잠긴 구역 (GDD 6.1).</summary>
        public bool ColorOpen(CompanyDefinition company)
        {
            foreach (var row in Table.Rows)
                if (IsLoadGate(row) && database.Objects.Get(row.id)?.company == company) return expansion.Stage.CurrentValue >= row.level && (AreaOpen || !row.afterArea);
            return false;
        }

        int LoadGates(System.Func<string, int> owned)
        {
            var n = 0;
            foreach (var row in Table.Rows) if (IsLoadGate(row)) n += owned(row.id);
            return n;
        }

        /// <summary>최대 개수. 제한 없으면 int.MaxValue, 표에 없으면 null.</summary>
        public int? MaxOf(string id) => !Table.TryGet(id, out var row) ? null : row.max > 0 ? row.max : int.MaxValue;

        /// <summary>그 센터 레벨에서 상점에 새로 열리는 것 (표 차례 — 주요 건물이 앞).</summary>
        public List<ObjectDefinition> OpenedAt(int level)
        {
            var list = new List<ObjectDefinition>();
            foreach (var row in Table.Rows)
                if (row.level == level && database.Objects.Get(row.id) is { required: false } definition) list.Add(definition);
            return list;
        }
    }
}
