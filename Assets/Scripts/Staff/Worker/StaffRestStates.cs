using APC.Site;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 휴게실로 가는 중 (M44-3, 규칙 1210): 정원(10)에 들어 빈 의자(없으면 방 안 바닥 자리)를 잡고 → 재고 있는 간식에 들렀다가 → 자리로.
    /// 소파 자리가 다 차면 휴게실 앞에서 화난 채 기다리다 `RestRunawaySeconds` 지나면 도망 (M50-10 · M53-3, 옛 10초 뒤 일하러 복귀 대체).
    /// 휴게실이 없으면 그 자리에서 기다린다.
    /// </summary>
    sealed class RestTripState : StaffState
    {
        public override StaffWorker.Phase Phase => StaffWorker.Phase.Moving;
        public override StaffState Released => WorkTrip;

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            if (w.Arrived()) RestState.Start(w);
        }

        /// <summary>지금 가서 쉴 자리가 있다 (새 물류센터는 없으면 줄 서지 않고 느리게 일한다, GDD 10.5).</summary>
        internal static bool HasSpot(StaffWorker w) => RestArea.Nearest(w.restAreas, w.restSeats, w.transform.position) is { } area && area.HasRoom(w);

        internal static void Begin(StaffWorker w)
        {
            if (w.state == Rest || w.state == RestTrip) return;
            var area = RestArea.Nearest(w.restAreas, w.restSeats, w.transform.position); // 쓸 수 있고 정원이 남은 곳 먼저
            if (area == null)
            {
                if (w.State != StaffWorker.Phase.Waiting) w.Hold();
                w.IdleBackoff();
                return;
            }
            var rest = w.rest;
            if (rest.Area != area)
            {
                w.ReleaseAll();
                rest.Area = area;
            }
            if (!area.Join(w, out var seat, out var spot)) // 소파 자리가 다 찼다 — 앞에서 기다리다 도망 (M53-3, 옛 정원 = 시간 안 셈)
            {
                RestQueueState.WaitAngry(w, area);
                return;
            }
            w.Stress.ClearBlocked(); // 자리 남 → 바로 쉼
            rest.Seat = seat;
            rest.Sofa = seat != null ? seat.GetComponentInParent<RestSeat>() : null;
            rest.HasSeat = seat != null;
            rest.Spot = spot;
            rest.Snack = area.TakeSnack(spot, out rest.SnackRelief); // 고른 소파 자리에서 범위 안 자판기만 (M56-9)
            w.mover.SetPath(rest.Snack != null ? rest.Snack.position : spot);
            w.Enter(RestTrip); // 줄 서 있었으면 줄에서 빠진다
        }
    }

    /// <summary>휴게실 앞 줄 자리로 가는 중 (자리가 나면 바로 간다). 도착하면 <see cref="QueueWaitingState"/>.</summary>
    sealed class RestQueueState : StaffState
    {
        public override StaffWorker.Phase Phase => StaffWorker.Phase.Moving;
        public override StaffState Released => WorkTrip;

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            if (think) w.Think(); // 자리가 났나
            if (w.state == this && w.Arrived()) w.Enter(QueueWaiting);
        }

        static bool Queueing(StaffWorker w) => w.state == RestQueue || w.state == QueueWaiting;

        // 못 쉼 (M50-10 쓰레기 가득 → M53-3 소파 자리가 다 참): 앞에서 화남 + 남은 시간(StressGauge), 다 지나면 도망 = 퇴사(명단에서 빠짐, 열쇠도 같이)
        internal static void WaitAngry(StaffWorker w, RestArea area)
        {
            w.Stress.MarkBlocked();
            if (w.Stress.RunawayRemaining <= 0f)
            {
                w.toasts.Show(APC.Core.ToastKind.Runaway, w.database.AlbaMessage("msg_runaway", $"{w.Number}번", w.database.AlbaMessage("msg_runaway_no_rest")), w.transform.position, $"{w.Number}번"); // M50-15
                w.ReleaseAll();
                w.Stress.ClearBlocked();
                w.Quit();
                return;
            }
            if (Queueing(w)) return; // 이미 줄이면 그대로
            w.mover.SetPath(area.QueuePosition(w.Number, w.transform.position));
            w.Enter(RestQueue);
        }
    }

    /// <summary>휴게실 앞 줄에 서서 기다리는 중 (판단마다 자리가 났나 본다).</summary>
    sealed class QueueWaitingState : StaffState
    {
        public override StaffWorker.Phase Phase => StaffWorker.Phase.Waiting;
        public override StaffState Released => Waiting;

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            if (think) w.Think();
        }
    }

    /// <summary>
    /// 쉬는 중 (M44): 간식 앞에서 `VendSeconds` → 잡은 의자 자리(없으면 방 안 바닥 자리)로 가서 회복(간식 속도, 간식이 없으면 의자 · 서기 속도) →
    /// 0이면 간식을 먹었을 때만 쓰레기 1개를 남기고 일하러. **바뀜 (2026-12-11 사용자)**: 휴게실에 도착한 순간부터(간식 꺼내는 · 자리로 걷는 동안도) 회복.
    /// </summary>
    sealed class RestState : StaffState
    {
        public override StaffWorker.Phase Phase => StaffWorker.Phase.Resting;

        internal static void Start(StaffWorker w)
        {
            var rest = w.rest;
            w.mover.Stop();
            rest.Vended = rest.Snack == null; // 간식이 없으면 바로 자리에
            rest.Seated = false;
            rest.VendTimer = rest.Area != null ? rest.Area.VendSeconds : 0f;
            if (!rest.Vended) w.transform.rotation = rest.Snack.rotation;
            w.Enter(Rest);
        }

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            var rest = w.rest;
            if (rest.Area == null || (rest.HasSeat && rest.Seat == null)) // 휴게실 · 의자가 치워졌으면 다시 찾는다
            {
                w.Abort();
                return;
            }
            // 소파 단계 배율(M50-8) × 그 소파 쓰레기 배율(M53-6) — 앉기 전에는 기본
            var center = w.fullMap.IsCenter();
            var cafe = center && w.placedObjects.CountPlaced(CenterMap.Cafe) > 0 ? 1f + w.database.Center.CafeRecover : 1f; // 카페 (GDD 10.5)
            w.Stress.Recover(rest.Area.RecoverRate(rest.Seated ? rest.Sofa : null) * cafe * deltaTime);
            if (w.Stress.Value <= 0f)
            {
                if (rest.Sofa != null && !center) rest.Area.DropTrash(rest.Sofa, rest.Seat); // 소파 1번 사용 = 그 소파 앞 쓰레기 1개 (M53-6)
                w.Abort();
                return;
            }
            if (!rest.Vended)
            {
                rest.VendTimer -= deltaTime;
                if (rest.VendTimer > 0f) return;
                rest.Vended = true;
                w.Stress.Recover(rest.SnackRelief); // 먹으면 바로 (M50-8)
                w.mover.SetPath(rest.Spot);
                return;
            }
            if (rest.Seated) return;
            // 도착 (Arrived()는 길이 없으면 Hold로 휴식을 풀어 버려 따로 잰다)
            if (w.mover.OnNav && !w.mover.PathFailed && w.mover.Remaining > StaffWorker.ArriveDistance) return;
            rest.Seated = true;
            w.mover.Stop();
            if (rest.HasSeat) w.transform.rotation = rest.Seat.rotation;
        }
    }
}
