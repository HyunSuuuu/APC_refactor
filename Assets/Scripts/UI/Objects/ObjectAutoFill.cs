using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Site;
using DG.Tweening;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 디버그 [최종 형태]의 오브젝트 자동 놓기 (2026-12-03, R6-3에서 ObjectPlacer.Apply에서 뗌). 판정은 배치 화면과 같은 `ObjectRules`, 동선은 `ObjectRoutes`.
    /// </summary>
    sealed class ObjectAutoFill
    {
        static readonly float[] FillYaws = { 0f, 180f, 90f, 270f };

        readonly ObjectRules rules;
        readonly ObjectRoutes routes;
        readonly Areas areas;
        readonly SiteGrid siteGrid;
        readonly Registry<PlacedObject> placedObjects;
        readonly Registry<InteractionZone> interactionZones;
        readonly ObjectInventory inventory;
        readonly System.Action reshadow;

        public ObjectAutoFill(ObjectRules rules, ObjectRoutes routes, Areas areas, SiteGrid siteGrid, Registry<PlacedObject> placedObjects,
            Registry<InteractionZone> interactionZones, ObjectInventory inventory, System.Action reshadow)
        {
            this.rules = rules;
            this.routes = routes;
            this.areas = areas;
            this.siteGrid = siteGrid;
            this.placedObjects = placedObjects;
            this.interactionZones = interactionZones;
            this.inventory = inventory;
            this.reshadow = reshadow;
        }

        /// <summary>
        /// 열린 칸(빈 바닥 포함, M53-10)마다 1m 칸을 훑으며 ids를 돌아가며 놓는다 (id마다 counts개까지, 돈 없음 · 보관함에 있으면 거기서 꺼냄).
        /// 놓을 때마다 동선 검사 — 닿던 작업 자리나 새 오브젝트의 작업 자리에 못 가게 되면 도로 뺀다. 벽 오브젝트는 그 줄 벽에 붙임. only = 그 구역에만. 놓은 수.
        /// </summary>
        public int Fill(IReadOnlyList<string> ids, IReadOnlyList<int> counts, Area only, bool fromEnd)
        {
            if (siteGrid == null || ids.Count == 0) return 0;
            var definitions = new ObjectDefinition[ids.Count];
            var left = new int[ids.Count];
            for (var i = 0; i < ids.Count; i++)
            {
                definitions[i] = rules.Catalog.Get(ids[i]);
                left[i] = definitions[i] != null && definitions[i].prefab != null ? counts[i] - placedObjects.CountPlaced(ids[i]) : 0;
            }
            // 막 지은 구역은 팝(크기 0부터) 중 — 크기 0 부모 아래로는 놓을 수 없고 작업 자리 사각형도 틀어진다
            foreach (var area in areas.All) area.Root.DOKill(true);
            var reachable = routes.ReachableZones();
            int placed = 0, next = 0;
            var all = new List<Area>(areas.All);
            if (fromEnd) all.Reverse(); // 반대 끝부터 (휴게 오브젝트를 지게차와 떨어뜨림, 2026-12-16)
            foreach (var module in all)
            {
                if (only != null && module != only || !module.IsOpen) continue;
                var zone = module.Zone;
                var rect = module.Bounds;
                for (var zi = 0; zi < (int)rect.height; zi++) // [최종 형태]는 1m 걸음으로 충분 (빠르게)
                {
                    var z = fromEnd ? rect.yMax - 0.5f - zi : rect.yMin + 0.5f + zi;
                    for (var xi = 0; xi < (int)rect.width; xi++)
                    {
                        var x = fromEnd ? rect.xMax - 0.5f - xi : rect.xMin + 0.5f + xi;
                        for (var k = 0; k < ids.Count; k++)
                        {
                            var i = (next + k) % ids.Count;
                            // 구역이 안 맞는 것은 판정 전에 거른다 (CanPlaceAt을 다 돌리면 15초 — 2026-12-03). 빈 바닥은 무엇이든 (M53-3)
                            if (left[i] <= 0 || zone != ObjectZone.Empty && (definitions[i].zones & zone) == 0 || !TryFill(definitions[i], module, new Vector3(x, 0f, z), ref reachable)) continue;
                            inventory?.Take(ids[i]);
                            left[i]--;
                            placed++;
                            next = i + 1; // 색을 고르게 섞는다
                            break;
                        }
                    }
                }
            }
            reshadow();
            return placed;
        }

        /// <summary>정해진 자리에 하나 (M54 분류 작업대): 못 놓으면 null. 동선 검사는 뒤에 오는 Fill이 한다.</summary>
        public GameObject PlaceAt(string id, Vector3 point, float yaw) => PlaceAt(id, point, yaw, out _);

        /// <summary>why = 못 놓은 까닭 (놓으면 null).</summary>
        public GameObject PlaceAt(string id, Vector3 point, float yaw, out string why)
        {
            var definition = rules.Catalog.Get(id);
            if (definition == null || definition.prefab == null)
            {
                why = "목록에 없음";
                return null;
            }
            var center = ObjectRules.Snap(definition, point, ObjectRules.RotatedSize(definition, yaw));
            var module = areas.At(center);
            if (module == null)
            {
                why = "열린 구역 밖";
                return null;
            }
            if (!rules.CanPlaceAt(definition, null, center, yaw, out why)) return null;
            var go = Core.Spawn.Instantiate(definition.prefab, center, Quaternion.Euler(0f, yaw, 0f), module.Content);
            if (ZonesOverlap(go.transform))
            {
                go.SetActive(false); // Destroy는 프레임 끝 — 바로 목록에서 빠지게
                Object.Destroy(go);
                why = "작업 자리가 다른 존과 겹침";
                return null;
            }
            why = null;
            inventory?.Take(id);
            return go;
        }

        /// <summary>added의 작업 존이 다른 존과 겹치나 (몸체 밖으로 나온 존 — 분류 작업대 색 라인 · 작업대 앞). 맞닿는 것은 괜찮음.</summary>
        bool ZonesOverlap(Transform added)
        {
            foreach (var mine in added.GetComponentsInChildren<InteractionZone>())
            {
                var r = mine.WorldRect;
                var inner = Rect.MinMaxRect(r.xMin + 0.01f, r.yMin + 0.01f, r.xMax - 0.01f, r.yMax - 0.01f);
                foreach (var other in interactionZones)
                {
                    if (!other.transform.IsChildOf(added) && other.WorldRect.Overlaps(inner)) return true;
                }
            }
            return false;
        }

        bool TryFill(ObjectDefinition definition, Area module, Vector3 point, ref HashSet<InteractionZone> reachable)
        {
            var mounted = definition.mount != WallMount.None;
            foreach (var yaw in mounted ? new[] { ObjectRules.MountYaw(definition) } : FillYaws)
            {
                Vector3 center;
                if (mounted)
                {
                    if (!rules.FindWallSpot(definition, point, out center)) continue; // 벽 오브젝트 = 그 줄 바깥 벽 (M53-10)
                }
                else
                {
                    center = ObjectRules.Snap(definition, point, ObjectRules.RotatedSize(definition, yaw));
                    if (!rules.CanPlaceAt(definition, null, center, yaw, out _)) continue;
                }
                var go = Core.Spawn.Instantiate(definition.prefab, center, Quaternion.Euler(0f, yaw, 0f), (areas.At(center) ?? module).Content);
                var after = routes.ReachableZones();
                if (!routes.LosesZone(reachable, after, go.transform))
                {
                    reachable = after;
                    return true;
                }
                go.SetActive(false); // Destroy는 프레임 끝 — 바로 목록(Registry<PlacedObject> · Registry<InteractionZone>)에서 빠지게
                Object.Destroy(go);
            }
            return false;
        }
    }
}
