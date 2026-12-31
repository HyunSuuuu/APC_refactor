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

    /// <summary>해고 · 퇴근 후 빈손: 생성 지점(인사 책상 앞)으로 걸어가 사라진다 (퇴근이면 꺼 둔다).</summary>
    sealed class LeaveTripState : StaffState
    {
        const float GiveUp = 30f; // `임시`
        const float CommuteGiveUp = 60f; // 성 맵: 10 × 10칸 끝에서 가운데 대포까지 `임시`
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
                w.mover.SetPath(ShowWalker.Ground(w.siteGrid, foot + side.normalized * CannonReach));
            }
            else
            {
                if (w.Fired && w.cannonShow != null && w.cannonShow.Running) w.cannonShow.SayGoodbye(w);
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
            else w.Vanish(); // 해고면 지우고, 퇴근(M26-2)이면 다음 근무 파트까지 꺼 둔다
        }
    }

    /// <summary>
    /// 지게차 구역으로 가는 중 (2026-12-10 사용자, 기획 `알바 규칙 1210` · GDD 7.8): 열쇠를 받으면 걸어가 타고,
    /// 열쇠를 잃거나(다른 직무 · 빼기) 쉬러 · 퇴근 · 해고면 든 상자를 배달한 뒤 구역에 세우고 내린다.
    /// </summary>
    sealed class YardTripState : StaffState
    {
        public override StaffWorker.Phase Phase => StaffWorker.Phase.Moving;
        public override StaffState Released => WorkTrip;

        /// <summary>지게차에 대해 할 일: 열쇠가 있는데 안 탔으면 타러, 탔는데 열쇠가 없거나 쉬러 · 퇴근 · 해고면 세우러 (빈손일 때만).</summary>
        internal static bool NeedsYard(StaffWorker w) => w.stack.Count.CurrentValue == 0
            && (w.riding ? !w.HasKey || w.Fired || w.OffDuty || w.Stress.Full
                         : w.HasKey && !w.Fired && !w.OffDuty && !w.Stress.Full);

        /// <summary>지게차 구역으로 간다: 타고 있으면 빈 주차 자리에 세우러, 아니면 서 있는 지게차를 타러. 구역이 없으면 그 자리에서 바로.</summary>
        internal static void Begin(StaffWorker w)
        {
            w.ReleaseAll();
            if (!w.forkliftYards.TryGetSpot(!w.riding, w.transform.position, out var spot) || !w.mover.SetPath(spot.position))
            {
                Arrive(w);
                return;
            }
            w.Enter(YardTrip);
        }

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            if (w.mover.PathFailed || !w.mover.OnNav || w.mover.Remaining <= StaffWorker.ArriveDistance) Arrive(w);
        }

        static void Arrive(StaffWorker w)
        {
            w.mover.Stop();
            w.Enter(Idle);
            w.ScatterNextThink();
            if (w.riding)
            {
                w.riding = false; // 세움 — 구역에 지게차가 하나 더 선다
                w.ApplyRide();
                return;
            }
            if (w.forkliftYards.FreeCount <= 0) // 옛 운전자가 아직 세우러 오는 중 — 구역 앞에서 기다린다 (Q12)
            {
                w.waitingAtYard = true; // 말풍선은 구역 앞에 선 뒤부터 (2026-12-10 사용자)
                w.Hold();
                w.IdleBackoff();
                return;
            }
            var spot = w.forkliftYards.ClaimForBoard(w.transform.position); // 가장 가까이 서 있는 지게차 (2026-12-10 사용자 — 옛: 늘 마지막 자리)
            if (spot != null)
            {
                w.Warp(spot.position);
                w.transform.rotation = spot.rotation;
            }
            w.riding = true;
            w.ApplyRide();
        }

        /// <summary>지게차 대기 말풍선 (Q12): 열쇠가 있고 안 탔는데 구역에 서 있는 지게차가 없어 구역 앞에서 기다릴 때 (쉬러 · 퇴근 · 끌기 중은 빼고).</summary>
        internal static void UpdateWaitBubble(StaffWorker w)
        {
            var yards = w.forkliftYards;
            var wait = !w.riding && !w.Dragged && w.HasKey && !w.Fired && !w.OffDuty && !w.Stress.Full && w.state != Rest
                       && yards.Open && yards.FreeCount <= 0;
            if (!wait) w.waitingAtYard = false;
            wait &= w.waitingAtYard;
            if (wait && w.waitBubble == null && w.gameManager != null) w.waitBubble = ForkliftWaitBubble.Create(w.transform, w.database.Logistics);
            if (w.waitBubble != null) w.waitBubble.Show(wait);
        }
    }
}
