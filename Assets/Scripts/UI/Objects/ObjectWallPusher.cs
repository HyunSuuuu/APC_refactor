using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Staff;
using DG.Tweening;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 벽에 박힌 오브젝트 밀어내기 (2026-12-03 사용자, R6-3에서 ObjectPlacer.Walls를 클래스로): 오브젝트 모델이 벽(부지 바깥 벽 · 사무실 방 벽)과 겹치면
    /// 벽 안쪽의 가장 바깥 1m 격자로 옮긴다 — 몸체 바깥 끝 = 벽 안쪽 면을 넘는 첫 격자선, 다른 축은 지금 격자 그대로.
    /// 모듈 이동 · 회전 · 해금(세이브 불러오기 끝의 NotifyMoved 포함)과 배치 화면을 나간 뒤, 팝 연출이 끝나면 한 번.
    /// 사무실 방 벽은 변이 바깥을 보는지에 따라 켜지고 꺼져, 구역을 옮기면 겹칠 수 있다 → 여기서 민다.
    /// 밀어도 벽에 남으면(모듈 밖 · 한도) 가까운 놓을 수 있는 칸을 찾는다(M43-2). 벽에 붙는 오브젝트는 벽을 따라간다(M53-8).
    /// </summary>
    sealed class ObjectWallPusher
    {
        const int MaxWallPushSteps = 3; // 한 오브젝트를 여러 벽에서 연달아 밀 때 (모서리)
        const int WallEscapeSearch = 6; // 밀어도 벽에 남을 때 놓을 수 있는 칸을 찾는 반경 (m, 배치 칸씩, M43-2 `임시`)

        readonly ObjectRules rules;
        readonly ObjectWallGeometry walls;
        readonly Areas areas;
        readonly Registry<PlacedObject> placedObjects;
        readonly Registry<StaffWorker> staffWorkers;
        readonly ObjectInventory inventory;
        readonly Toasts toasts;
        readonly GameDatabase database;
        readonly GameObject host;
        readonly System.Func<bool> placing;
        readonly System.Action reshadow;
        Tween wallPush;

        public ObjectWallPusher(ObjectRules rules, ObjectWallGeometry walls, Areas areas, Registry<PlacedObject> placedObjects, Registry<StaffWorker> staffWorkers,
            ObjectInventory inventory, Toasts toasts, GameDatabase database, GameObject host, System.Func<bool> placing, System.Action reshadow)
        {
            this.rules = rules;
            this.walls = walls;
            this.areas = areas;
            this.placedObjects = placedObjects;
            this.staffWorkers = staffWorkers;
            this.inventory = inventory;
            this.toasts = toasts;
            this.database = database;
            this.host = host;
            this.placing = placing;
            this.reshadow = reshadow;
        }

        /// <summary>팝 연출(크기 0 → 1)이 끝난 뒤 한 번 벽 겹침을 본다 — 연출 중엔 렌더러 범위가 작아 판정이 틀린다.</summary>
        public void Schedule()
        {
            wallPush?.Kill();
            var delay = database.Logistics.FacilityPopDuration + 0.1f;
            wallPush = DOVirtual.DelayedCall(delay, PushOutOfWalls, true).SetLink(host); // 배치 화면(timeScale 0)에서도
        }

        void PushOutOfWalls()
        {
            wallPush = null;
            if (placing()) return; // 배치 화면 중엔 손대지 않는다 — 나갈 때(End) 다시 부른다
            var points = new List<Vector3>();
            FollowWalls(points);
            var bounds = walls.WallBounds();
            if (bounds.Count == 0) return;

            foreach (var placed in new List<PlacedObject>(placedObjects))
            {
                if (placed == null || !placed.gameObject.activeInHierarchy) continue;
                var before = placed.transform.position;
                if (!PushOut(placed, bounds)) continue;
                points.Add(before);
                points.Add(placed.transform.position);
                Visuals.PaletteShade.Refresh(placed);
                GameLog.Info($"[ObjectPlacer] 벽에 박힌 {placed.Id}를 안쪽으로 옮김: {before} → {placed.transform.position}");
            }
            if (points.Count == 0) return;
            StaffNav.NotifyObstacleChanged(points, 3f);
            foreach (var worker in staffWorkers) worker.Replan();
            reshadow();
        }

        /// <summary>
        /// 벽에 붙는 오브젝트가 벽에서 떨어졌으면(확장으로 오른쪽 벽이 밀림, M53-8 · GDD 7.6) 같은 줄(z)로 새 벽에 붙인다.
        /// 거기 놓을 수 없으면 보관함으로 (단계 그대로). 옮긴 자리는 points에 (길찾기 다시).
        /// </summary>
        void FollowWalls(List<Vector3> points)
        {
            var stored = 0;
            foreach (var placed in new List<PlacedObject>(placedObjects))
            {
                if (placed == null || !placed.gameObject.activeInHierarchy) continue;
                var definition = rules.Catalog.Get(placed.Id);
                if (definition == null || definition.mount == WallMount.None) continue;
                var t = placed.transform;
                var yaw = ObjectRules.MountYaw(definition);
                if (rules.StillOnWall(definition, t.position, yaw)) continue; // 옛: 놓기 검사 전체 — 자기 벨트가 몸체 밑으로 나가면 '벨트 위'로 걸려 불러올 때 보관함으로 갔다 (2026-12-22)
                var before = t.position;
                if (rules.SnapToWall(definition, before, out var onWall) && rules.CanPlaceAt(definition, placed, onWall, yaw, out _))
                {
                    onWall.y = before.y;
                    var module = areas.At(onWall);
                    if (module != null) module.transform.DOComplete(); // 새 칸이 커지는 중(FacilityPop)에 붙이면 크기 · 자리가 어긋난 채 굳는다 (원본)
                    t.SetPositionAndRotation(onWall, Quaternion.Euler(0f, yaw, 0f));
                    if (module != null) t.SetParent(module.Content, true);
                    GameLog.Info($"[ObjectPlacer] 벽을 따라 {placed.Id} 옮김: {before} → {onWall}");
                }
                else
                {
                    inventory?.Add(placed.Id, placed.Stage);
                    placed.gameObject.SetActive(false); // Destroy는 프레임 끝 — 바로 목록에서 빠지게
                    Object.Destroy(placed.gameObject);
                    stored++;
                    GameLog.Info($"[ObjectPlacer] 벽을 따라 옮길 자리가 없어 {placed.Id}를 보관함으로: {before}");
                }
                points.Add(before);
                points.Add(t.position);
                WallDoor.MarkDirty();
            }
            if (stored > 0) toasts.Show(ToastKind.Info, $"벽을 따라 옮길 자리가 없어 {stored}개를 보관함에 넣었어요"); // 배치 화면 밖이라 HUD 토스트
            if (points.Count == 0) return;
            StaffNav.NotifyObstacleChanged(points, 3f);
            foreach (var worker in staffWorkers) worker.Replan();
            reshadow();
        }

        /// <summary>벽과 겹치면 안쪽 격자로 옮긴다. 옮겼으면 true. 모듈 밖으로 나가게 되면 그 자리에서 멈춘다.</summary>
        bool PushOut(PlacedObject placed, List<PlacementWall> bounds)
        {
            var definition = rules.Catalog.Get(placed.Id);
            var module = areas.Of(placed);
            if (definition == null || module == null || definition.mount != WallMount.None) return false; // 벽에 붙는 것은 벽 문이 벽을 비움 (M53-7)
            var moduleRect = module.Bounds;
            var moved = false;
            for (var step = 0; step < MaxWallPushSteps; step++)
            {
                if (!walls.TryVisualBounds(placed, out var visual) || !walls.TryFindOverlap(visual, bounds, out var wall)) break;

                // 벽 두께 쪽 축으로 모듈 가운데를 향해 민다 (기둥처럼 정사각형이면 모듈 가운데와 더 먼 축)
                var center = module.Root.position;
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
                var body = rules.Body(definition, position, yaw);
                var size = ObjectRules.RotatedSize(definition, yaw);
                const float s = ObjectDefinition.Cell;
                if (alongX)
                {
                    // 몸체 바깥 끝을 그만큼 옮긴 뒤 다음 격자선으로
                    var edge = direction > 0f ? Mathf.Ceil((body.xMin + needed - 0.001f) / s) * s : Mathf.Floor((body.xMax - needed + 0.001f) / s) * s;
                    position.x = direction > 0f ? edge + body.width * 0.5f : edge - body.width * 0.5f;
                    position.z = ObjectRules.Snap(definition, position, size).z;
                }
                else
                {
                    var edge = direction > 0f ? Mathf.Ceil((body.yMin + needed - 0.001f) / s) * s : Mathf.Floor((body.yMax - needed + 0.001f) / s) * s;
                    position.z = direction > 0f ? edge + body.height * 0.5f : edge - body.height * 0.5f;
                    position.x = ObjectRules.Snap(definition, position, size).x;
                }

                var next = rules.Body(definition, position, yaw);
                if (next.xMin < moduleRect.xMin - 0.01f || next.xMax > moduleRect.xMax + 0.01f || next.yMin < moduleRect.yMin - 0.01f || next.yMax > moduleRect.yMax + 0.01f) break;
                if ((position - placed.transform.position).sqrMagnitude < 0.0001f) break;
                placed.transform.position = position;
                moved = true;
            }
            // 밀어도 벽에 묻혀 있으면 (모듈 밖으로 나가야 하거나 한도) 가까운 칸부터 놓을 수 있는 자리를 찾는다 (M43-2)
            if (walls.TryVisualBounds(placed, out var still) && walls.TryFindOverlap(still, bounds, out _))
            {
                var yawNow = placed.transform.eulerAngles.y;
                var origin = ObjectRules.Snap(definition, placed.transform.position, ObjectRules.RotatedSize(definition, yawNow));
                origin.y = placed.transform.position.y;
                for (var r = 1; r <= ObjectRules.Rings(WallEscapeSearch); r++)
                {
                    var best = float.MaxValue;
                    var spot = origin;
                    for (var dx = -r; dx <= r; dx++)
                    for (var dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r || dx * dx + dz * dz >= best) continue;
                        var p = origin + new Vector3(dx, 0f, dz) * ObjectRules.Step(definition);
                        if (!rules.CanPlaceAt(definition, placed, p, yawNow, out _)) continue;
                        best = dx * dx + dz * dz;
                        spot = p;
                    }
                    if (best == float.MaxValue) continue;
                    placed.transform.position = spot;
                    return true;
                }
                GameLog.Warn($"[ObjectPlacer] {placed.Id}가 벽에 묻혔는데 {WallEscapeSearch}m 안에 놓을 자리가 없어요: {placed.transform.position}");
            }
            return moved;
        }
    }
}
