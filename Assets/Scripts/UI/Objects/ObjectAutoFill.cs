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
        readonly ObjectRules rules;
        readonly ObjectRoutes routes;
        readonly Areas areas;
        readonly SiteGrid siteGrid;
        readonly Registry<PlacedObject> placedObjects;
        readonly Registry<InteractionZone> interactionZones;
        readonly ObjectInventory inventory;

        public ObjectAutoFill(ObjectRules rules, ObjectRoutes routes, Areas areas, SiteGrid siteGrid, Registry<PlacedObject> placedObjects,
            Registry<InteractionZone> interactionZones, ObjectInventory inventory)
        {
            this.rules = rules;
            this.routes = routes;
            this.areas = areas;
            this.siteGrid = siteGrid;
            this.placedObjects = placedObjects;
            this.interactionZones = interactionZones;
            this.inventory = inventory;
        }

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
    }
}
