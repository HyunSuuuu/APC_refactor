using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 동선 검사 (R6-3, 옛 ObjectPlacer.Apply의 RouteBlocked · ReachableZones): 0.5m 격자에서 사람이 설 수 있는 가장 큰 덩어리
    /// (열린 모듈 − 오브젝트 몸체(작업 줄 빼고) − 벨트, 사람 반지름만큼 키움)에 작업 존이 닿는가.
    /// 배치 화면을 열 때(또는 적용할 때) 닿던 존(`Before`)과 놓인 오브젝트의 존이 하나라도 안 닿게 되면 막힘.
    /// </summary>
    sealed class ObjectRoutes
    {
        const float WalkStep = 0.5f;

        readonly Areas areas;
        readonly SiteGrid siteGrid;
        readonly Registry<PlacedObject> placedObjects;
        readonly Registry<ConveyorBelt> conveyorBelts;
        readonly Registry<InteractionZone> interactionZones;
        readonly ObjectRules rules;
        readonly GameDatabase database;

        public ObjectRoutes(Areas areas, SiteGrid siteGrid, Registry<PlacedObject> placedObjects, Registry<ConveyorBelt> conveyorBelts,
            Registry<InteractionZone> interactionZones, ObjectRules rules, GameDatabase database)
        {
            this.areas = areas;
            this.siteGrid = siteGrid;
            this.placedObjects = placedObjects;
            this.conveyorBelts = conveyorBelts;
            this.interactionZones = interactionZones;
            this.rules = rules;
            this.database = database;
        }

        /// <summary>기준: 배치 화면을 열 때 · 마지막으로 적용했을 때 닿던 존.</summary>
        public HashSet<InteractionZone> Before { get; private set; } = new();

        public void MarkBefore() => Before = ReachableZones();

        // 방 컴퓨터(ContractPC)도 센다 — 알바는 안 가도 플레이어는 닿아야 한다 (2026-12-08 사용자)
        public static bool Counts(InteractionZone zone) => zone != null && zone.isActiveAndEnabled && !(zone is PurchasePad);

        /// <summary>
        /// Before · 놓인 오브젝트의 존 중 지금 못 가는 것이 있나. blocked = 첫 존 (카메라), 전부는 blockedRects (빨갛게).
        /// 작업장 배치(`ObjectRules.Yard`)면 Before와 그 작업장의 존만 — 성 맵 건물은 몸체를 통째로 막아 제 존에 원래 못 간다고 나온다.
        /// </summary>
        public bool Blocked(List<Rect> blockedRects, out InteractionZone blocked)
        {
            var after = ReachableZones();
            blocked = null;
            blockedRects.Clear();
            foreach (var zone in interactionZones)
            {
                if (!Counts(zone)) continue;
                var needed = Before.Contains(zone) || (rules.Yard != null ? zone.transform.IsChildOf(rules.Yard.transform) : zone.GetComponentInParent<PlacedObject>() != null);
                if (!needed || after.Contains(zone)) continue;
                blocked ??= zone;
                blockedRects.Add(zone.WorldRect);
            }
            return blocked != null;
        }

        /// <summary>전에 닿던 존이나 added의 존 중 이제 못 가는 것이 있나.</summary>
        public bool LosesZone(HashSet<InteractionZone> before, HashSet<InteractionZone> after, Transform added)
        {
            foreach (var zone in interactionZones)
            {
                if (Counts(zone) && !after.Contains(zone) && (before.Contains(zone) || zone.transform.IsChildOf(added))) return true;
            }
            return false;
        }

        /// <summary>사람이 설 수 있는 가장 큰 덩어리에 닿는 작업 존.</summary>
        public HashSet<InteractionZone> ReachableZones()
        {
            var reached = new HashSet<InteractionZone>();
            if (siteGrid == null) return reached;
            var open = new List<Rect>();
            foreach (var a in areas.Open) open.Add(a.Bounds);
            if (open.Count == 0) return reached;
            var area = open[0];
            foreach (var r in open) area = Rect.MinMaxRect(Mathf.Min(area.xMin, r.xMin), Mathf.Min(area.yMin, r.yMin), Mathf.Max(area.xMax, r.xMax), Mathf.Max(area.yMax, r.yMax));

            Physics.SyncTransforms(); // 배치 화면은 시간이 멈춰 충돌체가 옮기기 전 자리에 남는다 (`ObjectWallGeometry`와 같은 이유)
            var radius = database.Logistics.BeltWalkerRadius;
            var blockers = new List<Rect>();
            foreach (var placed in placedObjects)
            {
                var walk = rules.Catalog.Get(placed.Id)?.walk ?? BodyWalk.Block;
                if (walk == BodyWalk.Over) continue; // 하차 · 상차 오브젝트는 옛 모듈처럼 팔레트 · 작업 자리 위를 걷는다 (M53-7)
                var body = rules.BodyOf(placed);
                // 충돌체만 (R4-2 데이터): ㄷ자 선반(M45-6) 8 × 8 안쪽 · 분류 작업대(M54) 10 × 10 안 통로 · 작업 자리는 걷고 모델 조각만 막음
                // (몸체 전체로 막으면 제 작업 자리에 못 가 '동선을 막을 수 없어요')
                if (walk == BodyWalk.Colliders)
                {
                    foreach (var col in placed.GetComponentsInChildren<BoxCollider>())
                    {
                        if (col.isTrigger) continue;
                        var b = col.bounds;
                        blockers.Add(Rect.MinMaxRect(b.min.x - radius, b.min.z - radius, b.max.x + radius, b.max.z + radius));
                    }
                    continue;
                }
                if (body.width > 0f && body.height > 0f) blockers.Add(Rect.MinMaxRect(body.xMin - radius, body.yMin - radius, body.xMax + radius, body.yMax + radius));
            }
            foreach (var belt in conveyorBelts) ConveyorBelt.BlockRects(belt.Points, belt.Width, radius, blockers);

            var nx = Mathf.CeilToInt(area.width / WalkStep);
            var nz = Mathf.CeilToInt(area.height / WalkStep);
            var free = new bool[nx * nz];
            Vector2 CellPoint(int x, int z) => new(area.xMin + (x + 0.5f) * WalkStep, area.yMin + (z + 0.5f) * WalkStep);
            for (var z = 0; z < nz; z++)
            {
                for (var x = 0; x < nx; x++)
                {
                    var p = CellPoint(x, z);
                    var ok = false;
                    foreach (var r in open) ok |= r.Contains(p);
                    free[z * nx + x] = ok;
                }
            }
            // 장애물은 덮는 칸만 본다 (칸마다 모든 장애물을 돌면 [최종 형태] 자동 배치에서 한 번 10ms — 2026-12-03)
            foreach (var b in blockers)
            {
                var x0 = Mathf.Max(0, Mathf.FloorToInt((b.xMin - area.xMin) / WalkStep) - 1);
                var x1 = Mathf.Min(nx - 1, Mathf.CeilToInt((b.xMax - area.xMin) / WalkStep));
                var z0 = Mathf.Max(0, Mathf.FloorToInt((b.yMin - area.yMin) / WalkStep) - 1);
                var z1 = Mathf.Min(nz - 1, Mathf.CeilToInt((b.yMax - area.yMin) / WalkStep));
                for (var z = z0; z <= z1; z++)
                {
                    for (var x = x0; x <= x1; x++)
                    {
                        if (b.Contains(CellPoint(x, z))) free[z * nx + x] = false;
                    }
                }
            }

            // 가장 큰 덩어리 (4방향)
            var labels = new int[free.Length];
            System.Array.Fill(labels, -1);
            var queue = new Queue<int>();
            int best = -1, bestSize = 0, label = 0;
            for (var i = 0; i < free.Length; i++)
            {
                if (!free[i] || labels[i] >= 0) continue;
                var size = 0;
                labels[i] = label;
                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    var c = queue.Dequeue();
                    size++;
                    var cx = c % nx;
                    var cz = c / nx;
                    void Visit(int n)
                    {
                        if (!free[n] || labels[n] >= 0) return;
                        labels[n] = label;
                        queue.Enqueue(n);
                    }
                    if (cx > 0) Visit(c - 1);
                    if (cx < nx - 1) Visit(c + 1);
                    if (cz > 0) Visit(c - nx);
                    if (cz < nz - 1) Visit(c + nx);
                }
                if (size > bestSize)
                {
                    bestSize = size;
                    best = label;
                }
                label++;
            }

            foreach (var zone in interactionZones)
            {
                if (!Counts(zone)) continue;
                var rect = zone.WorldRect;
                // 방 컴퓨터 작업 자리는 제 책상 몸체(+반경) 안에 다 들어가 있다 — 1m 넓혀 책상 바로 옆에 설 수 있으면 닿는 것으로 (2026-12-08)
                if (zone is Contracts.ContractPC) rect = Rect.MinMaxRect(rect.xMin - 1f, rect.yMin - 1f, rect.xMax + 1f, rect.yMax + 1f);
                var x0 = Mathf.Max(0, Mathf.FloorToInt((rect.xMin - area.xMin) / WalkStep));
                var x1 = Mathf.Min(nx - 1, Mathf.FloorToInt((rect.xMax - area.xMin) / WalkStep));
                var z0 = Mathf.Max(0, Mathf.FloorToInt((rect.yMin - area.yMin) / WalkStep));
                var z1 = Mathf.Min(nz - 1, Mathf.FloorToInt((rect.yMax - area.yMin) / WalkStep));
                var touches = false;
                for (var z = z0; z <= z1 && !touches; z++)
                {
                    for (var x = x0; x <= x1 && !touches; x++) touches = labels[z * nx + x] == best;
                }
                if (touches) reached.Add(zone);
            }
            return reached;
        }
    }
}
