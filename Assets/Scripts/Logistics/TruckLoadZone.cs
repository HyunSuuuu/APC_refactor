using APC.Interaction;
using UnityEngine;

namespace APC.Logistics
{
    /// <summary>
    /// 출고 트럭 뒷문 앞 상차 존 (GDD 7.5). 선반에서 꺼낸 화물(D는 지게차가 D 선반에서 바로, M31-8) · 중간 공간 화물 중
    /// **정차한 트럭 주문에 남은 품목만**, 남은 수량만큼 받는다. 받기만 하고 주지는 않는다.
    /// 옛 (M11-8): 지게차가 트럭에서 꺼낸 D를 랙이 비면 바로 상차 — D 전용 하차 트럭이 없어져 삭제.
    /// </summary>
    public sealed class TruckLoadZone : CargoZone
    {
        [SerializeField] OutboundBay bay;

        public OutboundBay Bay => bay;

        /// <summary>이 트럭이 그 품목을 앞으로 받을 수 (성 맵 상차 알바는 적게 남은 트럭부터 채운다).</summary>
        internal int RemainingFor(Data.ItemDefinition item) => bay.DockedTruck != null ? bay.DockedTruck.Order.GetRemaining(item) : 0;

        protected override bool CanReceive(Cargo cargo, Interactor who)
        {
            var truck = bay.DockedTruck;
            return truck != null
                   && (cargo.Origin == CargoOrigin.Shelf
                       || (cargo.Origin == CargoOrigin.Unscanned && fullMap == null && !who.RestrictToTarget)) // 플레이어는 분류를 건너뛰고 하차 상자를 바로 (M45-2)
                   && cargo.State == CargoState.Normal
                   && truck.Order.GetRemaining(cargo.Item) > 0;
        }

        protected override void Receive(Cargo cargo, Interactor who) => bay.DockedTruck.Receive(cargo, who.TheftChance > 0f && Random.value < who.TheftChance ? 0.5f : 0f); // 도벽: 값의 절반을 슬쩍 (IdeaProposal 4.4)

        protected override bool ReadyToReceive => bay.DockedTruck == null || bay.DockedTruck.ReadyToLoad;

        /// <summary>
        /// 하나도 못 실었을 때 (플레이어만): '넣을 수 없음' 표시. 트럭은 선반에서 꺼낸 상자 · 플레이어가 하차 칸에서 바로 가져온 상자 · 중간 공간 상자 중 주문에 남은 것만 받는다 —
        /// 분류대에서 집은 상자는 선반에 먼저 올려야 한다 (2026-12-02, 조용히 안 받아 상차가 안 되는 것처럼 보였다).
        /// </summary>
        protected override void OnNothingDropped(Interactor who) => NoticeCannotDrop(who, transform.position + Vector3.up * 2f);
    }
}
