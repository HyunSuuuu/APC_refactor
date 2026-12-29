using System.Collections.Generic;
using APC.Core;
using APC.Navigation;
using APC.Site;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 알바 길찾기 = 방 단위 A* (`Scripts/Navigation`) 하나 (2026-11-25 토글 → 2026-11-26 NavMesh 삭제, A*만).
    /// 첫 알바가 <see cref="Ensure"/>로 만든다 — 부지 격자를 굽고(`SiteNavGrid`), 해금은 그 방만 · 재배치는 전체를
    /// 팝 연출이 끝난 뒤 다시 굽는다. 다시 구운 방을 지나던 알바만 길을 다시 찾는다.
    /// 이동은 NavCrowd 하나가 모든 알바를 한 Update에서 움직인다. 생성 위치 · 서는 · 대기 위치도 이 격자로 붙인다.
    /// </summary>
    public sealed class StaffNav : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Staff.StaffWorker> staffWorkers; // R3-1
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.Areas areas; // R4-1
        [Inject] APC.Site.CapsuleMap capsuleMap; // 캡슐 맵에만 (R14, 원본 CapsuleMap.Instance) — 2층 격자 · 엘리베이터
        APC.Site.SiteGrid siteGrid; // R2-5: 만들 때 넘김 (Awake가 바로 씀)
        internal static StaffNav Shared { get; private set; }

        readonly NavCrowd crowd = new();
        readonly List<Vector3> waypoints = new();
        readonly List<string> unlockedIds = new();
        readonly List<int> changedRooms = new();
        SiteNavGrid site;
        SiteNavGrid upper; // 캡슐 맵 2층 (CapsuleMap 없으면 null)
        // 캡슐 맵: 층이 다른 목적지 = 엘리베이터 정거장까지 걷고(legs) → 타고(riding) → 내려서 목적지로
        readonly Dictionary<int, (Vector3 to, float speed)> legs = new();
        readonly HashSet<int> riding = new();
        readonly Dictionary<int, Transform> bodies = new();
        readonly List<int> arrived = new();
        Tween pending;
        bool rebuildAll;
        readonly Dictionary<Component, FlowField> flows = new(); // 구역마다 하나, 격자가 바뀌면 전부 버린다

        public SiteNavGrid Site => site;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Shared = null;
            Frozen = false;
            Mode = MoveMode.AStar;
            FlowTrips = FlowBuilds = 0;
        }

        /// <summary>이동 방식 비교용 (2026-12-29). IdleFlow = 할 일 없는 알바가 대기 위치로 갈 때만, ManagerFlow = 일하러 갈 때도 — 구역마다 처음 가는 알바(매니저)만 A*, 그가 깐 Flow를 나머지가 따라간다.</summary>
        public enum MoveMode { AStar, IdleFlow, ManagerFlow }

        public static MoveMode Mode { get; set; }

        /// <summary>Flow를 따라 출발한 수 · 깐 수 (측정용).</summary>
        public static int FlowTrips { get; private set; }
        public static int FlowBuilds { get; private set; }

        /// <summary>측정 전용 (`StaffMoveBench`): 알바 전원이 제자리에 선다. 길은 그대로라 풀면 이어서 간다.</summary>
        public static bool Frozen { get; set; }

        /// <summary>
        /// 격자를 돌려준다. 없으면 만든다 (첫 알바 · 첫 생성). 부지(SiteGrid)가 없거나 아직 열린 칸이 없으면 null —
        /// Game 씬은 시작 연출이 끝나야 칸이 열린다 (그 전에 만들면 격자 범위를 못 정해 깨졌다, 2026-11-26).
        /// </summary>
        internal static StaffNav Ensure(SiteGrid grid)
        {
            if (Shared == null && grid != null && grid.OpenedCells.Count > 0)
            {
                var go = new GameObject("StaffNav");
                go.SetActive(false); // Awake 전에 격자를 넘긴다
                Shared = go.AddComponent<StaffNav>();
                Shared.siteGrid = grid;
                Spawn.Inject(go); // 설정(database)
                go.SetActive(true);
            }
            return Shared;
        }

        void Awake()
        {
            site = Build();
            upper = BuildUpper();
            var grid = siteGrid;
            grid.OnUnlocked.Subscribe(id => Schedule(id)).AddTo(this);
            grid.OnMoved.Subscribe(_ => Schedule(null)).AddTo(this);
            Schedule(null); // 시작 직후 해금 팝 연출 중(크기 0)인 모듈은 장애물이 작게 잡힌다 → 연출이 끝난 뒤 한 번 더 전체
        }

        void OnDestroy()
        {
            if (Shared == this) Shared = null;
        }

        /// <summary>
        /// 점을 걸을 수 있는 가장 가까운 칸 가운데로 붙인다 (반경 `NavGridConfig.snapRadius`). 알바 생성 위치용 (예전 NavMesh.SamplePosition).
        /// </summary>
        /// <param name="radius">찾는 반경 (m). 0 = `snapRadius`.</param>
        internal bool TrySnap(Vector3 point, out Vector3 snapped, float radius = 0f)
        {
            snapped = point;
            var grid = GridFor(point).World.Grid;
            var cell = grid.WorldToCell(point);
            if (!grid.TryNearestWalkable(cell.x, cell.y, radius > 0f ? Mathf.CeilToInt(radius / database.NavGrid.CellSize) : database.NavGrid.SnapCells, out var index)) return false;
            var center = grid.CellCenter(index);
            snapped = new Vector3(center.x, capsuleMap != null ? capsuleMap.FloorY(point) : point.y, center.z);
            return true;
        }

        SiteNavGrid Build() => new(siteGrid, siteGrid.transform, database.Site.CellSize, database.NavGrid,
            capsuleMap is { } map ? cell => !map.IsUpperCell(cell) : null);

        /// <summary>캡슐 맵 2층 격자 (원본 R14). 캡슐 맵이 아니면 null.</summary>
        SiteNavGrid BuildUpper() => capsuleMap is { } map
            ? new SiteNavGrid(siteGrid, siteGrid.transform, database.Site.CellSize, database.NavGrid, map.IsUpperCell, map.UpperHeight)
            : null;

        /// <summary>점이 있는 층의 격자.</summary>
        SiteNavGrid GridFor(Vector3 point) => upper != null && capsuleMap.IsUpper(point) ? upper : site;

        void Update()
        {
            if (Frozen) return;
            crowd.Tick(Time.deltaTime);
            foreach (var id in crowd.Strayed) Walk(id, crowd.Position(id), crowd.FlowEnd(id)); // Flow 끝에서 자기 자리가 안 보임 → 남은 길만 A*
            if (legs.Count == 0) return;
            arrived.Clear();
            foreach (var pair in legs)
            {
                if (!riding.Contains(pair.Key) && !crowd.IsMoving(pair.Key)) arrived.Add(pair.Key);
            }
            foreach (var id in arrived) StartRide(id);
        }

        /// <summary>정거장에 닿음 → 엘리베이터로 다른 층 정거장 → 남은 목적지로 다시 길찾기.</summary>
        void StartRide(int id)
        {
            var map = capsuleMap;
            if (map == null || !bodies.TryGetValue(id, out var body) || body == null)
            {
                legs.Remove(id);
                return;
            }
            var up = !map.IsUpper(crowd.Position(id));
            riding.Add(id);
            crowd.SetPaused(id, true);
            map.Ride(body, up, () =>
            {
                riding.Remove(id);
                if (!bodies.ContainsKey(id)) return; // 타는 동안 놓아줌 (해고 등)
                crowd.Warp(id, map.StopOn(up));
                crowd.SetPaused(id, false);
                if (legs.Remove(id, out var leg)) SetPath(id, leg.to, leg.speed);
            });
        }

        internal int Register(Transform body, float speed)
        {
            var id = crowd.Add(body, speed);
            bodies[id] = body;
            return id;
        }

        internal void Release(int id)
        {
            bodies.Remove(id);
            legs.Remove(id);
            riding.Remove(id);
            crowd.Remove(id);
        }

        internal void Warp(int id, Vector3 position)
        {
            if (riding.Contains(id)) return; // 내리면서 제자리로 간다
            legs.Remove(id);
            crowd.Warp(id, position);
        }

        /// <summary>
        /// 벨트를 놓거나 철거했을 때 (ConveyorBelt, 2026-11-26 — 예전 NavMeshObstacle carving 대신): 경로 둘레 타일만 다시 굽고
        /// 그 방을 지나던 알바만 길을 다시 찾는다. 격자가 아직 없으면 할 것 없음 (만들 때 벨트까지 굽는다).
        /// </summary>
        public static void NotifyObstacleChanged(List<Vector3> points, float width)
        {
            if (Shared == null || points.Count == 0) return;
            var min = points[0];
            var max = points[0];
            foreach (var p in points)
            {
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            var config = Shared.database.NavGrid;
            var pad = width + config.AgentRadius + config.TileSize; // 키운 장애물이 이웃 타일까지 번진다
            if (Shared.upper != null) Shared.upper = Shared.BuildUpper(); // 2층은 3칸뿐 — 통째로
            var world = Shared.site.World;
            world.RebuildTiles(Rect.MinMaxRect(min.x - pad, min.z - pad, max.x + pad, max.z + pad));
            Shared.flows.Clear();
            foreach (var worker in Shared.staffWorkers) // R3-1: 주입받은 목록
            {
                if (worker.CrowdId >= 0 && Shared.crowd.IsMoving(worker.CrowdId) && Shared.crowd.PathTouchesRooms(worker.CrowdId, world.Grid, world.ChangedRooms)) worker.RefreshPath();
            }
        }
        internal void Nudge(int id, Vector3 offset)
        {
            if (!riding.Contains(id)) crowd.Nudge(id, offset);
        }

        internal void Stop(int id)
        {
            legs.Remove(id);
            if (!riding.Contains(id)) crowd.Stop(id);
        }

        internal void Pause(int id, bool paused)
        {
            if (!riding.Contains(id)) crowd.SetPaused(id, paused);
        }

        /// <summary>남은 길이. 엘리베이터를 거치는 중이면 아직 멀었다고 (도착 판정 안 되게).</summary>
        internal float Remaining(int id) => legs.ContainsKey(id) || riding.Contains(id) ? 999f : crowd.RemainingDistance(id);

        /// <summary>구역 zone 옆 자기 자리 to로: 깔린 Flow가 있으면 따라가고, 없으면(= 매니저) A*로 가면서 깐다. zone이 없거나 캡슐 맵이면 A*.</summary>
        internal bool SetPath(int id, Vector3 to, float speed, Component zone)
        {
            if (zone == null || upper != null) return SetPath(id, to, speed);
            var grid = site.World.Grid;
            var snap = database.NavGrid.SnapCells;
            if (flows.TryGetValue(zone, out var flow))
            {
                if (!crowd.SetFlow(id, flow, grid, to, snap)) return SetPath(id, to, speed);
                crowd.SetSpeed(id, speed * NavLanes.Pace(id, database.NavGrid.PaceSpread));
                FlowTrips++;
                return true;
            }
            if (!SetPath(id, to, speed)) return false;
            var cell = grid.WorldToCell(to);
            if (!grid.TryNearestWalkable(cell.x, cell.y, snap, out var goal)) return true;
            flow = new FlowField(grid);
            flow.Build(goal);
            flows[zone] = flow;
            FlowBuilds++;
            return true;
        }

        /// <summary>지금 위치 → to 길을 찾아 걷게 한다. 못 찾으면 멈추고 false. 캡슐 맵에서 층이 다르면 엘리베이터를 거친다.</summary>
        internal bool SetPath(int id, Vector3 to, float speed)
        {
            crowd.SetSpeed(id, speed * NavLanes.Pace(id, database.NavGrid.PaceSpread));
            if (riding.Contains(id))
            {
                legs[id] = (to, speed); // 내리면 이 목적지로
                return true;
            }
            legs.Remove(id);
            var from = crowd.Position(id);
            var map = capsuleMap;
            if (upper == null || map.IsUpper(from) == map.IsUpper(to)) return Walk(id, from, to);
            if (!Walk(id, from, map.StopOn(map.IsUpper(from)))) return false;
            legs[id] = (to, speed);
            return true;
        }

        bool Walk(int id, Vector3 from, Vector3 to)
        {
            var found = GridFor(from).World.Pathfinder.FindPath(from, to, database.NavGrid.SnapCells, waypoints) == PathStatus.Ok;
            if (!found)
            {
                crowd.Stop(id);
                return false;
            }
            NavLanes.Spread(GridFor(from).World.Grid, waypoints, NavLanes.Of(id), database.NavGrid.LaneOffset);
            if (capsuleMap is { } map)
            {
                var y = map.FloorY(from);
                for (var i = 0; i < waypoints.Count; i++) waypoints[i] = new Vector3(waypoints[i].x, y, waypoints[i].z);
            }
            crowd.SetPath(id, waypoints);
            return true;
        }

        /// <summary>해금 id(빈 칸 열기는 빈 문자열) · 재배치(null)를 모아 팝 연출이 끝난 뒤 한 번에 다시 굽는다.</summary>
        void Schedule(string unlockedId)
        {
            if (unlockedId == null) rebuildAll = true;
            else unlockedIds.Add(unlockedId);
            pending?.Kill();
            pending = DOVirtual.DelayedCall(database.Logistics.FacilityPopDuration + 0.05f, Rebuild, false).SetLink(gameObject);
        }

        void Rebuild()
        {
            pending = null;
            var grid = siteGrid;
            changedRooms.Clear();
            foreach (var cell in grid.OpenedCells)
            {
                if (site.RoomOf(cell) >= 0) continue;
                site = Build(); // 격자 범위 밖 칸이 열림 → 새로 굽는다 (방 수가 바뀜)
                Finish(true);
                return;
            }

            var world = site.World;
            if (rebuildAll)
            {
                world.RebuildAll();
                Finish(true);
                return;
            }
            foreach (var cell in grid.OpenedCells)
            {
                if (site.OpenCell != null && !site.OpenCell(cell)) continue; // 2층 칸은 1층 격자에서 닫아 둔다
                var room = site.RoomOf(cell);
                if (world.Grid.IsRoomOpen(room)) continue;
                world.SetRoomOpen(room, true);
                changedRooms.Add(room);
            }
            foreach (var id in unlockedIds)
            {
                var area = areas.Find(id);
                var room = area != null ? site.RoomAt(area.Root.position) : -1;
                if (room < 0 || changedRooms.Contains(room)) continue;
                world.RebuildRoom(room); // 열려 있던 칸에 모듈이 지어짐 (시작 순서) → 장애물 다시 칠하기
                changedRooms.Add(room);
            }
            Finish(false);
        }

        /// <summary>다시 구운 방을 지나던 A* 알바만 지금 목적지로 길을 다시 찾는다 (all = 전부).</summary>
        void Finish(bool all)
        {
            if (upper != null) upper = BuildUpper();
            flows.Clear();
            unlockedIds.Clear();
            rebuildAll = false;
            if (all) RescueTrapped();
            foreach (var worker in staffWorkers)
            {
                if (worker.CrowdId < 0 || !crowd.IsMoving(worker.CrowdId)) continue;
                if (all || crowd.PathTouchesRooms(worker.CrowdId, site.World.Grid, changedRooms)) worker.RefreshPath();
            }
        }

        /// <summary>
        /// 재배치로 벽 안에 갇힌 알바 꺼내기 (2026-12-03, 사용자): 알바 출입구(`StaffSpawnPoint`)에서 걸어서 닿는 칸을 칠하고,
        /// 거기 없는 알바는 가장 가까운 닿는 칸으로 순간 이동 → 지금 할 일로 다시 길을 찾는다.
        /// </summary>
        void RescueTrapped()
        {
            var spawn = StaffSpawnPoint.Current;
            if (spawn == null) return;
            var grid = site.World.Grid;
            var start = grid.WorldToCell(spawn.transform.position);
            if (!grid.TryNearestWalkable(start.x, start.y, database.NavGrid.SnapCells, out var seed)) return;

            var reached = Reachable(grid, seed);
            foreach (var worker in staffWorkers)
            {
                if (worker.CrowdId < 0 || riding.Contains(worker.CrowdId)) continue;
                var position = crowd.Position(worker.CrowdId);
                if (capsuleMap != null && capsuleMap.IsUpper(position)) continue; // 2층은 1층 격자로 못 잰다 (shortcut: 2층에 갇힌 알바는 안 꺼냄, 2층 재배치 생기면 층별로)
                var cell = grid.WorldToCell(position);
                // 선반 옆 작업 자리는 키운 장애물에 덮여 막힌 칸일 수 있다 → 길찾기처럼 붙인 칸으로 판단
                if (grid.TryNearestWalkable(cell.x, cell.y, database.NavGrid.SnapCells, out var snapped) && reached[snapped]) continue;
                var nearest = Nearest(grid, reached, cell);
                if (nearest < 0) continue;
                var center = grid.CellCenter(nearest);
                worker.Rescue(new Vector3(center.x, position.y, center.z));
            }
        }

        /// <summary>seed에서 4방향으로 걸어서 닿는 칸 (열린 방만).</summary>
        internal static bool[] Reachable(NavGrid grid, int seed)
        {
            var reached = new bool[grid.Width * grid.Height];
            var queue = new Queue<int>();
            reached[seed] = true;
            queue.Enqueue(seed);
            while (queue.Count > 0)
            {
                var index = queue.Dequeue();
                int x = index % grid.Width, z = index / grid.Width;
                Visit(x + 1, z);
                Visit(x - 1, z);
                Visit(x, z + 1);
                Visit(x, z - 1);
            }
            return reached;

            void Visit(int x, int z)
            {
                if (!grid.IsWalkable(x, z)) return;
                var index = grid.Index(x, z);
                if (reached[index] || !grid.IsRoomOpen(grid.RoomOfCell(index))) return;
                reached[index] = true;
                queue.Enqueue(index);
            }
        }

        /// <summary>cell에서 가장 가까운 닿는 칸 (고리를 넓혀 가며, 고리 안에선 직선 거리). 없으면 -1.</summary>
        internal static int Nearest(NavGrid grid, bool[] reached, Vector2Int cell)
        {
            var maxRadius = Mathf.Max(grid.Width, grid.Height);
            for (var r = 1; r <= maxRadius; r++)
            {
                int best = int.MaxValue, found = -1;
                for (var dz = -r; dz <= r; dz++)
                for (var dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                    int x = cell.x + dx, z = cell.y + dz;
                    if (!grid.InBounds(x, z) || !reached[grid.Index(x, z)]) continue;
                    var d = dx * dx + dz * dz;
                    if (d >= best) continue;
                    best = d;
                    found = grid.Index(x, z);
                }
                if (found >= 0) return found;
            }
            return -1;
        }

    }
}
