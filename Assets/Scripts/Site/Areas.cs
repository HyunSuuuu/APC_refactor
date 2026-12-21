using System.Collections.Generic;
using APC.Data;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 공간 찾기 (R4-1, 씬 서비스): 위치로 · id로 · 놓인 것으로. 지금 공간을 만드는 색인은 모듈 칸(SiteGrid) —
    /// 자유 배치가 오면 이 클래스의 색인만 바꾼다. 바깥 코드는 SiteModule · ModuleKind를 모른다.
    /// </summary>
    public sealed class Areas
    {
        readonly SiteGrid grid;
        readonly SiteLayout layout;
        readonly Dictionary<SiteModule, Area> byModule = new();

        public Areas(SiteGrid grid, GameDatabase database)
        {
            this.grid = grid;
            layout = database != null ? database.Site : null;
        }

        internal float CellSize => layout.CellSize;
        internal string IdOf(SiteModule module) => grid != null ? grid.IdOf(module) : null;
        internal ObjectZone ZoneOf(string id) => id != null && layout != null && layout.TryGetPlacement(id, out var p) ? p.zone : ObjectZone.Empty;
        internal bool InsideWallsOf(string id) => id != null && layout != null && layout.TryGetPlacement(id, out var p) && p.insideWalls;

        /// <summary>모듈의 공간 (Site 안 · 모듈 재배치 화면용).</summary>
        public Area Of(SiteModule module)
        {
            if (module == null) return null;
            if (!byModule.TryGetValue(module, out var area)) byModule[module] = area = new Area(this, module);
            return area;
        }

        /// <summary>c가 놓인 공간. 없으면 null.</summary>
        public Area Of(Component c) => c != null ? Of(c.GetComponentInParent<SiteModule>(true)) : null;

        /// <summary>배치 id의 공간 (꺼진 것 포함). 잠겼으면 null.</summary>
        public Area Find(string id)
        {
            if (grid == null || string.IsNullOrEmpty(id)) return null;
            foreach (var entry in grid.Entries)
            {
                if (entry.id == id) return Of(entry.instance);
            }
            return null;
        }

        /// <summary>붙어 있는 공간 전부 (꺼진 빈 바닥 타일 포함, 배치 순서).</summary>
        public IEnumerable<Area> All
        {
            get
            {
                if (grid == null) yield break;
                foreach (var entry in grid.Entries)
                {
                    if (entry.instance != null) yield return Of(entry.instance);
                }
            }
        }

        /// <summary>열린 공간 전부 (배치 순서).</summary>
        public IEnumerable<Area> Open
        {
            get
            {
                if (grid == null) yield break;
                foreach (var entry in grid.Entries)
                {
                    if (entry.instance != null && entry.instance.gameObject.activeInHierarchy) yield return Of(entry.instance);
                }
            }
        }

        /// <summary>그 지점이 든 열린 공간. 없으면 null.</summary>
        public Area At(Vector3 point)
        {
            foreach (var area in Open)
            {
                if (area.Contains(point)) return area;
            }
            return null;
        }
    }
}
