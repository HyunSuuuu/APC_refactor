using System.Collections.Generic;
using APC.Data;
using APC.Site;
using UnityEngine;

namespace APC.UI
{
    /// <summary>벽 하나 = 범위 상자 + (모서리 곡선이면) 그 곡선 충돌체. 곡선은 상자 겹침 뒤 충돌체로 다시 본다.</summary>
    readonly struct PlacementWall
    {
        readonly Bounds box;
        readonly Collider curve;
        PlacementWall(Bounds box, Collider curve) { this.box = box; this.curve = curve; }
        public void Deconstruct(out Bounds box, out Collider curve) { box = this.box; curve = this.curve; }
        public static implicit operator PlacementWall((Bounds box, Collider curve) t) => new(t.box, t.curve);
    }

    /// <summary>
    /// 지금 서 있는 벽(부지 바깥 벽 · 열린 모듈의 사무실 방 벽)과 오브젝트 모델의 겹침 (R6-3, 옛 ObjectPlacer.Walls 판정 부분).
    /// 놓기 판정(M43-1)과 벽 밀어내기(`ObjectWallPusher`)가 같은 기준을 쓴다.
    /// </summary>
    sealed class ObjectWallGeometry
    {
        const float WallOverlapEpsilon = 0.06f; // 방 벽 안쪽 면이 격자선에서 0.05m 파고듦 — 벽 안 가장자리 칸을 꽉 채운 모델도 놓이게 (2026-12-13 사용자, 옛 0.02)

        readonly SiteWalls siteWalls;
        readonly SiteGrid siteGrid;
        readonly Areas areas;
        // 오브젝트 종류별 모델 범위 (루트 기준, 납작한 표시 뺌) — 배치 판정은 아직 없는 오브젝트도 봐야 해서 프리팹 메시로 잰다 (M43-1)
        readonly Dictionary<ObjectDefinition, Bounds> localVisuals = new();
        readonly List<PlacementWall> frameWalls = new();
        int frameWallsAt = -1;
        static readonly Collider[] curveHits = new Collider[16];

        public ObjectWallGeometry(SiteWalls siteWalls, SiteGrid siteGrid, Areas areas)
        {
            this.siteWalls = siteWalls;
            this.siteGrid = siteGrid;
            this.areas = areas;
        }

        /// <summary>definition 모델을 center · yaw에 놓으면 켜진 벽과 겹치나 (TryFindOverlap과 같은 기준). 벽 목록은 프레임마다 한 번 모음.</summary>
        public bool OverlapsWall(ObjectDefinition definition, Vector3 center, float yaw, out Bounds wall)
        {
            wall = default;
            if (definition == null || definition.prefab == null) return false;
            if (!localVisuals.TryGetValue(definition, out var local)) localVisuals[definition] = local = LocalVisual(definition.prefab.transform);
            if (local.size == Vector3.zero) return false;
            if (frameWallsAt != Time.frameCount)
            {
                frameWallsAt = Time.frameCount;
                frameWalls.Clear();
                frameWalls.AddRange(WallBounds());
            }
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var world = new Bounds(center + turn * local.center, Vector3.zero);
            for (var i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? local.min.x : local.max.x, (i & 2) == 0 ? local.min.y : local.max.y, (i & 4) == 0 ? local.min.z : local.max.z);
                world.Encapsulate(center + turn * corner);
            }
            return TryFindOverlap(world, frameWalls, out wall);
        }

        Bounds LocalVisual(Transform root)
        {
            var has = false;
            var result = default(Bounds);
            var toRoot = root.worldToLocalMatrix;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !filter.TryGetComponent<Renderer>(out var renderer) || !renderer.enabled || IsLabel(renderer)) continue;
                var m = toRoot * filter.transform.localToWorldMatrix;
                var b = filter.sharedMesh.bounds;
                var box = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
                for (var i = 0; i < 8; i++)
                    box.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                if (box.size.y < 0.05f) continue; // 바닥에 붙은 납작한 표시 (TryVisualBounds와 같음)
                if (!has) { result = box; has = true; }
                else result.Encapsulate(box);
            }
            return result;
        }

        /// <summary>글자(TMP) · 그림(SpriteRenderer) 표시 — 모델이 아니다. 쓰레기통 머리 위 글자(3.2m)가 방 모서리 벽에 닿아 쓰레기통이 밀리던 것 (2026-12-11).</summary>
        static bool IsLabel(Renderer r) => r is SpriteRenderer || r.TryGetComponent<TMPro.TMP_Text>(out _);

        /// <summary>모델(렌더러) 범위. 바닥에 붙은 납작한 표시(작업 자리 등) · 글자 · 그림은 뺀다.</summary>
        public bool TryVisualBounds(PlacedObject placed, out Bounds bounds)
        {
            bounds = default;
            var has = false;
            foreach (var r in placed.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.bounds.size.y < 0.05f || IsLabel(r)) continue;
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return has;
        }

        public bool TryFindOverlap(Bounds visual, List<PlacementWall> walls, out Bounds hit)
        {
            var best = 0f;
            hit = default;
            var synced = false;
            foreach (var (wall, curve) in walls)
            {
                var x = Mathf.Min(visual.max.x, wall.max.x) - Mathf.Max(visual.min.x, wall.min.x);
                var z = Mathf.Min(visual.max.z, wall.max.z) - Mathf.Max(visual.min.z, wall.min.z);
                if (x <= WallOverlapEpsilon || z <= WallOverlapEpsilon) continue;
                var area = x * z;
                if (area <= best) continue;
                if (curve != null)
                {
                    // 곡선 모서리: 상자(1.6m 정사각)는 안쪽 구석까지 덮어 빡빡하다 → 곡선 충돌체에 실제로 닿을 때만 (2026-12-08 사용자)
                    if (!synced) { Physics.SyncTransforms(); synced = true; } // 배치 화면은 시간이 멈춰 물리 위치가 늦다
                    if (!TouchesCurve(visual, curve)) continue;
                }
                best = area;
                hit = wall;
            }
            return best > 0f;
        }

        static bool TouchesCurve(Bounds visual, Collider curve)
        {
            var half = visual.extents - new Vector3(WallOverlapEpsilon, 0f, WallOverlapEpsilon);
            var count = Physics.OverlapBoxNonAlloc(visual.center, half, curveHits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (curveHits[i] == curve) return true;
            return false;
        }

        /// <summary>지금 서 있는 벽: 부지 바깥 벽(SiteWalls.Root) + 열린 모듈의 사무실 방 벽(`Walls`, 켜진 것만).</summary>
        public List<PlacementWall> WallBounds()
        {
            var result = new List<PlacementWall>();
            if (siteWalls != null) foreach (var b in siteWalls.PieceBounds) result.Add((b, null)); // 조각은 합쳐져 없을 수 있어 세울 때 잰 상자로 (D1)
            if (siteGrid == null) return result;
            foreach (var area in areas.Open)
            {
                var room = area.Root.Find("Walls");
                if (room != null) AddWalls(room, result);
            }
            return result;
        }

        static void AddWalls(Transform root, List<PlacementWall> result)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is not MeshRenderer) continue; // 방 이름표(글자) 등은 뺌
                var b = r.bounds;
                if (b.size.y < 0.5f) continue; // 바닥 표시
                // 모서리 곡선 조각 OfficeWall_corner_XY ↔ 막기 CornerCollider_corner_XY (OfficeWalls 메뉴 이름 규칙)
                var at = r.name.IndexOf("corner_", System.StringComparison.Ordinal);
                var curve = at >= 0 ? root.Find("CornerCollider_" + r.name.Substring(at))?.GetComponent<Collider>() : null;
                if (curve != null && (!curve.enabled || !curve.gameObject.activeInHierarchy)) curve = null; // 꺼진 막기면 상자로
                result.Add((b, curve));
            }
        }
    }
}
