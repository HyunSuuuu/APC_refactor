using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 휴게실 (M27-1, 콘텐츠 기획 엑셀): 스트레스가 가득 찬 알바가 와서 쉬는 곳. 휴게실 모듈(`Module_Rest`) 안에 있다.
    /// **M31-2 3단계 (2026-11-30)**: 자리 · 쓰레기통은 따로 놓는 오브젝트 — 같은 모듈 안의 `RestSeat`(소파 자리 2 · 자판기 자리 1) · `TrashBinZone`을 그때그때 모은다.
    /// **M44 (2026-12-10, 규칙 1210)**: 쉬는 알바 = 빈 의자 자리를 먼저 잡고 → 간식(자판기 · 간식 바구니 중 재고 있는 것 무작위)을 하나 꺼낸 뒤 → 자리에 앉아 회복 →
    /// 다 쉬면 **그 자리에** 쓰레기(`RestTrash`, 간식을 먹었을 때만). 쓰레기가 놓인 자리는 못 쓴다 → 최대 = 의자 자리 수, 모두 차면 휴게실 못 씀 (`Usable`).
    /// 자리가 없으면 줄 자리에서 기다리다 일하러 돌아간다 (StaffWorker). 플레이어가 지나가며 주워 쓰레기통(`TrashBinZone`, 용량 무제한)에 버린다.
    /// 휴게실이 하나라도 켜져 있어야 스트레스가 오른다 (`AnyOpen`).
    /// **M49 (2026-12-11 사용자)**: 위 '그 자리에 쓰레기'를 대체 — 쓰레기는 `trashChance` 확률로 **휴게실 바닥 무작위 자리**에(의자를 막지 않음), 최대 `TrashCapacity` 50.
    /// 50이면 못 씀 + 쉬던 알바 모두 일하러 (StaffWorker.RestBlocked). 상태 = 초록 · 노랑(30~) · 빨강(50) — 쓰레기통 아이콘(TrashBinZone) · 화면 밖이면 캡슐 토스트(RestTrashToast).
    /// **정원 (2026-12-11 사용자)**: 한 휴게실에 쉬는 알바 최대 `capacity`(10) — 의자 수가 아니라 정원으로 받는다. 빈 의자가 있으면 앉고, 없으면 방 안 바닥 자리에 서서
    /// 쉰다(소파에 안 앉아도 휴게실에 있으면 회복, 속도 `standRecoverPerSecond`). 정원 · 쓰레기 최대는 인스펙터에서 바꾼다.
    /// **M53-3 (2026-12-15 사용자, GDD 10)**: 휴게실 방 삭제 — 이 컴포넌트는 부지(SiteGrid)에 **하나만** 두고, 어디에 놓였든 모든 소파 · 간식(`Registry<RestSeat>`)을 쓴다.
    /// 쉬는 곳 = 가장 가까운 빈 소파 자리뿐(서서 쉬기 · 정원 삭제), 간식 = 가장 가까운 재고 있는 것, 자리가 다 차면 소파 앞에서 기다리다 도망(StaffWorker).
    /// 소파가 없으면 스트레스가 오르지 않는다(`AnyOpen`). 위의 방 · 정원 · 바닥 쓰레기 설명은 옛 기록.
    /// **M53-6 (GDD 10)**: 쓰레기 = 소파 1번 사용마다 **그 소파 앞** 1개(최대 `trashPerSofa` 5), 그 소파 회복 1개당 −10%(최저 50%). 막지는 않음.
    /// 플레이어만 지나가며 주워 쓰레기통에 버린다. M49 휴게실 쓰레기 최대 · 상태 아이콘 · 토스트 · 쓰레기통 강화는 삭제.
    /// </summary>
    public sealed class RestArea : MonoBehaviour
    {
        APC.Core.Registration<RestArea> registration; // 켜진 동안 Registry<RestArea>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<RestArea> registry) => registration.Bind(registry, this);
        readonly Dictionary<Transform, StaffWorker> taken = new();

        [SerializeField, Tooltip("소파 앞 쓰레기 모델 (Prop/Trash)")] GameObject trashModel;
        [SerializeField, Min(0.1f), Tooltip("쓰레기 크기 배율 (모델이 0.2m라 작음) `임시`")] float trashScale = 5f;
        [SerializeField, Min(0f), Tooltip("간식을 꺼내는 시간 (초) `임시`")] float vendSeconds = 1.5f;
        [SerializeField, Min(0f), Tooltip("고른 소파(테이블) 자리에서 이 거리 안 자판기만 들러 마심 (m, M56-9 레벨디자인 v2 `임시` 6)")] float vendingRange = 6f;
        [SerializeField, Min(0.01f), Tooltip("기본 회복 — 소파에서 초당 줄어드는 스트레스 (2026-12-11 사용자 `임시`)")] float standRecoverPerSecond = 3f;

        [Header("소파 쓰레기 (M53-6, GDD 10)")]
        [SerializeField, Min(1), Tooltip("소파 하나 앞 쓰레기 최대 `임시`")] int trashPerSofa = 5;
        [SerializeField, Range(0f, 1f), Tooltip("쓰레기 1개마다 그 소파 회복 감소 (0.1 = −10%) `임시`")] float trashPenalty = 0.1f;
        [SerializeField, Range(0f, 1f), Tooltip("쓰레기가 많아도 이 배율 아래로는 안 내려감 (0.5 = 50%) `임시`")] float trashFloor = 0.5f;
        [SerializeField, Min(0f), Tooltip("쓰레기가 놓이는 곳 = 소파 자리 앞(앉는 방향) 거리 (m) `임시`")] float trashForward = 0.9f;


        /// <summary>쉴 소파가 하나라도 있다 (없으면 스트레스가 오르지 않음, M27-2 → M53-3 소파 기준).</summary>
        public static bool AnyOpen(Core.Registry<RestArea> areas, Core.Registry<RestSeat> seats) // R3-1: 목록을 인자로
        {
            if (areas == null || areas.Count == 0 || seats == null) return false;
            foreach (var seat in seats) if (!seat.Vending) return true;
            return false;
        }

        /// <summary>부지의 휴게 (하나, 없으면 null) — 디버그.</summary>
        public static RestArea Current(Core.Registry<RestArea> areas) => areas != null && areas.Count > 0 ? areas[0] : null;

        public float VendSeconds => vendSeconds;
        public int TrashPerSofa => trashPerSofa;

        void OnEnable() => registration.Enable(this);

        void OnDisable()
        {
            registration.Disable(this);
            taken.Clear();
        }

        [Inject] Core.Registry<RestSeat> restSeats; // R3-1 (옛 정적 RestSeat.All)
        [Inject] RestTrashCarry trashCarry; // 옛 RestTrash 정적 (남김 다시 고치기)
        static readonly Core.Registry<RestSeat> NoSeats = new();
        Core.Registry<RestSeat> Seats => restSeats ?? NoSeats; // 부지 어디든 (M53-3)

        /// <summary>다 쉰 알바가 앉았던 소파 앞에 쓰레기 1개 (M53-6, 소파마다 최대 `trashPerSofa`). 가득이면 안 늘어남.</summary>
        public void DropTrash(RestSeat sofa, Transform point)
        {
            if (trashModel == null || sofa == null || sofa.Vending || sofa.TrashCount >= trashPerSofa) return;
            var at = point != null ? point : sofa.transform;
            var forward = at.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            // 같은 소파 쓰레기끼리 덜 겹치게 옆으로 조금씩
            var side = (sofa.TrashCount % 3 - 1) * 0.45f + Random.Range(-0.1f, 0.1f);
            var position = at.position + forward * (trashForward + Random.Range(-0.1f, 0.1f)) + right * side;
            position.y = sofa.transform.position.y;
            sofa.AddTrash(trashCarry.Spawn(sofa.transform, trashModel, position, trashScale));
        }

        /// <summary>디버그: 모든 소파 앞 쓰레기를 count개까지 (최대 `trashPerSofa`).</summary>
        public void DebugFillTrash(int count)
        {
            count = Mathf.Min(count, trashPerSofa);
            foreach (var seat in Seats)
            {
                if (seat.Vending || seat.Points.Length == 0) continue;
                for (var guard = trashPerSofa; seat.TrashCount < count && guard > 0; guard--) DropTrash(seat, seat.Points[0]);
            }
        }

        /// <summary>그 소파의 쓰레기 배율 — 1개당 −`trashPenalty`, 최저 `trashFloor` (M53-6).</summary>
        public float TrashMultiplier(RestSeat sofa) => sofa == null ? 1f : Mathf.Max(trashFloor, 1f - trashPenalty * sofa.TrashCount);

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

        /// <summary>가장 가까운 휴게 — 빈 소파 자리가 있는 곳 먼저 (부지에 하나라 사실상 그것). 소파가 없으면 null.</summary>
        public static RestArea Nearest(Core.Registry<RestArea> areas, Core.Registry<RestSeat> seats, Vector3 from) // R3-1: 목록을 인자로
        {
            if (!AnyOpen(areas, seats)) return null; // 소파가 없으면 쉴 곳 없음 (M53-3)
            RestArea best = null;
            var bestDistance = float.MaxValue;
            var bestRank = -1;
            foreach (var area in areas)
            {
                var rank = area.HasRoom(null) ? 1 : 0;
                if (rank < bestRank) continue;
                var distance = (area.transform.position - from).sqrMagnitude;
                if (rank == bestRank && distance >= bestDistance) continue;
                best = area;
                bestDistance = distance;
                bestRank = rank;
            }
            return best;
        }

        /// <summary>
        /// 정원에 든다 (2026-12-11 사용자): 빈 의자 자리가 있으면 잡아 seat로(이미 잡은 자리면 그대로), 없으면 seat = null · 방 안 바닥 자리 spot에 선다.
        /// 정원이 찼거나 쓰레기가 가득이면 false.
        /// </summary>
        public bool Join(StaffWorker worker, out Transform seat, out Vector3 spot)
        {
            seat = null;
            spot = transform.position;
            // M53-3: 가장 가까운 빈 소파 자리만 (서서 쉬기 삭제). 이미 잡은 자리가 있으면 그대로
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

        /// <summary>초당 회복 = `standRecoverPerSecond` × 소파 단계 배율(M50-8: 1.0 · 1.2 · 1.4) × 그 소파 쓰레기 배율(M53-6). 간식은 먹을 때 바로 줄어 따로.</summary>
        public float RecoverRate(RestSeat sofa) => standRecoverPerSecond * (sofa != null ? sofa.SofaMultiplier * TrashMultiplier(sofa) : 1f);

        /// <summary>줄 서는 자리 = from에서 가장 가까운 소파 자리 앞 (M53-3, 옛 자판기 · 줄마다 조금씩 비켜 섬). 자리가 없으면 이 오브젝트 자리.</summary>
        public Vector3 QueuePosition(int number, Vector3 from)
        {
            Transform nearest = null;
            var bestDistance = float.MaxValue;
            foreach (var seat in Seats)
            {
                if (seat.Vending) continue;
                foreach (var point in seat.Points)
                {
                    if (point == null) continue;
                    var distance = (point.position - from).sqrMagnitude;
                    if (distance >= bestDistance) continue;
                    nearest = point;
                    bestDistance = distance;
                }
            }
            if (nearest == null) return transform.position;
            // 줄은 소파 자리 앞(앉는 방향) 쪽으로 (M53-3 — 방이 없어 옛 '휴게실 가운데 쪽'은 뜻이 없음)
            var forward = nearest.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            return nearest.position + forward * (1.2f + 0.7f * (number / 4)) + right * (0.7f * (number % 4 - 1.5f));
        }
    }
}
