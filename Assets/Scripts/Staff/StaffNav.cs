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
        APC.Site.SiteGrid siteGrid; // R2-5: 만들 때 넘김 (Awake가 바로 씀)
        internal static StaffNav Shared { get; private set; }

        readonly NavCrowd crowd = new();
        readonly List<Vector3> waypoints = new();
        readonly List<string> unlockedIds = new();
        readonly List<int> changedRooms = new();
        SiteNavGrid site;
        Tween pending;
        bool rebuildAll;

        public SiteNavGrid Site => site;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Shared = null;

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
        internal bool TrySnap(Vector3 point, out Vector3 snapped)
        {
            snapped = point;
            var grid = site.World.Grid;
            var cell = grid.WorldToCell(point);
            if (!grid.TryNearestWalkable(cell.x, cell.y, database.NavGrid.SnapCells, out var index)) return false;
            var center = grid.CellCenter(index);
            snapped = new Vector3(center.x, point.y, center.z);
            return true;
        }

        SiteNavGrid Build() => new(siteGrid, siteGrid.transform, database.Site.CellSize, database.NavGrid);

        void Update() => crowd.Tick(Time.deltaTime);

        internal int Register(Transform body, float speed) => crowd.Add(body, speed);
        internal void Release(int id) => crowd.Remove(id);
        internal void Warp(int id, Vector3 position) => crowd.Warp(id, position);

        /// <summary>
        /// 벨트를 놓거나 철거했을 때 (ConveyorBelt, 2026-11-26 — 예전 NavMeshObstacle carving 대신): 경로 둘레 타일만 다시 굽고
        /// 그 방을 지나던 알바만 길을 다시 찾는다. 격자가 아직 없으면 할 것 없음 (만들 때 벨트까지 굽는다).
        /// </summary>
        internal static void NotifyObstacleChanged(List<Vector3> points, float width)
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
            var world = Shared.site.World;
            world.RebuildTiles(Rect.MinMaxRect(min.x - pad, min.z - pad, max.x + pad, max.z + pad));
            foreach (var worker in Shared.staffWorkers) // R3-1: 주입받은 목록
            {
                if (worker.CrowdId >= 0 && Shared.crowd.IsMoving(worker.CrowdId) && Shared.crowd.PathTouchesRooms(worker.CrowdId, world.Grid, world.ChangedRooms)) worker.RefreshPath();
            }
        }
        internal void Stop(int id) => crowd.Stop(id);
        internal void Pause(int id, bool paused) => crowd.SetPaused(id, paused);
        internal float Remaining(int id) => crowd.RemainingDistance(id);

        /// <summary>지금 위치 → to 길을 찾아 걷게 한다. 못 찾으면 멈추고 false.</summary>
        internal bool SetPath(int id, Vector3 to, float speed)
        {
            crowd.SetSpeed(id, speed);
            var found = site.World.Pathfinder.FindPath(crowd.Position(id), to, database.NavGrid.SnapCells, waypoints) == PathStatus.Ok;
            if (found) crowd.SetPath(id, waypoints);
            else crowd.Stop(id);
            return found;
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
                var room = site.RoomOf(cell);
                if (world.Grid.IsRoomOpen(room)) continue;
                world.SetRoomOpen(room, true);
                changedRooms.Add(room);
            }
            foreach (var id in unlockedIds)
            {
                var module = FindModule(grid, id);
                var room = module != null ? site.RoomAt(module.transform.position) : -1;
                if (room < 0 || changedRooms.Contains(room)) continue;
                world.RebuildRoom(room); // 열려 있던 칸에 모듈이 지어짐 (시작 순서) → 장애물 다시 칠하기
                changedRooms.Add(room);
            }
            Finish(false);
        }

        /// <summary>다시 구운 방을 지나던 A* 알바만 지금 목적지로 길을 다시 찾는다 (all = 전부).</summary>
        void Finish(bool all)
        {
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
                if (worker.CrowdId < 0) continue;
                var position = crowd.Position(worker.CrowdId);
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

        static SiteModule FindModule(SiteGrid grid, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var entry in grid.Entries)
            {
                if (entry.id == id) return entry.instance;
            }
            return null;
        }
    }
}
