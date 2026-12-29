using System.Collections.Generic;
using APC.Core;
using APC.Data;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 새 물류센터의 주요 · 하위 건물 규칙 (N1-3, GDD 4.3 · 4.4): 하위 건물은 제 주요 건물의 본체(모델이 선 자리 제외) · 범위 안에만 서고, 주요 건물을 따라다닌다.
    /// 값은 `CenterBuilding.csv`. 놓기 판정은 `ObjectRules`(배치 화면), 여기는 관계와 사각형만.
    /// </summary>
    public sealed class CenterRules
    {
        readonly GameDatabase database;
        readonly Registry<PlacedObject> placed;

        public CenterRules(GameDatabase database, Registry<PlacedObject> placed)
        {
            this.database = database;
            this.placed = placed;
        }

        CenterBuildingRow? Row(string id) => id != null && database.Center.Buildings.TryGet(id, out var row) ? row : (CenterBuildingRow?)null;

        public bool IsMain(string id) => Row(id) is { kind: CenterBuildingKind.Main };
        public bool IsSub(string id) => Row(id) is { kind: CenterBuildingKind.Sub };
        public bool IsSubOf(string id, string main) => Row(id) is { kind: CenterBuildingKind.Sub } row && row.parent == main;

        /// <summary>하위 건물이 딸린 주요 건물 이름.</summary>
        public string ParentName(string id) => Row(Row(id)?.parent)?.name;

        /// <summary>옮길 수 있나 — 센터 확장 건물은 늘 땅 한가운데.</summary>
        public static bool Movable(string id) => id != CenterMap.Castle;

        /// <summary>모델이 선 자리 = 프리팹의 막는 상자. 나머지 본체 바닥은 걸어 다니고 하위 건물을 놓는다.</summary>
        public Rect Solid(string id, Vector3 at, float yaw) => Solid(database.Objects.Get(id).prefab, at, yaw);

        public static Rect Solid(GameObject prefab, Vector3 at, float yaw)
        {
            foreach (var box in prefab.GetComponentsInChildren<BoxCollider>(true))
            {
                if (box.isTrigger) continue;
                var center = at + Quaternion.Euler(0f, yaw, 0f) * (box.transform.position + box.center);
                return Around(center, box.size.x, box.size.z, yaw);
            }
            return new Rect(at.x, at.z, 0f, 0f);
        }

        /// <summary>주요 건물의 본체 + 범위.</summary>
        public Rect Zone(PlacedObject main)
        {
            var row = Row(main.Id).Value;
            return Around(main.transform.position, row.width + row.range * 2f, row.depth + row.range * 2f, main.transform.eulerAngles.y);
        }

        static Rect Around(Vector3 center, float width, float depth, float yaw)
        {
            if ((Mathf.RoundToInt(yaw / 90f) & 1) == 1) (width, depth) = (depth, width);
            return new Rect(center.x - width * 0.5f, center.z - depth * 0.5f, width, depth);
        }

        /// <summary>그 하위 건물이 딸릴 수 있는 놓인 주요 건물들.</summary>
        public IEnumerable<PlacedObject> Parents(string id)
        {
            var parent = Row(id) is { kind: CenterBuildingKind.Sub } row ? row.parent : null;
            if (parent == null) yield break;
            foreach (var main in placed) if (main.Id == parent && main.gameObject.activeInHierarchy) yield return main;
        }

        /// <summary>body 자리의 하위 건물이 딸린 주요 건물 = 범위 안에 드는 것 중 가장 가까운 것. 없으면 null.</summary>
        public PlacedObject ParentOf(string id, Rect body, PlacedObject except = null)
        {
            PlacedObject best = null;
            var nearest = float.MaxValue;
            foreach (var main in Parents(id))
            {
                if (main == except || !CenterMove.Holds(Zone(main), body)) continue;
                var at = main.transform.position;
                var distance = (new Vector2(at.x, at.z) - body.center).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                best = main;
            }
            return best;
        }

        public Rect BodyOf(PlacedObject obj)
        {
            var body = database.Objects.Get(obj.Id).body;
            return Around(obj.transform.position, body.x, body.y, obj.transform.eulerAngles.y);
        }

        /// <summary>주요 건물을 따라다니는 하위 건물들.</summary>
        public List<PlacedObject> Family(PlacedObject main)
        {
            var list = new List<PlacedObject>();
            if (!IsMain(main.Id)) return list;
            foreach (var sub in placed)
                if (sub.gameObject.activeInHierarchy && IsSubOf(sub.Id, main.Id) && ParentOf(sub.Id, BodyOf(sub)) == main) list.Add(sub);
            return list;
        }

        // ── 땅이 넓어질 때 (N1-2) ─────────────────────────────

        /// <summary>놓인 것(또는 프리팹) 하나를 옮기기 셈의 물건으로. 하위 관계는 <see cref="Link"/>.</summary>
        public CenterMove.Item Describe(string id, Transform root, Vector3 at, float yaw)
        {
            var definition = database.Objects.Get(id);
            var row = Row(id);
            var main = row is { kind: CenterBuildingKind.Main };
            var zones = new List<Rect>();
            PlacedObject.ZoneRects(root, Vector3.zero, yaw, zones);
            var body = Around(Vector3.zero, definition.body.x, definition.body.y, yaw);
            return new CenterMove.Item
            {
                Id = id, At = at, To = at, Body = body, Zones = zones.ToArray(),
                Solid = main ? Solid(definition.prefab, Vector3.zero, yaw) : body,
                Range = main ? Around(Vector3.zero, row.Value.width + row.Value.range * 2f, row.Value.depth + row.Value.range * 2f, yaw) : default,
            };
        }

        /// <summary>하위 건물마다 제 주요 건물 = 범위 안에 드는 것 중 가장 가까운 것.</summary>
        public void Link(IReadOnlyList<CenterMove.Item> items)
        {
            foreach (var item in items) Link(item, items);
        }

        public void Link(CenterMove.Item item, IReadOnlyList<CenterMove.Item> items)
        {
            item.Parent = null;
            if (Row(item.Id) is not { kind: CenterBuildingKind.Sub } row) return;
            var nearest = float.MaxValue;
            foreach (var main in items)
            {
                var distance = (main.At - item.At).sqrMagnitude;
                if (main.Id != row.parent || distance >= nearest || !CenterMove.Holds(CenterMove.Move(main.Range, main.At), CenterMove.Move(item.Body, item.At))) continue;
                nearest = distance;
                item.Parent = main;
            }
        }

        /// <summary>main이 없어지면 딸릴 주요 건물이 없는 하위 건물이 있나 (있으면 빼기 · 판매를 막는다).</summary>
        public bool IsNeeded(PlacedObject main)
        {
            foreach (var sub in Family(main)) if (ParentOf(sub.Id, BodyOf(sub), main) == null) return true;
            return false;
        }
    }
}
