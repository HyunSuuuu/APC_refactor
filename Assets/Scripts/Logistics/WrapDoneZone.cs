using APC.Interaction;
using APC.Orders;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 랩핑 건물 오른쪽 자리 (N5, GDD 7.7): 완성된 래핑 박스를 상차 트럭이 받을 만큼만 준다 (트럭 한 대에 4개 넘게 남은 것만). 갈 트럭이 없어진 래핑 박스는 되돌려 받는다.
    /// </summary>
    public sealed class WrapDoneZone : CargoZone
    {
        [Inject] OrderService orderService;
        [SerializeField] WrapHall hall;

        public WrapHall Hall => hall;

        void Start() => WrapZone.Mark(this, database, fullMap);

        public Data.ItemDefinition Wanted(Interactor who) => hall.Wanted(orderService, who, this);

        public override bool HasCargoFor(Interactor who) => Wanted(who) != null;

        protected override CargoOrigin GiveOrigin => CargoOrigin.Shelf;

        protected override bool TryGive(Interactor who, out Cargo cargo)
        {
            cargo = who.Stack.Fits(database.Center.WrapHandSlots) && Wanted(who) is { } item ? hall.TakeDone(item) : null;
            return cargo != null;
        }

        protected override bool CanReceive(Cargo cargo, Interactor who)
            => cargo.State == CargoState.Wrapped
               && (!who.RestrictToTarget ? ReferenceEquals(cargo.TakenFrom, hall) : orderService.CountWrapFits(cargo.Item) == 0);

        protected override void Receive(Cargo cargo, Interactor who) => hall.PutBack(cargo);
    }
}
