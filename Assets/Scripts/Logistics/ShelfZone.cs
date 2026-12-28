using APC.Interaction;
using APC.Orders;
using APC.Site;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 정사각형 선반 둘레 존 (GDD 7.4, 7.4). 근처에서 멈추면 내려놓기를 먼저 하고(그 품목 · 공용 보관소에서 집은 화물),
    /// 내려놓을 것이 없으면 **주문 수요만큼만** 집는다 (정차 트럭 남은 수 − 이미 들고 있는 수, GDD 7.5).
    /// 상차 시간이 아니면(2파트가 끝나 회차한 뒤) 선반에서 꺼내 들고 있던 상자도 되돌려 받는다 (M17-1, GDD 7.5). 그 자리는 들고 있는 동안 잡혀 있다(`SharedStorage.ShelfAllowance`).
    /// 검수 · 오분류 옮기기는 없앴다 (M45-2 — 옛 M25-2/3). 플레이어는 분류 전 상자를 하차 팔레트에서 바로 가져와 넣을 수 있다 (분류 건너뛰기).
    /// </summary>
    public sealed class ShelfZone : CargoZone
    {
        [Inject] APC.Core.Registry<APC.Logistics.SharedStorage> sharedStorages; // R3-1
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] APC.Orders.OrderService orderService; // R2-5
        [Inject] Rail.RailNetwork network; // 전체 맵에만 (R15, 원본 정적 RailStation.InDistrict)
        [Inject] APC.Site.CannonShow cannonShow; // 대포 출퇴근(성 맵)에만 (R15, 원본 CannonShow.Commutes)
        [Inject] APC.Core.Registry<WrapHall> wrapHalls; // 새 물류센터에만 있다 (N5)
        [SerializeField] Shelf shelf;

        public Shelf Shelf => shelf;

        static readonly Color MarkColor = new(1f, 1f, 1f, 0.8f); // `임시`

        // 어디 서야 넣고 꺼내는지 바닥에 늘 보인다 (2026-12-14 사용자)
        void Start()
        {
            var mark = FloorMarks.Create(transform, database.Logistics.BeltOverlayMaterial, fullMap != null, MarksNear);
            mark.Add(new Rect(-Size * 0.5f, Size), MarkColor, 0.2f);
            mark.Apply();
        }

        public override StorageRepair Repair => shelf.Repair;

        public override bool HasCargoFor(Interactor who)
        {
            if (shelf.Item == null || !Warehouse.CanHandle(who, shelf.Item)) return false;
            if (who.Wraps) return shelf.CountReady > database.Center.WrapBoxes && WrapNeed(who) > 0; // 일반 상자로 채울 몫 4개는 남긴다 `임시`
            var orders = orderService;
            return orders != null && shelf.CountReady > 0 && orders.GetDemand(shelf.Item) + who.Reserved(this, shelf.Item) > 0;
        }

        /// <summary>랩핑 건물에 더 가져갈 이 색 상자 수 (N5).</summary>
        int WrapNeed(Interactor who) => (WrapHall.Needing(wrapHalls, shelf.Item)?.Need(shelf.Item) ?? 0) + (who.Wraps ? who.Reserved(this, shelf.Item) : 0);

        /// <summary>랩핑 알바가 이 선반에서 가져갈 곳. 없으면 null.</summary>
        internal WrapHall WrapTarget => WrapHall.Needing(wrapHalls, shelf.Item);

        protected override bool CanReceive(Cargo cargo, Interactor who)
            => cargo.Item == shelf.Item
               && (cargo.Origin == CargoOrigin.ToWrap && WrapHall.Accepting(wrapHalls, cargo.Item) == null // 랩핑 건물이 없어졌거나 꽉 참 → 되돌림
                   || cargo.Origin == CargoOrigin.Storage // 색 라인에서 온 상자 (분류 작업대)
                   || (cargo.Origin == CargoOrigin.Shelf && !Economy.PartService.OutboundOpen(partService)) // 상차 시간이 아니면 꺼낸 상자를 되돌림 (M17-1, GDD 7.5)
                   || (cargo.Origin == CargoOrigin.Shelf && !who.RestrictToTarget && ReferenceEquals(cargo.TakenFrom, shelf)) // 플레이어는 이 선반에서 집은 상자를 되돌려 놓음 (2026-12-02)
                   || (cargo.Origin == CargoOrigin.Shelf && cannonShow != null && cannonShow.Running && orderService.GetDockedRemaining(cargo.Item) == 0) // 큰 주문이 시간이 다 돼 떠났다 (성 맵)
                   || (cargo.Origin == CargoOrigin.Unscanned && !fullMap.IsPreview() && (!who.RestrictToTarget || !SharedStorage.HasSortTable(sharedStorages)))) // 플레이어는 분류를 건너뛰고 하차 상자를 바로 (M45-2), 분류 테이블이 없으면 알바도 (M45-3)
               && cargo.State == CargoState.Normal
               && shelf.HasSpace
               && (!who.RestrictToTarget || network == null || network.InDistrict(cargo.Info, shelf.transform.position, true)); // 알바는 기차가 정한 구역 선반에만

        protected override void Receive(Cargo cargo, Interactor who)
        {
            cargo.Origin = CargoOrigin.Shelf;
            if (cargo.Unsorted) cargo.Reveal(cargo.Item, CargoState.Normal, 0f); // 분류 건너뛴 상자 (M45-2)
            shelf.Store(cargo);
        }

        /// <summary>
        /// 하나도 못 넣었을 때 (플레이어만, GDD 7.4): 이 색 상자를 들었는데 선반이 꽉 찼으면 '가득', 그 밖의 상자면 '넣을 수 없음'.
        /// 선반에서 꺼낸 상자(상차로 가는 중)는 세지 않는다.
        /// </summary>
        protected override void OnNothingDropped(Interactor who)
        {
            var sameColor = false;
            var other = false;
            foreach (var cargo in who.Stack.Items)
            {
                if (cargo.Origin == CargoOrigin.Shelf) continue;
                if (cargo.Item == shelf.Item && cargo.Origin is CargoOrigin.Storage or CargoOrigin.Unscanned && cargo.State == CargoState.Normal) sameColor = true;
                else other = true;
            }
            if (!sameColor && !other) return;
            var anchor = shelf.CountLabel != null ? shelf.CountLabel.transform.position : shelf.transform.position;
            if (sameColor) Notice(who, shelf.CountLabel, anchor + Vector3.up * 0.5f, "가득");
            else NoticeCannotDrop(who, anchor + Vector3.up * 0.5f);
        }

        protected override CargoOrigin GiveOrigin => CargoOrigin.Shelf;

        protected override bool TryGive(Interactor who, out Cargo cargo)
        {
            cargo = null;
            if (shelf.Item == null || !Warehouse.CanHandle(who, shelf.Item)) return false;
            if (who.Wraps)
            {
                if (WrapNeed(who) > 0 && shelf.CountReady > database.Center.WrapBoxes) cargo = shelf.TakeReady();
                if (cargo != null) cargo.Origin = CargoOrigin.ToWrap;
                return cargo != null;
            }
            var orders = orderService;
            var demand = orders != null && orders.GetDemand(shelf.Item) + (who.RestrictToTarget ? 0 : WrapNeed(who)) + who.Reserved(this, shelf.Item)
                - CarriedIndex.HeldByPlayer(who, shelf.Item, CargoOrigin.Shelf) > 0; // 플레이어 손 상자도 수요를 채운 것 (2026-12-02)
            if (demand) cargo = shelf.TakeReady(); // 출처는 Shelf 그대로 → 상차 존만 받는다
            return cargo != null;
        }
    }
}
