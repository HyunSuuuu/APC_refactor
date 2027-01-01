using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 휴게 (M27-1 → M53-3, GDD 10.5): 부지(SiteGrid)에 하나. 어디에 놓였든 모든 소파 · 간식(`Registry&lt;RestSeat&gt;`)을 쓴다.
    /// 쉬는 곳 = 가장 가까운 빈 소파 자리, 간식 = 그 자리에서 `vendingRange` 안 가장 가까운 재고 있는 것 (먹으면 스트레스가 바로 준다).
    /// </summary>
    public sealed class RestArea : MonoBehaviour
    {
        APC.Core.Registration<RestArea> registration; // 켜진 동안 Registry<RestArea>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<RestArea> registry) => registration.Bind(registry, this);
        readonly Dictionary<Transform, StaffWorker> taken = new();

        [SerializeField, Min(0f), Tooltip("간식을 꺼내는 시간 (초) `임시`")] float vendSeconds = 1.5f;
        [SerializeField, Min(0f), Tooltip("고른 소파(테이블) 자리에서 이 거리 안 자판기만 들러 마심 (m, M56-9 레벨디자인 v2 `임시` 6)")] float vendingRange = 6f;
        [SerializeField, Min(0.01f), Tooltip("기본 회복 — 소파에서 초당 줄어드는 스트레스 (2026-12-11 사용자 `임시`)")] float standRecoverPerSecond = 3f;

        /// <summary>부지의 휴게 (하나, 없으면 null).</summary>
        public static RestArea Current(Core.Registry<RestArea> areas) => areas != null && areas.Count > 0 ? areas[0] : null;

        public float VendSeconds => vendSeconds;

        /// <summary>소파에서 초당 줄어드는 스트레스.</summary>
        public float RecoverPerSecond => standRecoverPerSecond;

        void OnEnable() => registration.Enable(this);

        void OnDisable()
        {
            registration.Disable(this);
            taken.Clear();
        }

        [Inject] Core.Registry<RestSeat> restSeats; // R3-1 (옛 정적 RestSeat.All)
        static readonly Core.Registry<RestSeat> NoSeats = new();
        Core.Registry<RestSeat> Seats => restSeats ?? NoSeats; // 부지 어디든 (M53-3)

        // 의자 자리가 비었다 (다른 알바가 안 잡음). worker가 이미 잡은 자리면 true
        bool Free(Transform point, StaffWorker worker)
            => point != null && (!taken.TryGetValue(point, out var who) || who == null || who == worker);

        // 빈 소파 자리가 있다 (worker가 이미 잡았으면 true) — M53-3: 정원 대신 소파 자리
        internal bool HasRoom(StaffWorker worker)
        {
            foreach (var each in Seats)
            {
                if (each.Vending) continue;
                foreach (var point in each.Points) if (Free(point, worker)) return true;
            }
            return false;
        }

        /// <summary>
        /// 가장 가까운 빈 소파 자리를 잡는다 (이미 잡은 자리면 그대로). 다 찼으면 false.
        /// </summary>
        public bool Join(StaffWorker worker, out Transform seat, out Vector3 spot)
        {
            seat = null;
            spot = transform.position;
            var from = worker != null ? worker.transform.position : transform.position;
            var best = float.MaxValue;
            foreach (var each in Seats)
            {
                if (each.Vending) continue;
                foreach (var point in each.Points)
                {
                    if (!Free(point, worker)) continue;
                    var d = taken.TryGetValue(point, out var who) && who == worker ? -1f : (point.position - from).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    seat = point;
                }
            }
            if (seat == null) return false;
            ReleaseSeat(worker); // 다른 자리를 잡았던 것은 푼다
            taken[seat] = worker;
            spot = seat.position;
            return true;
        }

        /// <summary>
        /// 고른 소파 자리(sofa)에서 `vendingRange` 안 가장 가까운 재고 있는 자판기에서 1개를 꺼낸다 (M56-9, 옛 M53-3 거리 상관없이 가장 가까운 것) → 서는 자리 · 먹으면 바로 줄어드는 양(M50-8).
        /// 범위 안에 없거나 다 비었으면 null (간식 없이 쉼, M44-4).
        /// </summary>
        public Transform TakeSnack(Vector3 sofa, out float relief)
        {
            relief = 0f;
            RestSeat pick = null;
            var from = sofa;
            var best = vendingRange * vendingRange;
            foreach (var seat in Seats)
            {
                if (!seat.Vending || seat.Stock <= 0 || seat.Points.Length == 0 || seat.Points[0] == null) continue;
                var d = (seat.Points[0].position - from).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                pick = seat;
            }
            if (pick == null || !pick.TakeOne()) return null;
            relief = pick.SnackRelief;
            return pick.Points[0];
        }

        public void ReleaseSeat(StaffWorker worker)
        {
            Transform mine = null;
            foreach (var pair in taken)
            {
                if (pair.Value == worker) mine = pair.Key;
            }
            if (mine != null) taken.Remove(mine);
        }
    }
}
