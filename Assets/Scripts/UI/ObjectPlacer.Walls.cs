using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Staff;
using DG.Tweening;
using R3;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 벽에 박힌 오브젝트 밀어내기 (2026-12-03 사용자): 오브젝트 모델이 벽(부지 바깥 벽 · 사무실 방 벽)과 겹치면
    /// 벽 안쪽의 가장 바깥 1m 격자로 옮긴다 — 몸체 바깥 끝 = 벽 안쪽 면을 넘는 첫 격자선, 다른 축은 지금 격자 그대로.
    /// 모듈 이동 · 회전 · 해금(세이브 불러오기 끝의 NotifyMoved 포함)과 배치 화면을 나간 뒤, 팝 연출이 끝나면 한 번.
    /// 배치 판정(CanPlaceAt)도 같은 벽 상자로 모델 겹침을 막는다(M43-1). 사무실 방 벽은 변이 바깥을 보는지에 따라 켜지고 꺼져, 구역을 옮기면 겹칠 수 있다 → 여기서 민다.
    /// 밀어도 벽에 남으면(모듈 밖 · 한도) 가까운 놓을 수 있는 칸을 찾는다(M43-2).
    /// </summary>
    public sealed partial class ObjectPlacer
    {
        const int MaxWallPushSteps = 3; // 한 오브젝트를 여러 벽에서 연달아 밀 때 (모서리)
        const float WallOverlapEpsilon = 0.06f; // 방 벽 안쪽 면이 격자선에서 0.05m 파고듦 — 벽 안 가장자리 칸을 꽉 채운 모델도 놓이게 (2026-12-13 사용자, 옛 0.02)

        /// <summary>벽 하나 = 범위 상자 + (모서리 곡선이면) 그 곡선 충돌체. 곡선은 상자 겹침 뒤 충돌체로 다시 본다.</summary>
        readonly struct Wall
        {
            readonly Bounds box;
            readonly Collider curve;
            Wall(Bounds box, Collider curve) { this.box = box; this.curve = curve; }
            public void Deconstruct(out Bounds box, out Collider curve) { box = this.box; curve = this.curve; }
            public static implicit operator Wall((Bounds box, Collider curve) t) => new(t.box, t.curve);
        }

        const int WallEscapeSearch = 6; // 밀어도 벽에 남을 때 놓을 수 있는 칸을 찾는 반경 (m, 배치 칸씩, M43-2 `임시`)

        Tween wallPush;

        void Start()
        {
            var grid = siteGrid;
            if (grid == null) return;
            grid.OnMoved.Subscribe(_ => ScheduleWallPush()).AddTo(this);
            grid.OnUnlocked.Subscribe(_ => ScheduleWallPush()).AddTo(this);
        }

        /// <summary>팝 연출(크기 0 → 1)이 끝난 뒤 한 번 벽 겹침을 본다 — 연출 중엔 렌더러 범위가 작아 판정이 틀린다.</summary>
        void ScheduleWallPush()
        {
            wallPush?.Kill();
            var delay = GameManager.Instance.Database.Logistics.FacilityPopDuration + 0.1f;
            wallPush = DOVirtual.DelayedCall(delay, PushOutOfWalls, true).SetLink(gameObject); // 배치 화면(timeScale 0)에서도
        }

        void PushOutOfWalls()
        {
            wallPush = null;
            if (IsActive) return; // 배치 화면 중엔 손대지 않는다 — 나갈 때(End) 다시 부른다
            var points = new List<Vector3>();
            FollowWalls(points);
            var walls = WallBounds();
            if (walls.Count == 0) return;

            foreach (var placed in new List<PlacedObject>(PlacedObject.All))
            {
                if (placed == null || !placed.gameObject.activeInHierarchy) continue;
                var before = placed.transform.position;
                if (!PushOut(placed, walls)) continue;
                points.Add(before);
                points.Add(placed.transform.position);
                Visuals.PaletteShade.Refresh(placed);
                Debug.Log($"[ObjectPlacer] 벽에 박힌 {placed.Id}를 안쪽으로 옮김: {before} → {placed.transform.position}");
            }
            if (points.Count == 0) return;
            StaffNav.NotifyObstacleChanged(points, 3f);
            foreach (var worker in StaffWorker.All) worker.Replan();
            Reshadow();
        }

        /// <summary>
        /// 벽에 붙는 오브젝트가 벽에서 떨어졌으면(확장으로 오른쪽 벽이 밀림, M53-8 · GDD 7.6) 같은 줄(z)로 새 벽에 붙인다.
        /// 거기 놓을 수 없으면 보관함으로 (단계 그대로). 옮긴 자리는 points에 (길찾기 다시).
        /// </summary>
        void FollowWalls(List<Vector3> points)
        {
            var stored = 0;
            foreach (var placed in new List<PlacedObject>(PlacedObject.All))
            {
                if (placed == null || !placed.gameObject.activeInHierarchy) continue;
                var definition = Catalog.Get(placed.Id);
                if (definition == null || definition.mount == WallMount.None) continue;
                var t = placed.transform;
                var yaw = MountYaw(definition);
                if (CanPlaceAt(definition, placed, t.position, yaw, out _)) continue;
                var before = t.position;
                if (SnapToWall(definition, before, out var onWall) && CanPlaceAt(definition, placed, onWall, yaw, out _))
                {
                    onWall.y = before.y;
                    t.SetPositionAndRotation(onWall, Quaternion.Euler(0f, yaw, 0f));
                    var module = ModuleAt(onWall);
                    if (module != null) t.SetParent(ContentOf(module), true);
                    Debug.Log($"[ObjectPlacer] 벽을 따라 {placed.Id} 옮김: {before} → {onWall}");
                }
                else
                {
                    GameManager.Instance.Objects?.Add(placed.Id, placed.Stage);
                    placed.gameObject.SetActive(false); // Destroy는 프레임 끝 — 바로 목록에서 빠지게
                    Destroy(placed.gameObject);
                    stored++;
                    Debug.Log($"[ObjectPlacer] 벽을 따라 옮길 자리가 없어 {placed.Id}를 보관함으로: {before}");
                }
                points.Add(before);
                points.Add(t.position);
                WallDoor.MarkDirty();
            }
            if (stored > 0) ToastQueue.Show(ToastKind.Info, $"벽을 따라 옮길 자리가 없어 {stored}개를 보관함에 넣었어요"); // 배치 화면 밖이라 HUD 토스트
            if (points.Count == 0) return;
            StaffNav.NotifyObstacleChanged(points, 3f);
            foreach (var worker in StaffWorker.All) worker.Replan();
            Reshadow();
        }

        /// <summary>벽과 겹치면 안쪽 격자로 옮긴다. 옮겼으면 true. 모듈 밖으로 나가게 되면 그 자리에서 멈춘다.</summary>
        bool PushOut(PlacedObject placed, List<Wall> walls)
        {
            var definition = Catalog.Get(placed.Id);
            var module = placed.GetComponentInParent<SiteModule>();
            if (definition == null || module == null || definition.mount != WallMount.None) return false; // 벽에 붙는 것은 벽 문이 벽을 비움 (M53-7)
            var moduleRect = ModuleRect(module);
            var moved = false;
            for (var step = 0; step < MaxWallPushSteps; step++)
            {
                if (!TryVisualBounds(placed, out var visual) || !TryFindOverlap(visual, walls, out var wall)) break;

                // 벽 두께 쪽 축으로 모듈 가운데를 향해 민다 (기둥처럼 정사각형이면 모듈 가운데와 더 먼 축)
                var center = module.transform.position;
                var alongX = Mathf.Abs(wall.size.x - wall.size.z) > 0.01f
                    ? wall.size.x < wall.size.z
                    : Mathf.Abs(center.x - wall.center.x) >= Mathf.Abs(center.z - wall.center.z);
                var direction = alongX ? Mathf.Sign(center.x - wall.center.x) : Mathf.Sign(center.z - wall.center.z);
                // 모델이 벽 안쪽 면을 넘는 데 필요한 거리
                var needed = alongX
                    ? (direction > 0f ? wall.max.x - visual.min.x : visual.max.x - wall.min.x)
                    : (direction > 0f ? wall.max.z - visual.min.z : visual.max.z - wall.min.z);

                var position = placed.transform.position;
                var yaw = placed.transform.eulerAngles.y;
                var body = Body(definition, position, yaw);
                var size = RotatedSize(definition, yaw);
                const float s = ObjectDefinition.Cell;
                if (alongX)
                {
                    // 몸체 바깥 끝을 그만큼 옮긴 뒤 다음 격자선으로
                    var edge = direction > 0f ? Mathf.Ceil((body.xMin + needed - 0.001f) / s) * s : Mathf.Floor((body.xMax - needed + 0.001f) / s) * s;
                    position.x = direction > 0f ? edge + body.width * 0.5f : edge - body.width * 0.5f;
                    position.z = Snap(definition, position, size).z;
                }
                else
                {
                    var edge = direction > 0f ? Mathf.Ceil((body.yMin + needed - 0.001f) / s) * s : Mathf.Floor((body.yMax - needed + 0.001f) / s) * s;
                    position.z = direction > 0f ? edge + body.height * 0.5f : edge - body.height * 0.5f;
                    position.x = Snap(definition, position, size).x;
                }

                var next = Body(definition, position, yaw);
                if (next.xMin < moduleRect.xMin - 0.01f || next.xMax > moduleRect.xMax + 0.01f || next.yMin < moduleRect.yMin - 0.01f || next.yMax > moduleRect.yMax + 0.01f) break;
                if ((position - placed.transform.position).sqrMagnitude < 0.0001f) break;
                placed.transform.position = position;
                moved = true;
            }
            // 밀어도 벽에 묻혀 있으면 (모듈 밖으로 나가야 하거나 한도) 가까운 칸부터 놓을 수 있는 자리를 찾는다 (M43-2)
            if (TryVisualBounds(placed, out var still) && TryFindOverlap(still, walls, out _))
            {
                var yawNow = placed.transform.eulerAngles.y;
                var origin = Snap(definition, placed.transform.position, RotatedSize(definition, yawNow));
                origin.y = placed.transform.position.y;
                for (var r = 1; r <= Rings(WallEscapeSearch); r++)
                {
                    var best = float.MaxValue;
                    var spot = origin;
                    for (var dx = -r; dx <= r; dx++)
                    for (var dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r || dx * dx + dz * dz >= best) continue;
                        var p = origin + new Vector3(dx, 0f, dz) * Step(definition);
                        if (!CanPlaceAt(definition, placed, p, yawNow, out _)) continue;
                        best = dx * dx + dz * dz;
                        spot = p;
                    }
                    if (best == float.MaxValue) continue;
                    placed.transform.position = spot;
                    return true;
                }
                Debug.LogWarning($"[ObjectPlacer] {placed.Id}가 벽에 묻혔는데 {WallEscapeSearch}m 안에 놓을 자리가 없어요: {placed.transform.position}");
            }
            return moved;
        }

        // 오브젝트 종류별 모델 범위 (루트 기준, 납작한 표시 뺌) — 배치 판정은 아직 없는 오브젝트도 봐야 해서 프리팹 메시로 잰다 (M43-1)
        static readonly Dictionary<ObjectDefinition, Bounds> localVisuals = new();
        static readonly List<Wall> frameWalls = new();
        static int frameWallsAt = -1;

        /// <summary>definition 모델을 center · yaw에 놓으면 켜진 벽과 겹치나 (TryFindOverlap과 같은 기준). 벽 목록은 프레임마다 한 번 모음.</summary>
        bool OverlapsWall(ObjectDefinition definition, Vector3 center, float yaw, out Bounds wall)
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
        bool IsLabel(Renderer r) => r is SpriteRenderer || r.TryGetComponent<TMPro.TMP_Text>(out _);

        /// <summary>모델(렌더러) 범위. 바닥에 붙은 납작한 표시(작업 자리 등) · 글자 · 그림은 뺀다.</summary>
        bool TryVisualBounds(PlacedObject placed, out Bounds bounds)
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

        bool TryFindOverlap(Bounds visual, List<Wall> walls, out Bounds hit)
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

        static readonly Collider[] curveHits = new Collider[16];

        bool TouchesCurve(Bounds visual, Collider curve)
        {
            var half = visual.extents - new Vector3(WallOverlapEpsilon, 0f, WallOverlapEpsilon);
            var count = Physics.OverlapBoxNonAlloc(visual.center, half, curveHits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (curveHits[i] == curve) return true;
            return false;
        }

        /// <summary>지금 서 있는 벽: 부지 바깥 벽(SiteWalls.Root) + 열린 모듈의 사무실 방 벽(`Walls`, 켜진 것만).</summary>
        List<Wall> WallBounds()
        {
            var result = new List<Wall>();
            var siteWalls = FindFirstObjectByType<SiteWalls>();
            if (siteWalls != null) foreach (var b in siteWalls.PieceBounds) result.Add((b, null)); // 조각은 합쳐져 없을 수 있어 세울 때 잰 상자로 (D1)
            var grid = siteGrid;
            if (grid == null) return result;
            foreach (var entry in grid.Entries)
            {
                if (entry.instance == null || !entry.instance.gameObject.activeInHierarchy) continue;
                var room = entry.instance.transform.Find("Walls");
                if (room != null) AddWalls(room, result);
            }
            return result;
        }

        void AddWalls(Transform root, List<Wall> result)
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
