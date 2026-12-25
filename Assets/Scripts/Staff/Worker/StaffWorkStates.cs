using System.Collections.Generic;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>일하러 가는 중 (집기 · 내려놓기 · 분류 · 수리). 가는 중에 대상이 사라지면 예약을 풀고 다시 고른다 (GDD 10.4).</summary>
    sealed class WorkTripState : StaffState
    {
        static readonly Dictionary<ItemDefinition, int> ScratchPlan = new(); // PickBudget 계산용 (메인 스레드 · 재진입 없음)

        public override StaffWorker.Phase Phase => StaffWorker.Phase.Moving;

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            if (think && !StillValid(w))
            {
                w.Abort();
                w.Think();
            }
            else if (w.Arrived()) WorkState.Begin(w);
        }

        /// <summary>가는 중인 목표가 아직 유효한가. 존은 자기 예약을 더해서 보므로(OwnReservation) 풀지 않고 그대로 확인한다.</summary>
        static bool StillValid(StaffWorker w)
        {
            var job = w.job;
            if (job.Scanning) return job.ScanStation != null && job.ScanStation.isActiveAndEnabled && job.ScanStation is IScanStation scanZone && scanZone.StaffScanWanted && scanZone.HasScanRoom(w.interactor);
            var zone = job.Zone;
            if (zone == null || !zone.isActiveAndEnabled) return false;
            if (job.Repairing) return zone.Repair is { IsBroken: true } repair && (repair.Repairer == null || repair.Repairer == w.interactor);
            if (job.Dropping) return zone.CanReceiveAny(w.interactor);
            return StaffTargeting.IsRoleZone(w.Role, zone) && zone.HasCargoFor(w.interactor);
        }

        /// <summary>집으러 · 내려놓으러 간다. 집으러 가면 가져갈 만큼 예약한다 (GDD 7.5).</summary>
        internal static void Go(StaffWorker w, CargoZone target, bool drop)
        {
            w.ReleaseAll();
            var job = w.job;
            job.Zone = target;
            job.SetStand(target, w.targeting.ChooseStand(target));
            job.Dropping = drop;
            if (!drop && target is StorageZone sortZone && w.Role == StaffRole.Sort) // M58: 하차 팔레트 → 선반도 운반 알바
            {
                job.PickBudget = PickBudget(w.stack, sortZone.Storage); // 출발할 때 선반에 갈 상자만 (GDD 7.3)
                if (sortZone.Storage.Stored >= sortZone.Storage.Capacity * StaffWorker.OnFootFill) w.onFoot = true; // 많이 밀렸으면 기차를 기다리지 않고 직접 나른다 (원본 R15)
            }
            if (!drop) job.Reservation.Reserve(target, w.stack, w.siteWarehouse, w.orderService, w.interactor, w.workshop);
            Depart(w);
        }

        /// <summary>
        /// 분류 알바 (GDD 7.3): 분류할 상자가 있고 아무도 맡지 않은 가장 가까운 분류 작업대로 간다. 한 대 한 사람.
        /// </summary>
        internal static bool TryScan(StaffWorker w)
        {
            var best = w.targeting.NearestScanStation(); // 벨트 스캔 구역은 M32-2에서 삭제
            if (best == null) return false;
            w.ReleaseAll();
            w.job.ScanStation = best;
            w.job.SetStand(best, w.targeting.ChooseStand(best));
            w.job.Dropping = false;
            w.job.Scanning = true; // 화물 예약 없음
            Depart(w);
            return true;
        }

        /// <summary>신선 작업장 알바: 재료가 모인 작업대에 서서 만든다 — 분류와 같은 길(ScanStation · AllowScan)을 쓴다 (IdeaProposal 3.5).</summary>
        internal static bool TryStation(StaffWorker w, int minBatch)
        {
            var best = w.targeting.NearestStation(minBatch);
            if (best == null) return false;
            w.ReleaseAll();
            w.job.ScanStation = best;
            w.job.SetStand(best, w.targeting.ChooseStand(best));
            w.job.Dropping = false;
            w.job.Scanning = true;
            Depart(w);
            return true;
        }

        /// <summary>
        /// 터진 파레트 · 선반 고치기 (2026-12-10): 아무도 고치지 않고 다른 알바도 가지 않는 가장 가까운 고장의 둘레 존으로.
        /// 도착하면 존이 수리를 시작하고(StorageRepair.Tick), 고쳐지면 다음 일.
        /// </summary>
        internal static bool TryRepair(StaffWorker w)
        {
            var best = w.targeting.NearestRepair();
            if (best == null) return false;
            w.ReleaseAll();
            w.job.Zone = best;
            w.job.Repairing = true;
            w.job.SetStand(best, w.targeting.ChooseStand(best));
            w.job.Dropping = false;
            Depart(w);
            return true;
        }

        static void Depart(StaffWorker w)
        {
            w.mover.SetPath(w.OccupiedPosition);
            w.Enter(WorkTrip);
        }

        /// <summary>보관 알바가 이번에 집을 최대 수: 지금 선반에 갈 스캔된 상자 (적재 수까지).</summary>
        static int PickBudget(CarryStack stack, SharedStorage storage)
        {
            var room = stack.Capacity.CurrentValue - stack.Count.CurrentValue;
            var total = storage.PlanForShelves(room, ScratchPlan);
            return stack.Count.CurrentValue + Mathf.Min(room, total);
        }
    }

    /// <summary>존 안에서 일하는 중. 다 집었거나 · 다 내려놓았거나 · 할 일이 끊기거나 · 존에 못 들어가면 다음 일.</summary>
    sealed class WorkState : StaffState
    {
        const float RideWait = 30f; // 기차를 기다리는 시간 (초). 지나면 걸어서 나른다 `임시`

        public override StaffWorker.Phase Phase => StaffWorker.Phase.Working;

        internal static void Begin(StaffWorker w)
        {
            // 예약은 도착 뒤에도 유지한다 — 풀면 집기 전(InteractionDelay) 다른 알바가 가져가 둘 다 헛걸음했다 (2026-11-26). 집은 만큼 Tick에서 줄인다
            var job = w.job;
            var picking = !job.Dropping && !job.Scanning && !job.Repairing;
            w.interactor.AllowDrop = job.Dropping && !job.Scanning && !job.Repairing;
            w.interactor.AllowPick = picking;
            w.interactor.AllowScan = job.Scanning;
            w.interactor.Target = job.Target;
            if (picking) w.pickZone = job.Zone;
            job.WorkTime = 0f;
            job.IdleTime = 0f;
            job.LastCount = w.stack.Count.CurrentValue;
            w.Enter(Work);
        }

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            var job = w.job;
            var rules = w.rules;
            job.WorkTime += deltaTime;
            var late = job.WorkTime >= rules.InteractionDelay + StaffWorker.StuckTimeout && !w.RepathPending; // 재배치 팝 연출 중엔 존이 잠깐 안 잡힌다
            if (job.Scanning) // 스캔: 게이지는 분류 작업대가 채운다. 끝났거나 다른 사람이 스캔하면 다음 일
            {
                var scanZone = job.ScanStation as IScanStation;
                var stuckAtScan = late && w.interactor.CurrentZone != job.ScanStation;
                if (scanZone == null || stuckAtScan || !scanZone.StaffScanWanted || !scanZone.HasScanRoom(w.interactor)) Finish(w);
                return;
            }
            if (job.Repairing) // 수리: 존이 고친다. 고쳐졌거나 남이 고치거나 존에 못 들어가면 다음 일
            {
                var repair = job.Zone != null ? job.Zone.Repair : null;
                var stuckAtRepair = late && w.interactor.CurrentZone != job.Zone;
                if (repair == null || !repair.IsBroken || (repair.Repairer != null && repair.Repairer != w.interactor) || stuckAtRepair) Finish(w);
                return;
            }
            var count = w.stack.Count.CurrentValue;
            if (count != job.LastCount)
            {
                if (!job.Dropping) job.Reservation.Consume(w.stack, job.LastCount, count, w.siteWarehouse, w.orderService);
                else w.Commute.CountDropped(Mathf.Max(0, job.LastCount - count));
                if (job.Dropping && count == 0 && !w.interactor.PutsBack) // 한 번 옮기기 = 다 내려놓음 (M50-7). 되돌려 놓기는 빼고
                {
                    w.Stress.Add(w.riding ? rules.StressPerForkliftTrip : rules.StressPerTrip);
                    if (w.Commutes && w.Commute.TripDone()) w.SetOffDuty(true); // 체력이 다했다 → 대포로
                }
                job.LastCount = count;
                job.IdleTime = 0f;
            }
            else if (w.interactor.IsReady)
            {
                job.IdleTime += deltaTime;
            }

            if (job.Dropping && count > 0 && job.Zone is Rail.PlatformZone platform && w.interactor.CurrentZone == job.Zone) // 기차를 기다린다 (원본 R15)
            {
                if (w.targeting.MustUnload(platform)) w.interactor.PutsBack = true;
                if (job.IdleTime >= RideWait) w.onFoot = true; // 기차가 꽉 차 도는데 모두 여기서 기다리면 내려 줄 손이 없다
                if (w.onFoot || w.interactor.PutsBack || !platform.isActiveAndEnabled || !platform.CanReceiveAny(w.interactor)) Finish(w);
                return;
            }
            var done = job.Dropping ? count == 0 : w.stack.IsFull || (job.PickBudget >= 0 && count >= job.PickBudget);
            var stuck = late && w.interactor.CurrentZone != job.Zone;
            if (stuck) StaffWorker.EditorWarning($"[StaffWorker] {w.name}: 작업 지점 {w.OccupiedPosition}이 존 '{job.Zone.name}' 밖에 있습니다.", job.Zone);
            if (done || job.IdleTime >= rules.WorkIdleTimeout || stuck) Finish(w);
        }

        static void Finish(StaffWorker w)
        {
            w.ReleaseAll();
            w.Enter(Idle);
            w.ScatterNextThink(); // 다음 일을 곧 고른다
        }
    }
}
