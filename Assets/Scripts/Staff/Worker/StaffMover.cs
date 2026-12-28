using System.Collections.Generic;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 알바 1명의 A* 이동 (StaffNav 격자, R6-1 나눔). 이동 번호(crowdId) · 마지막 목적지 · 길찾기 실패를 든다.
    /// 길 요청 수 · 길 없음 수는 성능 측정용 (PerformanceHUD가 읽는다 — A* 전환 비교 기준, 2026-11-23).
    /// </summary>
    public sealed class StaffMover
    {
        public static int PathRequests { get; private set; }
        public static int NoPathCount { get; private set; }

        /// <summary>그중 대기 위치로 가는(목적 없는) 길 요청 수 (`StaffMoveBench`).</summary>
        public static int ParkRequests { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => PathRequests = NoPathCount = ParkRequests = 0;

        internal static void CountNoPath() => NoPathCount++;
        internal static void CountPark() => ParkRequests++;

        readonly StaffWorker owner;
        int crowdId = -1; // A* 이동 번호 (StaffNav). −1 = 아직 격자 없음

        internal StaffMover(StaffWorker owner) => this.owner = owner;

        /// <summary>이동 속도 (m/s, 스탯).</summary>
        internal float Speed { get; set; }

        /// <summary>A*: 마지막 길찾기 실패.</summary>
        internal bool PathFailed { get; private set; }

        /// <summary>마지막으로 가라고 한 곳.</summary>
        internal Vector3 Destination { get; private set; }

        internal int CrowdId => crowdId;
        internal bool OnNav => crowdId >= 0;
        internal float Remaining => StaffNav.Shared.Remaining(crowdId);

        /// <summary>켜질 때 격자에 등록 (첫 알바가 부지 A* 격자를 굽는다).</summary>
        internal void Register()
        {
            var nav = StaffNav.Ensure(owner.siteGrid);
            if (nav != null) crowdId = nav.Register(owner.transform, Speed);
        }

        internal void Release()
        {
            if (OnNav && StaffNav.Shared != null) StaffNav.Shared.Release(crowdId);
            crowdId = -1;
        }

        Component flowZone; // 이 목적지로 갈 때 따라갈 Flow의 구역 (없으면 A*)

        /// <summary>격자 · 자리가 바뀐 뒤 같은 목적지로 다시 길을 잡는다.</summary>
        internal bool Repath() => SetPath(Destination, flowZone);

        internal bool SetPath(Vector3 point, Component zone = null)
        {
            flowZone = zone;
            PathRequests++;
            around.Clear();
            Destination = point;
            if (!OnNav && StaffNav.Ensure(owner.siteGrid) is { } nav) crowdId = nav.Register(owner.transform, Speed); // 켜질 때 격자가 아직 없었으면 (열린 칸 없음) 지금 등록
            if (!OnNav) return PathFailed = false; // 격자가 아직 없음 — 다음 판단 때 다시
            PathFailed = !StaffNav.Shared.SetPath(crowdId, point, Speed, zone);
            return !PathFailed;
        }

        internal void Stop()
        {
            around.Clear();
            if (OnNav) StaffNav.Shared.Stop(crowdId);
        }

        readonly Queue<Vector3> around = new(); // 서 있는 기차 끝을 돌아가는 길목 — 다 지나면 원래 목적지로 (원본 R15)

        internal bool GoingAround => around.Count > 0;

        /// <summary>아직 레일을 건너기 전이다 — 기차 옆을 따라 걷는 중.</summary>
        internal bool BesideTrain => around.Count == 2;

        /// <summary>near(이쪽 길목) → far(건너편 길목) → 원래 목적지. 이쪽 길목까지 길이 없으면 원래 목적지로 다시.</summary>
        internal void GoAround(Vector3 near, Vector3 far)
        {
            if (!OnNav || !StaffNav.Shared.SetPath(crowdId, near, Speed))
            {
                Repath();
                return;
            }
            around.Enqueue(near);
            around.Enqueue(far);
        }

        /// <summary>목적지에 닿았나. 돌아가는 중이면 길목을 하나씩 지나 원래 목적지로 다시 길을 잡는다.</summary>
        internal bool Reached(float distance)
        {
            if (Remaining > distance) return false;
            if (around.Count == 0) return true;
            around.Dequeue();
            if (around.Count == 0 || !StaffNav.Shared.SetPath(crowdId, around.Peek(), Speed)) Repath();
            return false;
        }

        internal void Pause(bool paused)
        {
            if (OnNav) StaffNav.Shared.Pause(crowdId, paused);
        }

        /// <summary>순간 이동. 격자 위면 true (부르는 쪽이 길을 다시 잡는다), 아니면 몸만 옮기고 false.</summary>
        internal bool Warp(Vector3 position)
        {
            if (!OnNav)
            {
                owner.transform.position = position;
                return false;
            }
            StaffNav.Shared.Warp(crowdId, position);
            return true;
        }

        /// <summary>
        /// 그 점이 걸을 수 있는 바닥인가 (2026-11-26): A* 격자 칸 하나만 본다 — 장애물을 알바 반경만큼 키워 구워 두었으니
        /// 소품 검사까지 포함, 물리 · 네비 쿼리 없음. 닫힌 방 칸은 걸을 수 없다.
        /// </summary>
        internal bool TrySnapWalkable(Vector3 point, out Vector3 snapped)
        {
            snapped = point;
            if (!OnNav) return false;
            var grid = StaffNav.Shared.Site.World.Grid;
            var cell = grid.WorldToCell(point);
            return grid.IsWalkable(cell.x, cell.y) && !owner.OnTrack(point);
        }
    }
}
