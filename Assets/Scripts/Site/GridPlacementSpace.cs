using System.Collections.Generic;
using APC.Core;
using APC.Data;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 지금의 바닥 차지 (R4-3): 열린 바닥 = SiteGrid 모듈 칸, 몸체 = ObjectDefinition.body(m) 사각형.
    /// 몸체는 목록을 그때그때 훑는다 (놓기 화면에서만 묻는다).
    /// </summary>
    public sealed class GridPlacementSpace : IPlacementSpace
    {
        readonly SiteGrid grid;
        readonly GameDatabase database;
        readonly Registry<PlacedObject> placed;

        public GridPlacementSpace(SiteGrid grid, GameDatabase database, Registry<PlacedObject> placed)
        {
            this.grid = grid;
            this.database = database;
            this.placed = placed;
        }

        public bool IsOpen(Vector3 point) => grid != null && grid.IsCellOpen(grid.WorldToCell(point));

        public bool IsWalkable(Vector3 point) => grid == null || grid.IsWalkable(point); // 부지 없는 씬(TycoonTest 등) = 막지 않음

        /// <summary>
        /// 몸체 = 원점 가운데 body(m) 사각형 (M32-3). 배치 겹침 · 경계 판정은 몸체만 본다 —
        /// 작업 자리(상호작용 존)는 몸체에 안 들어가고, 존끼리는 겹쳐도 되지만 다른 몸체가 존을 덮으면 안 된다.
        /// </summary>
        public Rect Body(ObjectDefinition definition, Vector3 center, float yaw)
        {
            var hx = (definition != null ? definition.body.x : ObjectDefinition.Cell) * 0.5f;
            var hz = (definition != null ? definition.body.y : ObjectDefinition.Cell) * 0.5f;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var a = center + rotation * new Vector3(-hx, 0f, -hz);
            var b = center + rotation * new Vector3(hx, 0f, hz);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
        }

        public Rect BodyOf(PlacedObject obj) => Body(database.Objects.Get(obj.Id), obj.transform.position, obj.transform.eulerAngles.y);

        public PlacedObject BodyOverlapping(Rect rect, PlacedObject except, float shrink = 0f)
        {
            foreach (var other in placed)
            {
                if (other == except) continue;
                var body = BodyOf(other);
                if (shrink > 0f) body = new Rect(body.x + shrink, body.y + shrink, body.width - shrink * 2f, body.height - shrink * 2f);
                if (rect.Overlaps(body)) return other;
            }
            return null;
        }
    }
}
