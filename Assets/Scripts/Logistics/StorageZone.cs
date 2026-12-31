using APC.Interaction;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 하차장 팔레트(공용 보관소) 둘레 존 (GDD 7.2). 근처에서 멈추면 **트럭 화물 내려놓기를 먼저** 하고,
    /// 내려놓을 것이 없으면 선반에 빈자리가 있는 품목만 집는다 (선반 빈자리 − 이미 들고 있는 수).
    /// </summary>
    public sealed class StorageZone : CargoZone
    {
        [SerializeField] SharedStorage storage;
        [Inject] APC.Core.Registry<SharedStorage> storages;

        public SharedStorage Storage => storage;

        public override StorageRepair Repair => storage.Repair;

        // 플레이어는 여기서 집은 상자를 되돌려 놓을 수 있다 (2026-12-02) — 알바는 아니다(가장 가까운 놓을 곳이라 집고 놓기를 반복)
        protected override bool CanReceive(Cargo cargo, Interactor who) => storage.CanAccept(cargo.Info) || ((!who.RestrictToTarget || who.PutsBack) && storage.CanTakeBack(cargo));

        protected override void Receive(Cargo cargo, Interactor who)
        {
            if (storage.Kind == StorageKind.Pallet && cargo.Origin == CargoOrigin.Truck) who.ReturnedHere = true; // 트럭 상자를 내려놓자마자 다시 집지 않게 — 나갔다 오면 집는다 (M58)
            storage.Store(cargo);
        }

        protected override CargoOrigin GiveOrigin => storage.Kind switch
        {
            StorageKind.Pallet => CargoOrigin.Unscanned, // 하차 팔레트 = 미분류만 줌 (SharedStorage.OriginOnTake와 같게 — 다르면 작업 고정에 걸려 1개만 집힘)
            StorageKind.Transfer => storage.IntakeOrigin,
            _ => CargoOrigin.Storage,
        };

        public override bool HasCargoFor(Interactor who) => storage.HasCargoForShelves(who, this);

        protected override bool TryGive(Interactor who, out Cargo cargo)
        {
            cargo = null;
            cargo = storage.TakeForShelves(who, this);
            // 상자는 있는데 하나도 못 집음 (플레이어만): 스캔 팔레트 = 그 색 선반이 다 참(GDD 7.4), 하차 팔레트 = 스캔 팔레트가 다 참
            if (cargo == null && storage.Count.CurrentValue > 0)
            {
                if (storage.Kind == StorageKind.Sorted) Notice(who, storage.CountLabel, LabelPosition, "선반 가득"); // 색 라인 (M24-2)
                else if (storage.Kind == StorageKind.Pallet) Notice(who, storage.CountLabel, LabelPosition, SharedStorage.HasSortTable(storages) ? "분류기 가득" : "놓을 곳 없음");
                else if (storage.Kind == StorageKind.Transfer) Notice(who, storage.CountLabel, LabelPosition, "창고 입구 가득");
            }
            return cargo != null;
        }

        Vector3 LabelPosition => (storage.CountLabel != null ? storage.CountLabel.transform.position : transform.position) + Vector3.up * 0.5f;
    }
}
