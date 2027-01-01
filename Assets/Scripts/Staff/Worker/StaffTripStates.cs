using System.Collections.Generic;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 할 일이 없어 대기 위치로 가는 중 (2026-11-19). 가는 중에도 일이 생기면 바로 간다. 마땅한 곳이 없으면 그 자리에서 멈춘다.
    /// </summary>
    sealed class ParkTripState : StaffState
    {
        const float RetryDelay = 1f;

        public override StaffWorker.Phase Phase => StaffWorker.Phase.Moving;
        public override StaffState Released => WorkTrip;

        internal static void Begin(StaffWorker w)
        {
            var wait = w.wait;
            // 임시 1초: 대기 위치 찾기 실패 뒤엔 잠깐 다시 찾지 않는다 — 붐비면 후보 81곳을 0.25초마다 다 봐서 알바 100명 = 프레임당 30ms (2026-11-25). 일 찾기(Find)는 그대로
            if (Time.time < wait.RetryAt)
            {
                w.Hold();
                return;
            }
            w.ReleaseAll();
            // 막 생성된 프레임 등 아직 격자에 없으면 길을 못 잡는다 → 그 자리에서 기다렸다가 다음 판단 때 다시
            if (!w.mover.OnNav || !wait.TryChoose(out var point) || !w.mover.SetPath(point, StaffNav.Mode == StaffNav.MoveMode.AStar ? null : wait.Zone))
            {
                wait.Unreachable = w.mover.PathFailed ? wait.Zone : null;
                w.Hold();
                wait.RetryAt = Time.time + RetryDelay;
                return;
            }
            StaffMover.CountPark();
            wait.Unreachable = null;
            wait.Point = point;
            wait.Has = true;
            w.job.Dropping = false;
            w.Enter(ParkTrip);
        }

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            if (think) w.Think(); // 기다리러 가는 중에도 일이 생기면 바로 간다
            if (w.state != this || !w.Arrived()) return;
            // 길이 중간에 끊겨(부분 경로) 대기 위치에 못 갔어도 존을 막지 않는 곳이면 거기서 기다린다 —
            // 예전엔 멈췄다가 다시 골라 또 걸어가서, 할 일 없는 알바가 돌아다니는 것처럼 보였다 (2026-11-26)
            var fellShort = StaffTargeting.FlatDistance(w.transform.position, w.wait.Point) > w.rules.WaitSpacing;
            if (fellShort && StaffTargeting.NearAnyZone(w.interactionZones, w.transform.position))
            {
                w.Hold();
                w.wait.RetryAt = Time.time + RetryDelay; // 바로 다시 고르지 않는다
                return;
            }
            if (fellShort) w.wait.Point = w.transform.position;
            w.Enter(Parked);
            w.wait.BeginVisit();
        }
    }

    /// <summary>측정 전용 (`StaffMoveBench` walk 장면): 일하지 않고 목적지를 바꿔 가며 쉬지 않고 걷는다.</summary>
    sealed class RoamState : StaffState
    {
        internal static List<Vector3> Targets;
        internal static List<Component> Zones; // 없으면 늘 A*

        public override StaffWorker.Phase Phase => StaffWorker.Phase.Moving;

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            if (!w.mover.OnNav || !w.mover.PathFailed && !w.mover.Reached(StaffWorker.ArriveDistance)) return;
            var i = Random.Range(0, Targets.Count);
            w.mover.SetPath(Targets[i], Zones != null && StaffNav.Mode == StaffNav.MoveMode.ManagerFlow ? Zones[i] : null);
        }
    }

    /// <summary>해고 후 빈손: 생성 지점으로 걸어가 사라진다. 임시 알바는 대포로 걸어가 올라탄다.</summary>
    sealed class LeaveTripState : StaffState
    {
        const float GiveUp = 30f; // `임시`
        const float CommuteGiveUp = 60f; // 10 × 10칸 끝에서 가운데 대포까지 `임시`
        const float CannonReach = 3.2f;  // 대포 가운데에서 올라타는 자리까지 (m)

        public override StaffWorker.Phase Phase => StaffWorker.Phase.Moving;

        internal static void Begin(StaffWorker w)
        {
            w.ReleaseAll();
            w.leaving = true;
            w.leaveStartedAt = Time.time;
            if (w.Commute.Temp) // 온 쪽에서 올라탄다 — 한 자리에 몰리지 않게
            {
                var foot = w.cannonShow.Foot;
                var side = w.transform.position - foot;
                side.y = 0f;
                w.mover.SetPath(StaffNav.Ground(w.siteGrid, foot + side.normalized * CannonReach));
            }
            else
            {
                w.cannonShow.SayGoodbye(w);
                var spawn = StaffSpawnPoint.Current;
                w.mover.SetPath(spawn != null ? spawn.transform.position : w.transform.position);
            }
            w.Enter(LeaveTrip);
        }

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            // 출구까지 길이 없거나(벽에 갇힘) 너무 오래 걸리면 그 자리에서 사라진다 — 길 없음 → Hold → 다시 Leave를 끝없이 돌았다 (2026-12-02)
            var giveUp = w.mover.PathFailed || !w.mover.OnNav || Time.time - w.leaveStartedAt > (w.Commute.Temp ? CommuteGiveUp : GiveUp);
            if (!giveUp && !w.Arrived()) return;
            if (!giveUp && w.Commute.Temp)
            {
                w.leaving = false;
                w.Enter(Idle);
                w.Commute.Board();
            }
            else w.Vanish();
        }
    }
}
