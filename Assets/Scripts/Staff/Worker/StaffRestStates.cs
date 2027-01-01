using APC.Site;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 쉬러 가는 중 (M44-3): 빈 소파 자리를 잡고 → 가까운 재고 있는 간식에 들렀다가 → 자리로.
    /// 쉴 자리가 없으면 줄 서지 않고 느리게 계속 일한다 (`StaffWorker.Tired`, GDD 10.5).
    /// </summary>
    sealed class RestTripState : StaffState
    {
        public override StaffWorker.Phase Phase => StaffWorker.Phase.Moving;
        public override StaffState Released => WorkTrip;

        public override void Tick(StaffWorker w, float deltaTime, bool think)
        {
            if (w.Arrived()) RestState.Start(w);
        }

        /// <summary>지금 가서 쉴 자리가 있다.</summary>
        internal static bool HasSpot(StaffWorker w) => RestArea.Current(w.restAreas) is { } area && area.HasRoom(w);

        internal static void Begin(StaffWorker w)
        {
            if (w.state == Rest || w.state == RestTrip) return;
            var area = RestArea.Current(w.restAreas);
            var rest = w.rest;
            if (rest.Area != area)
            {
                w.ReleaseAll();
                rest.Area = area;
            }
            if (!area.Join(w, out var seat, out var spot)) return; // HasSpot을 본 뒤라 늘 자리가 있다
            rest.Seat = seat;
            rest.HasSeat = seat != null;
            rest.Spot = spot;
            rest.Snack = area.TakeSnack(spot, out rest.SnackRelief); // 고른 소파 자리에서 범위 안 자판기만 (M56-9)
            w.mover.SetPath(rest.Snack != null ? rest.Snack.position : spot);
            w.Enter(RestTrip);
        }
    }

    /// <summary>
    /// 쉬는 중 (M44): 간식 앞에서 `VendSeconds` → 잡은 소파 자리로 가서 회복 → 0이면 일하러.
    /// 간식을 꺼내는 · 자리로 걷는 동안도 회복한다 (2026-12-11 사용자).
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
            var cafe = w.placedObjects.CountPlaced(CenterMap.Cafe) > 0 ? 1f + w.database.Center.CafeRecover : 1f; // 카페 (GDD 10.5)
            w.Stress.Recover(rest.Area.RecoverPerSecond * cafe * deltaTime);
            if (w.Stress.Value <= 0f)
            {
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
