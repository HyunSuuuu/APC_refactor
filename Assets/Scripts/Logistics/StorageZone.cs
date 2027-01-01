using APC.Interaction;
using UnityEngine;

namespace APC.Logistics
{
    /// <summary>
    /// 하차장 팔레트(공용 보관소) 둘레 존 (GDD 7.2). 근처에서 멈추면 **트럭 화물 내려놓기를 먼저** 하고,
    /// 내려놓을 것이 없으면 선반에 빈자리가 있는 품목만 집는다 (선반 빈자리 − 이미 들고 있는 수).
    /// </summary>
    public sealed class StorageZone : CargoZone
    {
        [SerializeField] SharedStorage storage;

        public SharedStorage Storage => storage;

        public override StorageRepair Repair => storage.Repair;

        // 플레이어는 여기서 집은 상자를 되돌려 놓을 수 있다 (2026-12-02) — 알바는 아니다(가장 가까운 놓을 곳이라 집고 놓기를 반복)
        protected override bool CanReceive(Cargo cargo, Interactor who) => storage.CanAccept(cargo.Info) || ((!who.RestrictToTarget || who.PutsBack) && storage.CanTakeBack(cargo));

        protected override void Receive(Cargo cargo, Interactor who)
        {
            if (storage.Kind == StorageKind.Pallet && cargo.Origin == CargoOrigin.Truck) who.ReturnedHere = true; // 트럭 상자를 내려놓자마자 다시 집지 않게 — 나갔다 오면 집는다 (M58)
            storage.Store(cargo);
        }

        // 하차 팔레트 = 미분류만 줌 (SharedStorage.OriginOnTake와 같게 — 다르면 작업 고정에 걸려 1개만 집힘)
        protected override CargoOrigin GiveOrigin => storage.Kind == StorageKind.Pallet ? CargoOrigin.Unscanned : CargoOrigin.Storage;

        public override bool HasCargoFor(Interactor who) => storage.HasCargoForShelves(who, this);

        protected override bool TryGive(Interactor who, out Cargo cargo)
        {
            cargo = storage.TakeForShelves(who, this);
            // 상자는 있는데 하나도 못 집음 (플레이어만): 분류기의 색 자리 = 그 색 선반이 다 참(GDD 7.4), 하차 팔레트 = 분류기가 다 참
            if (cargo == null && storage.Kind != StorageKind.Scan && storage.Count.CurrentValue > 0) Notice(who, LabelPosition);
            return cargo != null;
        }

        Vector3 LabelPosition => (storage.CountLabel != null ? storage.CountLabel.transform.position : transform.position) + Vector3.up * 0.5f;
    }
}
