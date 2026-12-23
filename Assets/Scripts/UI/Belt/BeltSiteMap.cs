using System.Collections.Generic;
using APC.Core;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using UnityEngine;
using static APC.UI.BeltGeometry;

namespace APC.UI
{
    /// <summary>깔린 벨트에 붙는 자리 (M40-2, GDD 7.10a): 이미 있는 지점, 또는 깔린 구간 위 한 점(저장 때 새 지점으로 자름).</summary>
    struct BeltTap
    {
        public BeltJunction Junction;
        public ConveyorBelt Belt;
        public float Along;
        public Vector3 Point;
    }

    /// <summary>하차 팔레트 출구 하나: 존 변 위 점 · 바깥 방향 (M54-4).</summary>
    struct BeltExit
    {
        public InteractionZone Zone;
        public Vector3 Edge;
        public Vector3 Out;
    }

    /// <summary>
    /// 벨트 설치 화면의 부지 판정 (R6-2, 옛 BeltPlacer 안): 열린 바닥 범위 · 시설 사각형 · 존 · 깔린 벨트 · 지점 · 하차 팔레트 출구.
    /// 그리던 줄과 상관없는 판정만 — 그리던 줄의 예외(Start 존 · 붙는 칸)는 `BeltDraft`가 얹는다.
    /// </summary>
    sealed class BeltSiteMap
    {
        readonly Registry<InteractionZone> zones;
        readonly Registry<SharedStorage> storages;
        readonly Registry<ConveyorBelt> belts;
        readonly Registry<BeltJunction> junctions;
        readonly Registry<ShelfModel> shelfModels;
        readonly IPlacementSpace space;
        readonly Data.GameDatabase database;
        readonly float pickDistance;
        readonly List<Vector3> samples = new();

        public readonly List<Rect> FacilityRects = new(); // 시설 · 깔린 벨트 자리 (x = 월드 x, y = 월드 z)
        public readonly List<BeltExit> Exits = new();
        public Bounds Area { get; private set; }

        public BeltSiteMap(Registry<InteractionZone> zones, Registry<SharedStorage> storages, Registry<ConveyorBelt> belts, Registry<BeltJunction> junctions,
            Registry<ShelfModel> shelfModels, IPlacementSpace space, Data.GameDatabase database, float pickDistance)
        {
            this.zones = zones;
            this.storages = storages;
            this.belts = belts;
            this.junctions = junctions;
            this.shelfModels = shelfModels;
            this.space = space;
            this.database = database;
            this.pickDistance = pickDistance;
        }

        Data.LogisticsConfig Config => database.Logistics;
        public IEnumerable<Rect> OpenRects => space.OpenRects;
        public Registry<InteractionZone> Zones => zones;

        public bool IsOpen(Vector2 xz) => space.IsOpen(new Vector3(xz.x, 0f, xz.y));

        // ── 격자 · 막힌 칸 ───────────────────────────────────

        /// <summary>열린 바닥(IPlacementSpace) 범위 + 시설 · 깔린 벨트 사각형을 모은다 (M20-4: 2m 격자 없음 — 판정은 사각형으로).</summary>
        public void Collect()
        {
            FacilityRects.Clear();
            var area = default(Bounds);
            var first = true;
            foreach (var open in space.OpenRects)
            {
                var b = new Bounds(new Vector3(open.center.x, 0f, open.center.y), new Vector3(open.width, 0f, open.height));
                if (first) area = b;
                else area.Encapsulate(b);
                first = false;
            }
            Area = area;

            // 시설 자리: 충돌체(책상 · 저금통 · 소품 · 벽 · **깔린 벨트**, 바닥 · 사람 · 화물 빼고) + 선반 모델.
            // 보관 더미(SharedStorage)는 하차 칸에선 모듈 Content에 붙어 있어 경계를 쓰면 모듈 전체가 막힌다 → 옆 존이 막는 것으로 충분
            foreach (var hit in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (hit.isTrigger || hit is CharacterController || hit.bounds.max.y < 0.3f || hit.GetComponentInParent<Cargo>() != null || hit.GetComponentInParent<Interactor>() != null) continue;
                AddFacility(hit.bounds);
            }
            foreach (var shelf in shelfModels) // 구역 보관함(Shelf) 전체가 아니라 모델마다 — 가운데 통로는 비움
            {
                var renderers = shelf.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) continue;
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                AddFacility(b);
            }
            // 트럭 ↔ 하차 팔레트 통로 (M58, 원본): 벨트가 가로지르면 하차 알바가 못 지나간다
            foreach (var zone in zones)
            {
                if (zone is not TruckPickupZone { Bay: { Storage: { } pallet } }) continue;
                var r = zone.WorldRect;
                var inner = pallet.Center - pallet.transform.right * 2.5f; // 팔레트 존(5 × 5m)의 트럭 쪽 변
                FacilityRects.Add(Rect.MinMaxRect(Mathf.Min(r.center.x, inner.x), Mathf.Min(r.yMin, inner.z), Mathf.Max(r.center.x, inner.x), Mathf.Max(r.yMax, inner.z)));
            }
            // 분류 작업대 임시 보관함(M54): 충돌체 · 존이 없어 다른 벨트가 가로질렀다 — 안쪽 1m만 막음 (변에 붙는 벨트 끝은 0.5m 덜 들어가 안 닿음)
            foreach (var storage in storages)
            {
                if (storage.Bench == null) continue;
                var c = storage.transform.position;
                FacilityRects.Add(new Rect(c.x - 0.5f, c.z - 0.5f, 1f, 1f));
                // 분류대 앞 통로(보관함 중심에서 3 ~ 5m, 분류대 폭 2m): 벨트가 지나가면 분류하는 알바가 못 들어감
                var d = storage.Bench.position - c;
                var toBench = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));
                var side = new Vector3(toBench.z, 0f, toBench.x);
                var p0 = c + toBench * 3f - side;
                var p1 = c + toBench * 5f + side;
                FacilityRects.Add(Rect.MinMaxRect(Mathf.Min(p0.x, p1.x), Mathf.Min(p0.z, p1.z), Mathf.Max(p0.x, p1.x), Mathf.Max(p0.z, p1.z)));
            }
        }

        void AddFacility(Bounds b) => FacilityRects.Add(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z));

        /// <summary>그 점에 벨트 폭 사각형 하나를 놓을 수 있는가: 열린 칸 안 · 시설 · 다른 존과 안 겹침. a · b 존 안이면 예외(놓을 수 있음).</summary>
        public bool PointFree(Vector3 point, InteractionZone a, InteractionZone b)
        {
            if ((a != null && a.Contains(point)) || (b != null && b.Contains(point))) return true;
            var half = Config.BeltWidth * 0.5f - 0.02f; // 경계에 딱 닿는 것은 겹침 아님
            var footprint = new Rect(point.x - half, point.z - half, half * 2f, half * 2f);
            if (!IsOpen(footprint.min) || !IsOpen(footprint.max) || !IsOpen(new Vector2(footprint.xMin, footprint.yMax)) || !IsOpen(new Vector2(footprint.xMax, footprint.yMin))) return false;
            foreach (var rect in FacilityRects)
            {
                if (rect.Overlaps(footprint)) return false;
            }
            foreach (var zone in zones)
            {
                if (zone != a && zone != b && zone.WorldRect.Overlaps(footprint)) return false;
            }
            return true;
        }

        /// <summary>a → b 벨트 폭 표본이 모두 `PointFree` (그리던 줄이 없을 때 — 출구 검사).</summary>
        bool SegmentFree(Vector3 a, Vector3 b, InteractionZone allowedEnd)
        {
            samples.Clear();
            ConveyorBelt.Footprint(a, b, samples);
            foreach (var point in samples)
            {
                if (!PointFree(point, null, allowedEnd)) return false;
            }
            return true;
        }

        // ── 존 · 벨트 찾기 ───────────────────────────────────

        // 연결은 하차 칸 공간 → 스캔 모듈 팔레트뿐 (2026-11-24 축소, ConveyorBelt.CanConnect)
        public static IBeltStart AsStart(InteractionZone zone) => zone is StorageZone { Storage: { Kind: StorageKind.Pallet } storage } ? storage : null;

        public static IBeltEnd AsEnd(InteractionZone zone) => zone is StorageZone { Storage: { Kind: StorageKind.Scan } storage } ? storage : null;

        /// <summary>누른 곳에서 pickDistance 안의 가장 가까운 벨트.</summary>
        public ConveyorBelt BeltAt(Vector3 ground)
        {
            ConveyorBelt best = null;
            var bestDistance = pickDistance;
            foreach (var belt in belts)
            {
                var distance = belt.DistanceTo(ground);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = belt;
            }
            return best;
        }

        public BeltJunction NearJunction(Vector3 ground)
        {
            foreach (var junction in junctions)
            {
                var p = junction.transform.position;
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(ground.x, ground.z)) < Config.BeltWidth * 0.75f) return junction;
            }
            return null;
        }

        /// <summary>그 자리의 벨트를 이을 수 있는 존. `InteractionZone.FindAt`은 겹친 존 중 하나만 줘서 트럭 픽업 존이 하차 팔레트를 가렸다 (2026-12-15 버그).</summary>
        public InteractionZone ZoneAt(Vector3 ground, System.Predicate<InteractionZone> match)
        {
            foreach (var zone in zones)
            {
                if (match(zone) && (zone.Contains(ground) || EndRect(zone, out _).Contains(new Vector2(ground.x, ground.z)))) return zone; // 분류 작업대 = 존(작업대 앞)이 아니라 보관함 몸체 위 (M54)
            }
            return null;
        }

        /// <summary>그 위치가 든 1m 바닥 칸의 가운데 (n + 0.5, M28-3).</summary>
        public Vector3 TileCenter(Vector3 p)
        {
            var size = Config.BeltSnap;
            return new Vector3((Mathf.Floor(p.x / size) + 0.5f) * size, 0f, (Mathf.Floor(p.z / size) + 0.5f) * size);
        }

        /// <summary>
        /// 벨트 끝이 붙는 사각형 (M54-3, GDD 7.10): 분류 작업대 임시 보관함은 존(작업대 앞뒤 사람 자리까지 넓음)이 아니라 보관함 몸체(4 × 4칸 = 2m),
        /// 들어가는 축은 그 가운데의 1m 칸 — 0.5m 칸 배치라 연결 칸이 (2, 3) 또는 (1, 2) · (3, 4). 작업대 쪽 변은 막음(`closed` = 보관함 → 작업대 방향). 그 밖은 존 그대로.
        /// </summary>
        public static Rect EndRect(InteractionZone zone, out Vector3 closed)
        {
            closed = Vector3.zero;
            if (zone is not StorageZone { Storage: { Bench: { } bench } storage }) return zone.WorldRect;
            const float Half = 2.5f * Data.ObjectDefinition.Cell; // 보관함 5칸(2.5m)의 절반 — 가운데 칸으로 벨트가 곧게 (2026-12-16 사용자, 옛 4칸)
            var c = storage.transform.position;
            var d = bench.position - c;
            closed = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));
            return new Rect(c.x - Half, c.z - Half, Half * 2f, Half * 2f);
        }

        /// <summary>끝으로 들어가는 축: 분류 작업대 보관함 = 정확히 가운데 (5칸이라 가운데 칸), 옛 분류 테이블 = 1m 칸 가운데 (M28-3).</summary>
        public Vector3 EndAxis(InteractionZone zone, Rect rect)
        {
            var c = new Vector3(rect.center.x, 0f, rect.center.y);
            return zone is StorageZone { Storage: { Bench: not null } } ? c : TileCenter(c);
        }

        // ── 깔린 벨트에 붙기 (합류 · 분리, M40-2) ─────────────────

        /// <summary>
        /// 그 바닥 점에서 깔린 벨트에 붙을 자리 (GDD 7.10a `임시` 규칙): 이미 있는 지점(합류/분리 섞임 금지 · 3줄까지) 또는
        /// 구간 위 1m 칸 가운데(꺾인 점 포함) — 양 끝(하차 팔레트 · 분류 테이블 · 지점) · 게이트에서 1m 이상. reason = 벨트 위인데 못 붙는 이유.
        /// asStart = 분리(나가는 줄 추가), 아니면 합류(들어오는 줄 추가).
        /// </summary>
        public bool TryTap(Vector3 ground, bool asStart, out BeltTap tap, out string reason)
        {
            tap = default;
            reason = null;
            var junction = NearJunction(ground);
            if (junction != null)
            {
                if (asStart ? junction.IsMerge : junction.IsSplit)
                {
                    reason = asStart ? "합류 지점에서는 나눌 수 없어요 — 뒤 벨트에서 나누세요" : "분리 지점으로는 합칠 수 없어요 — 앞 벨트에 이으세요";
                    return false;
                }
                if ((asStart ? junction.Outputs.Count : junction.Inputs.Count) >= BeltJunction.MaxLines)
                {
                    reason = "한 지점에 줄은 3개까지예요";
                    return false;
                }
                var p = junction.transform.position;
                tap = new BeltTap { Junction = junction, Point = new Vector3(p.x, 0f, p.z) };
                return true;
            }
            var belt = BeltAt(ground);
            if (belt == null || (belt.Start as Object) == null || (belt.End as Object) == null) return false;
            belt.PoseAt(belt.DistanceAlong(ground), out var point, out var dir);
            var snapped = TileCenter(point);
            var q = Mathf.Abs(dir.x) > 0.5f ? new Vector3(snapped.x, 0f, point.z) : new Vector3(point.x, 0f, snapped.z);
            var along = belt.DistanceAlong(q);
            const float Gap = 1f - 0.01f;
            if (belt.DistanceTo(q) > 0.01f || along < Gap || along > belt.Length - Gap)
            {
                reason = "벨트 끝 · 지점에서 1m 떨어진 곳에 이어 주세요";
                return false;
            }
            // 꺾인 점도 됨 (사용자 2026-12-04): L의 빈 두 방향으로만 붙음 — 겹침 검사(SegmentFree)가 쓰인 방향을 막음
            foreach (var gate in belt.Gates)
            {
                if (gate == null || Mathf.Abs(gate.Distance - along) >= Gap) continue;
                reason = "게이트에서 1m 떨어진 곳에 이어 주세요";
                return false;
            }
            tap = new BeltTap { Belt = belt, Along = along, Point = q };
            return true;
        }

        // ── 하차 팔레트 출구 (M54-4, GDD 7.10) ──────

        static readonly float[] Lanes = { 0f, -1f, 1f }; // 가운데 출구 + 양옆 1m (1m 칸) `임시`
        const float ExitPickRadius = 0.9f; // 화살표를 누르는 거리 (m) `임시`

        /// <summary>
        /// 모든 하차 팔레트의 출구 = 하차 입구(바깥 벽 쪽 = 오브젝트 로컬 −x, M53-7)를 뺀 3면 × 가운데 · 좌 · 우 = 최대 9개.
        /// 이미 벨트가 나가는 출구와 앞 곧은 1칸이 막힌 출구는 뺀다 — 막힌 출구는 화살표가 없다.
        /// </summary>
        public void CollectExits()
        {
            Exits.Clear();
            var need = EndStraight + Config.BeltWidth * 0.5f;
            foreach (var zone in zones)
            {
                if (AsStart(zone) is not SharedStorage storage) continue;
                var rect = zone.WorldRect;
                var c = new Vector3(rect.center.x, 0f, rect.center.y);
                var wall = -storage.transform.right;
                wall = new Vector3(Mathf.Round(wall.x), 0f, Mathf.Round(wall.z));
                foreach (var d in Directions)
                {
                    if (d == wall) continue;
                    var horizontal = d.x != 0f;
                    var along = horizontal ? Vector3.forward : Vector3.right;
                    // 면마다 가운데 + 양옆 3개, 변 가운데 기준 대칭 (2026-12-16 사용자) — 하차 · 분류 작업대는 중심이 1m 격자 위(ObjectDefinition.snap = 1)라 보관함 가운데 축과 맞는다
                    foreach (var offset in Lanes)
                    {
                        var lane = c + along * offset; // 칸 중심에 다시 맞추면 0.5m 치우친다
                        var edge = horizontal ? new Vector3(c.x + d.x * rect.width * 0.5f, 0f, lane.z) : new Vector3(lane.x, 0f, c.z + d.z * rect.height * 0.5f);
                        if (ExitUsed(storage, edge) || !SegmentFree(edge, edge + d * need, zone)) continue;
                        Exits.Add(new BeltExit { Zone = zone, Edge = edge, Out = d });
                    }
                }
            }
        }

        bool ExitUsed(SharedStorage storage, Vector3 edge)
        {
            foreach (var belt in belts)
            {
                if (ReferenceEquals(belt.Start, storage) && belt.Points.Count > 0 && Flat(belt.Points[0] - edge).sqrMagnitude < 0.25f) return true;
            }
            return false;
        }

        /// <summary>누른 자리에서 가장 가까운 출구 화살표 (화살표 = 변 바깥 0.5m).</summary>
        public BeltExit? NearestExit(Vector3 ground)
        {
            CollectExits();
            BeltExit? best = null;
            var bestDistance = ExitPickRadius;
            foreach (var exit in Exits)
            {
                var distance = Flat(exit.Edge + exit.Out * 0.5f - ground).magnitude;
                if (distance >= bestDistance) continue;
                best = exit;
                bestDistance = distance;
            }
            return best;
        }
    }
}
