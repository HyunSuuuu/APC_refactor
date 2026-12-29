using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Site;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 오브젝트 놓기 판정 (R6-3, 옛 ObjectPlacer.Edit의 칸 · 판정 · 벽에 붙는 오브젝트 부분). 몸체 · 벨트 겹침은 공간(`IPlacementSpace`, R4-3), 구역 · 방은 `Areas`.
    /// 칸 = 0.5m(`ObjectDefinition.Cell`, 바닥 타일 1장 = 2 × 2, GDD 4.1 M53), 오브젝트 뿌리 = 몸체(차지 칸) 가운데, 작업 자리 = 프리팹의 상호작용 존(칸에 안 들어감, M32-3).
    /// 못 놓음 = 몸체가 모듈 밖 · 경계 넘음 · 허용 구역 아님 · 다른 몸체와 겹침 · 벨트 칸 · 다른 작업 존을 덮음, 또는 내 작업 존을 다른 몸체가 덮음.
    /// 작업 자리(상호작용 존)는 칸 수에 안 들어가고 존끼리는 겹쳐도 된다 (2026-12-01). 마지막 판정이 걸린 상대는 `HasConflict` · `ConflictRect`(격자에 빨갛게).
    /// </summary>
    sealed class ObjectRules
    {
        const float DoorGap = 1f; // 상 · 하차 입구 사이 최소 틈 = 벽 한 칸(SiteWalls.WallLength 1m) — 입구 사이엔 항상 벽이 하나 (2026-12-16 사용자)
        const float WallSpotSearch = 60f; // 벽을 따라 찾는 거리 (m) `임시`
        const float LandSearch = 60f, LandStep = 1f; // 새 물류센터: 화면 가운데에 자리가 없을 때 땅 전체 (m) `임시`

        readonly Areas areas;
        readonly IPlacementSpace space;
        readonly Registry<PlacedObject> placedObjects;
        readonly Registry<InteractionZone> interactionZones;
        readonly GameDatabase database;
        readonly ObjectWallGeometry walls;
        readonly Rail.RailTrack railTrack; // 전체 맵에만 (R14, 원본 RailTrack.Instance) — 없으면 null
        readonly Registry<Rail.RailStation> railStations;
        readonly FullMap fullMap; // 전체 맵에만
        readonly CenterRules center; // 새 물류센터에만 (N1-3) — 주요 · 하위 건물
        readonly List<Rect> ownZones = new();

        /// <summary>역 (전체 맵) — 레일 옆에만 놓고, 마지막 하나는 못 뺀다 (원본 R14).</summary>
        public const string StationId = Rail.RailStation.Id;

        public ObjectRules(Areas areas, IPlacementSpace space, Registry<PlacedObject> placedObjects, Registry<InteractionZone> interactionZones, GameDatabase database, ObjectWallGeometry walls, Rail.RailTrack railTrack, Registry<Rail.RailStation> railStations, FullMap fullMap, CenterRules center)
        {
            this.center = center;
            this.fullMap = fullMap;
            this.railTrack = railTrack;
            this.railStations = railStations;
            this.areas = areas;
            this.space = space;
            this.placedObjects = placedObjects;
            this.interactionZones = interactionZones;
            this.database = database;
            this.walls = walls;
        }

        public ObjectCatalog Catalog => database.Objects;
        float CellSize => database.Site.CellSize;

        /// <summary>마지막 CanPlaceAt이 걸린 상대 (다른 몸체 · 작업 자리) — 격자에 빨갛게 (2026-12-02, 어디가 문제인지 못 찾았음).</summary>
        public bool HasConflict { get; private set; }
        public Rect ConflictRect { get; private set; }

        void SetConflict(Rect rect)
        {
            ConflictRect = rect;
            HasConflict = true;
        }

        // ── 칸 ───────────────────────────────────────────────

        /// <summary>반경 m → 배치 칸 고리 수.</summary>
        public static int Rings(float meters) => Mathf.RoundToInt(meters / ObjectDefinition.Cell);

        public static Vector2Int RotatedSize(ObjectDefinition definition, float yaw)
        {
            if (definition == null) return Vector2Int.one;
            var quarter = Mathf.RoundToInt(yaw / 90f) & 1;
            var cells = definition.Cells;
            return quarter == 1 ? new Vector2Int(cells.y, cells.x) : cells;
        }

        /// <summary>차지 칸 가운데를 배치 칸(ObjectDefinition.Cell)에 맞춘다 (홀수 칸 = 칸 가운데, 짝수 칸 = 칸 경계).</summary>
        public static Vector3 Snap(ObjectDefinition definition, Vector3 p, Vector2Int size)
        {
            var snapped = SnapCell(p, size);
            var step = Step(definition);
            if (step <= ObjectDefinition.Cell) return snapped;
            // 배치 간격이 칸보다 큰 것(하차 팔레트 · 분류 작업대 = 1m)은 짝수 칸 축의 중심을 그 격자에 — 출구 3개 · 보관함 가운데 축이 같은 격자에 맞는다 (2026-12-16 사용자)
            if ((size.x & 1) == 0) snapped.x = Mathf.Round(p.x / step) * step;
            if ((size.y & 1) == 0) snapped.z = Mathf.Round(p.z / step) * step;
            return snapped;
        }

        /// <summary>둘레를 찾아볼 걸음 = 배치 간격 (Snap과 같은 격자, R4-2 데이터).</summary>
        public static float Step(ObjectDefinition definition) => definition != null ? definition.snap : ObjectDefinition.Cell;

        static Vector3 SnapCell(Vector3 p, Vector2Int size)
        {
            const float s = ObjectDefinition.Cell;
            float Axis(float v, int n) => (n & 1) == 1 ? (Mathf.Floor(v / s) + 0.5f) * s : Mathf.Round(v / s) * s;
            return new Vector3(Axis(p.x, size.x), 0f, Axis(p.z, size.y));
        }

        /// <summary>벽에 붙는 것의 회전 — 왼쪽 0 · 북 90 · 오른쪽 180 · 남 270 (로컬 −x = 바깥, 북 · 남은 원본 R14).</summary>
        public static float MountYaw(ObjectDefinition definition) => definition == null ? 0f : definition.mount switch
        {
            WallMount.North => 90f,
            WallMount.Right => 180f,
            WallMount.South => 270f,
            _ => 0f,
        };

        /// <summary>바깥 방향 (월드 x · z).</summary>
        static Vector2 MountOutward(ObjectDefinition definition) => definition.mount switch
        {
            WallMount.North => Vector2.up,
            WallMount.Right => Vector2.right,
            WallMount.South => Vector2.down,
            _ => Vector2.left,
        };

        public static string MountName(ObjectDefinition definition) => definition.mount switch
        {
            WallMount.North => "북쪽",
            WallMount.Right => "오른쪽",
            WallMount.South => "남쪽",
            _ => "왼쪽",
        };

        /// <summary>사각형의 바깥쪽 변 자리 (바깥 축 좌표).</summary>
        static float EdgeOf(Rect rect, Vector2 outward) => outward.x < 0f ? rect.xMin : outward.x > 0f ? rect.xMax : outward.y < 0f ? rect.yMin : rect.yMax;

        public Rect Body(ObjectDefinition definition, Vector3 center, float yaw) => space.Body(definition, center, yaw);
        public Rect BodyOf(PlacedObject placed) => space.BodyOf(placed);

        static Rect Shrink(Rect r) => new(r.x + 0.05f, r.y + 0.05f, r.width - 0.1f, r.height - 0.1f);

        static Rect Grow(Rect r, float by) => new(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f);

        /// <summary>상 · 하차 입구 모델(`Exit`)이 바닥에 차지하는 사각형. asPrefab = 프리팹을 center · yaw에 놓았을 때, 아니면 놓인 그대로.</summary>
        static bool DoorRect(Transform root, bool asPrefab, Vector3 center, float yaw, out Rect rect)
        {
            rect = default;
            if (root == null) return false;
            Renderer exit = null;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "Exit") exit = r;
            }
            if (exit == null) return false;
            var b = exit.bounds;
            var toWorld = asPrefab ? Matrix4x4.TRS(center, Quaternion.Euler(0f, yaw, 0f), Vector3.one) * root.worldToLocalMatrix : Matrix4x4.identity;
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            for (var i = 0; i < 4; i++)
            {
                var p = toWorld.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, 0f, (i & 2) == 0 ? b.min.z : b.max.z));
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            rect = Rect.MinMaxRect(minX, minZ, maxX, maxZ);
            return true;
        }

        // ── 판정 ─────────────────────────────────────────────

        /// <summary>그 자리 · 방향에 놓을 수 있나. 안 되면 why에 이유.</summary>
        /// <summary>벽에 붙는 오브젝트가 아직 그 벽에 붙어 있는가 (확장으로 벽이 밀렸는지만 — 벨트 · 겹침은 안 봄).</summary>
        public bool StillOnWall(ObjectDefinition definition, Vector3 center, float yaw) => OnWall(definition, Body(definition, center, yaw));

        /// <summary>뺄 수 있나 (원본 R14: 마지막 역은 못 뺀다). 안 되면 why.</summary>
        public bool CanRemove(PlacedObject obj, out string why)
        {
            why = !fullMap.IsCenter() && obj.TryGetComponent<Rail.RailStation>(out _) && railStations.Count <= 1 ? "마지막 역은 뺄 수 없어요"
                : center != null && center.IsNeeded(obj) ? "하위 건물을 먼저 빼 주세요" : null;
            return why == null;
        }

        public bool CanPlace(PlacedObject obj, Vector3 center, float yaw, out string why) => CanPlaceAt(Catalog.Get(obj.Id), obj, center, yaw, out why);

        /// <summary>지금 선 자리에 그대로 둘 수 있나 — 주요 건물은 따라온 하위 건물까지 (GDD 4.4).</summary>
        public bool CanStay(PlacedObject obj, List<PlacedObject> family, out string why)
        {
            if (!CanPlace(obj, obj.transform.position, obj.transform.eulerAngles.y, out why)) return false;
            foreach (var sub in family) if (!CanPlace(sub, sub.transform.position, sub.transform.eulerAngles.y, out why)) return false;
            return true;
        }

        // ── 주요 · 하위 건물 (N1-3, 새 물류센터에만) ─────────────────

        /// <summary>배치 화면에서 고를 수 있나 (센터 확장 건물은 고정).</summary>
        public bool CanPick(PlacedObject obj) => center == null || CenterRules.Movable(obj.Id);

        /// <summary>같이 옮겨지는 하위 건물들.</summary>
        public List<PlacedObject> FamilyOf(PlacedObject obj) => center != null ? center.Family(obj) : new List<PlacedObject>();

        /// <summary>바닥에 보일 범위: 주요 건물이면 제 범위, 하위 건물이면 딸릴 수 있는 주요 건물들의 범위.</summary>
        public void Ranges(PlacedObject obj, Rect? land, List<Rect> result)
        {
            result.Clear();
            if (center == null || obj == null) return;
            if (center.IsMain(obj.Id)) Add(center.Zone(obj));
            else foreach (var main in center.Parents(obj.Id)) Add(center.Zone(main));

            void Add(Rect zone) // 땅 밖으로 나간 선은 안 그린다
            {
                if (land is { } l) zone = Rect.MinMaxRect(Mathf.Max(zone.xMin, l.xMin), Mathf.Max(zone.yMin, l.yMin), Mathf.Min(zone.xMax, l.xMax), Mathf.Min(zone.yMax, l.yMax));
                result.Add(zone);
            }
        }

        /// <summary>놓을 주요 건물이 아직 없는 하위 건물이면 그 주요 건물 이름, 아니면 null.</summary>
        public string MissingParent(ObjectDefinition definition)
        {
            if (center == null || !center.IsSub(definition.id)) return null;
            foreach (var _ in center.Parents(definition.id)) return null;
            return center.ParentName(definition.id);
        }

        /// <summary>작업 자리를 막는 바닥: 주요 건물은 모델이 선 자리만 (본체 바닥은 걸어 다닌다).</summary>
        Rect Blocking(string id, Vector3 at, float yaw, Rect body) => center != null && center.IsMain(id) ? center.Solid(id, at, yaw) : body;

        Rect Blocking(PlacedObject obj) => Blocking(obj.Id, obj.transform.position, obj.transform.eulerAngles.y, BodyOf(obj));

        const float LargestHalf = 6.5f; // 가장 큰 몸체(12m)의 반 + 여유

        /// <summary>몸체를 재 보지 않아도 닿을 수 없는 거리인가 — 젠가를 끌면 선반 30개를 한꺼번에 봐서.</summary>
        static bool Far(Rect rect, PlacedObject other)
        {
            var p = other.transform.position;
            return p.x < rect.xMin - LargestHalf || p.x > rect.xMax + LargestHalf || p.z < rect.yMin - LargestHalf || p.z > rect.yMax + LargestHalf;
        }

        /// <summary>몸체가 겹치는 놓인 것. 하위 건물과 제 주요 건물은 모델이 선 자리끼리만 본다.</summary>
        PlacedObject BodyHit(ObjectDefinition definition, Vector3 at, float yaw, Rect inner, PlacedObject self)
        {
            if (center == null || definition == null) return space.BodyOverlapping(inner, self);
            foreach (var other in placedObjects)
            {
                if (other == self || Far(inner, other)) continue;
                var mine = center.IsSubOf(other.Id, definition.id) ? Shrink(center.Solid(definition.id, at, yaw)) : inner;
                if (mine.Overlaps(center.IsSubOf(definition.id, other.Id) ? Blocking(other) : BodyOf(other))) return other;
            }
            return null;
        }

        /// <summary>작업 자리를 덮는 놓인 것.</summary>
        PlacedObject ZoneHit(Rect zone, PlacedObject self)
        {
            if (center == null) return space.BodyOverlapping(zone, self, 0.05f); // Shrink와 같은 0.05
            foreach (var other in placedObjects) if (other != self && !Far(zone, other) && zone.Overlaps(Shrink(Blocking(other)))) return other;
            return null;
        }

        /// <summary>definition을 그 자리 · 방향에 놓을 수 있나 (self = 옮기는 오브젝트 자신, 새로 놓을 땐 null).</summary>
        public bool CanPlaceAt(ObjectDefinition definition, PlacedObject self, Vector3 center, float yaw, out string why)
        {
            HasConflict = false;
            var rect = Body(definition, center, yaw);
            var module = areas.At(new Vector3(rect.center.x, 0f, rect.center.y));
            if (module == null) { why = "열린 구역 안에 놓으세요"; return false; }
            if (definition != null && definition.id == ObjectPlacer.HintId && ObjectPlacer.HintRect is { } hint && (rect.center - hint.center).sqrMagnitude > 0.3f * 0.3f)
            {
                why = "반짝이는 자리에 놓으세요"; // 첫 튜토리얼 (M56-12)
                return false;
            }
            var moduleRect = module.Bounds;
            if (!InsideFloor(rect, module, moduleRect))
            {
                why = module.IsOpenFloor ? "열린 바닥 안에 놓으세요" : "구역 경계를 넘을 수 없어요";
                return false;
            }
            if (definition != null && definition.mount != WallMount.None && !OnWall(definition, rect))
            {
                why = $"{MountName(definition)} 바깥 벽에 붙여 놓으세요";
                return false;
            }
            // 빈 바닥이면 무엇이든 (M53-3 · 선반도 M53-4, GDD 4.1 — 옛 ㄷ자 선반 구역 가운데 1개 M45-6 삭제), 남은 모듈 방은 구역 규칙 그대로
            var anywhere = module.IsOpenFloor;
            if (definition != null && !anywhere && (definition.zones & module.Zone) == 0) { why = $"{definition.displayName}은(는) 이 구역에 놓을 수 없어요"; return false; }
            // 휴게실은 모듈보다 방(벽)이 작다 — 벽 밖 띠(문 앞 등)에 놓이지 않게 방 안쪽만 (2026-12-12 사용자)
            if (module.InsideWalls && module.TryRoomRect(out var room)
                && (rect.xMin < room.xMin - 0.01f || rect.xMax > room.xMax + 0.01f || rect.yMin < room.yMin - 0.01f || rect.yMax > room.yMax + 0.01f))
            {
                why = "휴게실 벽 안에 놓으세요";
                SetConflict(room);
                return false;
            }
            if (this.center != null && definition != null && this.center.IsSub(definition.id) && this.center.ParentOf(definition.id, rect) == null)
            {
                why = $"{this.center.ParentName(definition.id)} 범위 안에 놓으세요"; // GDD 4.3
                return false;
            }
            var inner = Shrink(rect);
            if (BodyHit(definition, center, yaw, inner, self) is { } hit)
            {
                why = "다른 오브젝트와 겹쳐요";
                SetConflict(BodyOf(hit));
                return false;
            }
            var onRail = definition != null && definition.id == StationId && fullMap.IsCenter(); // 새 물류센터의 정차 지점은 기찻길 위에만 (GDD 7.8)
            if (onRail && (railTrack == null || !railTrack.Covers(Rail.RailStation.Core(center)))) { why = "기찻길 위에 놓으세요"; return false; }
            if (!onRail && railTrack != null && railTrack.Covers(rect)) { why = "기찻길 위에는 놓을 수 없어요"; return false; }
            if (!onRail && definition != null && definition.id == StationId && (railTrack == null || !railTrack.Covers(rect, Rail.RailStation.RailReach))) { why = "레일 바로 옆에 놓으세요"; return false; }
            if (space.OverlapsBelt(inner)) { why = "컨베이어 벨트 위에는 놓을 수 없어요"; return false; }
            // 상 · 하차 입구 모델(6m)은 몸체(4m)보다 넓다 — 입구끼리 겹치면 겹쳐 그려져 깜빡인다 (2026-12-16 사용자)
            if (definition != null && definition.mount != WallMount.None && DoorRect(definition.prefab != null ? definition.prefab.transform : null, true, center, yaw, out var door))
            {
                foreach (var other in placedObjects)
                {
                    if (other == self || Catalog.Get(other.Id) is not { mount: not WallMount.None }) continue;
                    // 딱 맞닿으면 끝 기둥 면이 같은 자리라 깜빡인다 — 사이에 벽 한 칸(DoorGap)이 들어가게
                    const float reach = DoorGap * 0.5f - 0.01f; // 틈이 딱 1m면 놓을 수 있다 (소수점 오차로 막히지 않게)
                    if (!DoorRect(other.transform, false, Vector3.zero, 0f, out var otherDoor) || !Grow(door, reach).Overlaps(Grow(otherDoor, reach))) continue;
                    why = "다른 상 · 하차 입구와 겹쳐요";
                    SetConflict(otherDoor);
                    return false;
                }
            }
            // 모델이 지금 서 있는 벽(바깥 벽 · 사무실 방 벽)과 겹치면 못 놓음 — 벽에 묻힘 방지 (M43-1). 외벽에 붙어 꺼진 방 벽은 안 봄
            if ((definition == null || definition.mount == WallMount.None) && walls.OverlapsWall(definition, center, yaw, out var wall)) // 벽에 붙는 것은 벽 문이 벽을 비움
            {
                why = "벽과 겹쳐요";
                SetConflict(Rect.MinMaxRect(wall.min.x, wall.min.z, wall.max.x, wall.max.z));
                return false;
            }
            // 몸체가 다른 작업 자리를 덮음 (놓인 오브젝트 · 고정 시설 모두)
            var blocking = definition != null ? Shrink(Blocking(definition.id, center, yaw, rect)) : inner;
            foreach (var zone in interactionZones)
            {
                if (zone == null || !zone.isActiveAndEnabled || PlacedObject.Unguarded(zone) || !blocking.Overlaps(zone.WorldRect)) continue;
                var owner = zone.GetComponentInParent<PlacedObject>();
                if (owner != null && owner == self) continue;
                why = "작업 자리를 막을 수 없어요";
                SetConflict(zone.WorldRect);
                return false;
            }
            // 내 작업 자리를 다른 몸체가 덮음
            PlacedObject.ZoneRects(self != null ? self.transform : definition?.prefab != null ? definition.prefab.transform : null, center, yaw, ownZones);
            foreach (var zoneRect in ownZones)
            {
                if (ZoneHit(zoneRect, self) is { } blocker)
                {
                    why = "작업 자리가 다른 오브젝트에 막혀요";
                    SetConflict(BodyOf(blocker));
                    return false;
                }
            }
            why = null;
            return true;
        }

        /// <summary>
        /// 몸체가 놓일 바닥 안인가 (M53-2, GDD 4.1): 가운데가 빈 바닥 칸이면 몸체가 걸친 칸이 모두 열린 빈 바닥이면 된다(칸 경계 없음).
        /// 그 밖의 모듈(분류 · 하차 · 상차 등 아직 남은 방)은 그 모듈 안에만.
        /// </summary>
        bool InsideFloor(Rect rect, Area module, Rect moduleRect)
        {
            const float e = 0.01f;
            if (rect.xMin >= moduleRect.xMin - e && rect.xMax <= moduleRect.xMax + e && rect.yMin >= moduleRect.yMin - e && rect.yMax <= moduleRect.yMax + e) return true;
            if (!module.IsOpenFloor) return false;
            // 걸친 칸마다 (칸 크기보다 촘촘히 찍어 본다) 열린 빈 바닥이어야 함
            // 정수 횟수로 돈다 — float 끝값 비교(x >= max)는 JIT 정밀도 차이로 영영 안 맞아 에디터가 멈췄다 (2026-12-15)
            var step = CellSize * 0.5f;
            var nx = Mathf.Max(1, Mathf.CeilToInt(rect.width / step));
            var nz = Mathf.Max(1, Mathf.CeilToInt(rect.height / step));
            for (var i = 0; i <= nx; i++)
            {
                var x = Mathf.Lerp(rect.xMin + e, rect.xMax - e, (float)i / nx);
                for (var j = 0; j <= nz; j++)
                {
                    var other = areas.At(new Vector3(x, 0f, Mathf.Lerp(rect.yMin + e, rect.yMax - e, (float)j / nz)));
                    if (other == null || !other.IsOpenFloor) return false;
                }
            }
            return true;
        }

        /// <summary>비어 있는 바닥 칸 (1m) — 몸체 · 작업 자리 · 레일 · 벨트에 안 걸린 열린 빈 바닥. 그리기용이라 물건 크기는 안 본다 (놓기 판정은 CanPlaceAt).</summary>
        public void FreeCells(PlacedObject except, List<Rect> result)
        {
            result.Clear();
            var taken = new HashSet<Vector2Int>();
            void Take(Rect r)
            {
                r = Shrink(r);
                for (var x = Mathf.FloorToInt(r.xMin); x < r.xMax; x++) for (var z = Mathf.FloorToInt(r.yMin); z < r.yMax; z++) taken.Add(new Vector2Int(x, z));
            }
            foreach (var placed in placedObjects) if (placed != except) Take(BodyOf(placed));
            foreach (var zone in interactionZones)
                if (zone != null && zone.isActiveAndEnabled && !PlacedObject.Unguarded(zone) && (except == null || zone.GetComponentInParent<PlacedObject>() != except)) Take(zone.WorldRect);
            if (railTrack != null) railTrack.AddCoveredCells(taken);
            foreach (var area in areas.Open)
            {
                if (!area.IsOpenFloor) continue;
                var floor = area.Bounds;
                for (var x = Mathf.RoundToInt(floor.xMin); x < Mathf.RoundToInt(floor.xMax); x++)
                {
                    for (var z = Mathf.RoundToInt(floor.yMin); z < Mathf.RoundToInt(floor.yMax); z++)
                    {
                        var cell = new Rect(x, z, 1f, 1f);
                        if (!taken.Contains(new Vector2Int(x, z)) && !space.OverlapsBelt(Shrink(cell))) result.Add(cell);
                    }
                }
            }
        }

        // ── 자리 찾기 ─────────────────────────────────────────

        /// <summary>center에서 가까운 칸부터 (배치 칸씩 바깥으로, 반경 search m) 놓을 수 있는 자리를 찾는다.</summary>
        public bool FindSpot(ObjectDefinition definition, Vector3 center, int search, out Vector3 spot)
        {
            var size = RotatedSize(definition, 0f);
            var origin = Snap(definition, center, size);
            if (definition.mount != WallMount.None) return FindWallSpot(definition, origin, out spot);
            if (FindAround(definition, origin, search, Step(definition), out spot)) return true;
            if (this.center == null) return false;
            // 새 물류센터: 화면 가운데에 없으면 하위 건물은 가까운 주요 건물 둘레, 나머지는 땅 전체 (1m씩)
            if (definition.id == StationId) return FindRailSpot(definition, origin, size, out spot);
            var parents = new List<PlacedObject>(this.center.Parents(definition.id));
            if (parents.Count == 0) return !this.center.IsSub(definition.id) && FindAround(definition, origin, LandSearch, LandStep, out spot);
            parents.Sort((a, b) => (a.transform.position - origin).sqrMagnitude.CompareTo((b.transform.position - origin).sqrMagnitude));
            foreach (var main in parents)
            {
                if (FindAround(definition, Snap(definition, main.transform.position, size), this.center.Zone(main).width * 0.5f, Step(definition), out spot)) return true;
            }
            spot = origin;
            return false;
        }

        /// <summary>정차 지점: 기찻길을 따라 가까운 자리.</summary>
        bool FindRailSpot(ObjectDefinition definition, Vector3 origin, Vector2Int size, out Vector3 spot)
        {
            spot = origin;
            if (railTrack == null) return false;
            var best = float.MaxValue;
            foreach (var p in railTrack.Samples)
            {
                var at = Snap(definition, p, size);
                var distance = (at - origin).sqrMagnitude;
                if (distance >= best || !CanPlaceAt(definition, null, at, 0f, out _)) continue;
                best = distance;
                spot = at;
            }
            return best < float.MaxValue;
        }

        bool FindAround(ObjectDefinition definition, Vector3 origin, float search, float step, out Vector3 spot)
        {
            for (var r = 0; r <= Mathf.RoundToInt(search / step); r++)
            {
                for (var dx = -r; dx <= r; dx++)
                {
                    for (var dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue; // 이번 고리만
                        spot = origin + new Vector3(dx, 0f, dz) * step;
                        if (CanPlaceAt(definition, null, spot, 0f, out _)) return true;
                    }
                }
            }
            spot = origin;
            return false;
        }

        /// <summary>[확인] 연속 배치의 다음 자리 = 오른쪽(+x)으로 열린 바닥 끝까지, 없으면 그 근처 · 벽 오브젝트는 벽을 따라.</summary>
        public bool NextSpot(ObjectDefinition definition, Vector3 from, int search, out Vector3 spot)
        {
            if (definition.mount == WallMount.None)
            {
                var step = Body(definition, from, 0f).width;
                for (var x = from.x + step; areas.At(new Vector3(x, 0f, from.z)) != null; x += ObjectDefinition.Cell)
                {
                    spot = new Vector3(x, from.y, from.z);
                    if (CanPlaceAt(definition, null, spot, 0f, out _)) return true;
                }
            }
            return FindSpot(definition, from, search, out spot);
        }

        /// <summary>
        /// 돌린 모양을 놓을 자리 (M38, 2026-12-04 사용자): 제자리가 안 되면 가까운 칸부터 search칸 안을 찾는다 (같은 고리 안에선 가까운 것).
        /// 못 찾으면 제자리에서 막힌 이유를 돌려준다.
        /// </summary>
        public bool FindRotateSpot(PlacedObject obj, Vector3 origin, float yaw, int search, out Vector3 spot, out string why)
        {
            spot = origin;
            if (CanPlace(obj, origin, yaw, out why)) return true;
            for (var r = 1; r <= Rings(search); r++)
            {
                var found = false;
                var best = float.MaxValue;
                for (var dx = -r; dx <= r; dx++)
                {
                    for (var dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue; // 이번 고리만
                        var d = dx * dx + dz * dz;
                        if (d >= best) continue;
                        var p = origin + new Vector3(dx, 0f, dz) * Step(Catalog.Get(obj.Id));
                        if (!CanPlace(obj, p, yaw, out _)) continue;
                        best = d;
                        spot = p;
                        found = true;
                    }
                }
                if (found) return true;
            }
            spot = origin;
            return false;
        }

        // ── 벽에 붙는 오브젝트 (M53-7) ─────────────────────────

        /// <summary>몸체 바깥 변이 열린 칸의 그쪽 끝이고, 그 너머가 안 열린 칸인가 (변 전체).</summary>
        bool OnWall(ObjectDefinition definition, Rect rect)
        {
            const float e = 0.25f;
            var outward = MountOutward(definition);
            var alongZ = outward.x != 0f; // 왼쪽 · 오른쪽 벽은 z를 따라, 북 · 남은 x를 따라
            var edge = EdgeOf(rect, outward);
            var n = Mathf.Max(1, Mathf.CeilToInt((alongZ ? rect.height : rect.width) / (CellSize * 0.5f)));
            var step = new Vector3(outward.x, 0f, outward.y) * e;
            for (var j = 0; j <= n; j++) // 정수 횟수 (InsideFloor와 같은 이유)
            {
                var t = (float)j / n;
                var p = alongZ
                    ? new Vector3(edge, 0f, Mathf.Lerp(rect.yMin + 0.01f, rect.yMax - 0.01f, t))
                    : new Vector3(Mathf.Lerp(rect.xMin + 0.01f, rect.xMax - 0.01f, t), 0f, edge);
                var inside = areas.At(p - step);
                if (inside == null || areas.At(p + step) != null) return false;
                if (Mathf.Abs(EdgeOf(inside.Bounds, outward) - edge) > 0.01f) return false;
            }
            return true;
        }

        /// <summary>p가 있는 열린 칸에서 그쪽으로 열린 칸을 따라가 바깥 벽에 몸체를 붙인 자리 (벽 방향은 격자). 열린 칸이 아니면 false.</summary>
        public bool SnapToWall(ObjectDefinition definition, Vector3 p, out Vector3 snapped)
        {
            snapped = p;
            var module = areas.At(p);
            if (module == null) return false;
            var outward = MountOutward(definition);
            var alongZ = outward.x != 0f;
            var size = RotatedSize(definition, MountYaw(definition));
            var half = (alongZ ? size.x : size.y) * 0.5f * ObjectDefinition.Cell;
            var sign = outward.x + outward.y;
            for (var guard = 0; guard < 256; guard++)
            {
                var edge = EdgeOf(module.Bounds, outward);
                var next = areas.At(alongZ ? new Vector3(edge + sign * 0.25f, 0f, p.z) : new Vector3(p.x, 0f, edge + sign * 0.25f));
                if (next == null)
                {
                    var onGrid = Snap(definition, p, size);
                    snapped = alongZ ? new Vector3(edge - sign * half, p.y, onGrid.z) : new Vector3(onGrid.x, p.y, edge - sign * half);
                    return true;
                }
                module = next;
            }
            return false;
        }

        /// <summary>origin 줄에서 벽에 붙인 뒤 벽을 따라 가까운 자리부터 찾는다.</summary>
        public bool FindWallSpot(ObjectDefinition definition, Vector3 origin, out Vector3 spot)
        {
            spot = origin;
            if (!SnapToWall(definition, origin, out var start)) return false;
            var yaw = MountYaw(definition);
            var along = MountOutward(definition).x != 0f ? Vector3.forward : Vector3.right;
            for (var r = 0; r <= Rings(WallSpotSearch); r++)
            {
                for (var sign = -1; sign <= 1; sign += 2)
                {
                    if (r == 0 && sign > 0) continue;
                    var p = start + along * (sign * r * ObjectDefinition.Cell);
                    if (!SnapToWall(definition, p, out var onWall) || !CanPlaceAt(definition, null, onWall, yaw, out _)) continue;
                    spot = onWall;
                    return true;
                }
            }
            return false;
        }
    }
}
