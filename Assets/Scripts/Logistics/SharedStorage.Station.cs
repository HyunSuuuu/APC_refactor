using System.Collections.Generic;
using APC.Data;
using APC.Interaction;
using APC.Rail;

namespace APC.Logistics
{
    /// <summary>
    /// 역의 싣는 자리(StationIn) · 내리는 자리(StationOut) · 창고행 자리(Transfer) 규칙 (전체 맵, Full_설계 3.2). 상자는 출처(Origin)를 그대로 지닌 채 지나간다 —
    /// 사람은 내리는 자리에서 자기 일 출처의 상자만 집는다 (하차 = 분류 전, 보관 = 분류됨, 상차 = 적재함에서 꺼냄).
    /// R14: 원본은 정적 목록 · `RailStation` 정적 수를 읽었다 — 주입한 `Storages` · `RailNetwork`(`rail`, 기차 없는 씬 null) · `carried`로.
    /// </summary>
    public sealed partial class SharedStorage
    {
        public bool IsStation => kind is StorageKind.StationIn or StorageKind.StationOut;

        RailStation station;
        RailStation Station => station != null ? station : station = GetComponentInParent<RailStation>(true);

        int InTransit(ItemDefinition item, CargoOrigin origin) => rail != null ? rail.InTransit(item, origin) : 0;
        int InTransit(CargoOrigin origin) => rail != null ? rail.InTransit(origin) : 0;
        int UnsortedInTransit => rail != null ? rail.UnsortedInTransit : 0;

        /// <summary>그 번호 상자를 꺼낸다 (기차 · 역이 옮길 때).</summary>
        internal Cargo TakeAt(int index)
        {
            var cargo = Take(index);
            count.Value = pile.Count;
            return cargo;
        }

        /// <summary>내리는 자리에서 이 사람이 지금 집을 상자 (최근 것부터). 없으면 −1.</summary>
        int FindInStation(Interactor who, InteractionZone at)
        {
            if (kind != StorageKind.StationOut) return -1;
            for (var i = pile.Count - 1; i >= 0; i--)
            {
                ref readonly var cargo = ref pile[i];
                var origin = cargo.Origin;
                if (who != null && (!who.Works(origin) || !who.CanPickOrigin(origin))) continue;
                if (RoomBeyondStation(in cargo, who, at) > 0) return i;
            }
            return -1;
        }

        /// <summary>여기서 들고 가면 놓을 자리 수. 기차 · 역에 있는 상자는 빼지 않는다 — 이 상자가 바로 그 수에 들어 있다.</summary>
        int RoomBeyondStation(in CargoInfo cargo, Interactor who, InteractionZone at)
        {
            var item = cargo.Item;
            if (cargo.Origin is CargoOrigin.Cold or CargoOrigin.Green)
                return AnnexRoom(cargo.Origin) + InTransit(cargo.Origin) - CarriedIndex.HeldByPlayer(who, null, cargo.Origin);
            var held = cargo.Unsorted ? CarriedIndex.HeldByPlayer(who, null, default, unsortedOnly: true) : CarriedIndex.HeldByPlayer(who, item, cargo.Origin);
            var own = who != null ? who.Reserved(at, item) : 0;
            return cargo.Origin switch
            {
                CargoOrigin.Unscanned => ScanAllowance() + UnsortedInTransit - held,
                CargoOrigin.Storage => StationShelfRoom(item, who) + own - held,
                CargoOrigin.Shelf => orderService != null ? orderService.GetDemand(item) + InTransit(item, CargoOrigin.Shelf) - held : 0,
                _ => 0,
            };
        }

        int StationShelfRoom(ItemDefinition item, Interactor who)
            => ShelfAllowanceFor(who, item) + InTransit(item, CargoOrigin.Storage) + InTransit(item, CargoOrigin.Shelf);

        // ── 냉동 · 온실 창고로 보내는 자리 (메인 분류기 옆, 전체 맵) ──

        /// <summary>메인 분류기가 그 창고로 보낼 상자를 내놓을 자리. 창고가 안 열렸으면 null.</summary>
        internal SharedStorage TransferOf(CargoBranch branch)
        {
            foreach (var storage in Storages)
                if (storage.kind == StorageKind.Transfer && storage.branch == branch) return storage;
            return null;
        }

        internal bool HasTransferRoom => pile.Count < capacity;

        /// <summary>메인 입구에 있는 창고행 상자인가.</summary>
        bool Relays(in CargoInfo cargo) => kind == StorageKind.Scan && branch == CargoBranch.Main && cargo.Branch != CargoBranch.Main;

        bool CanRelay(in CargoInfo cargo) => TransferOf(cargo.Branch) is { HasTransferRoom: true };

        /// <summary>그 창고 입구에 더 보낼 수 있는 수 = 빈자리 − 들고 가는 상자 − 역 · 기차의 상자.</summary>
        int AnnexRoom(CargoOrigin origin)
        {
            var free = 0;
            foreach (var storage in Storages)
                if (storage.kind == StorageKind.Scan && storage.IntakeOrigin == origin) free += storage.capacity - storage.pile.Count;
            return free - carried.CountOrigin(origin) - InTransit(origin);
        }

        /// <summary>이 분류기 입구가 받는 출처 (Transfer면 내주는 출처).</summary>
        internal CargoOrigin IntakeOrigin => LandmarkSorter.OriginOf(branch);

        /// <summary>보관 알바 예약용 (PlanForShelves의 역 쪽): 분류된 상자를 품목별로 max개까지.</summary>
        int PlanInStation(int max, Dictionary<ItemDefinition, int> plan)
        {
            var total = 0;
            for (var i = pile.Count - 1; i >= 0 && total < max && kind == StorageKind.StationOut; i--)
            {
                ref readonly var cargo = ref pile[i];
                var item = cargo.Item;
                if (cargo.Origin is CargoOrigin.Cold or CargoOrigin.Green && AnnexRoom(cargo.Origin) + InTransit(cargo.Origin) > 0) total++; // 적재함 자리를 안 쓰니 예약 없이 수만
                if (cargo.Origin != CargoOrigin.Storage || SkipPlanned(item)) continue;
                plan.TryGetValue(item, out var taken);
                if (StationShelfRoom(item, null) - taken <= 0) continue;
                plan[item] = taken + 1;
                total++;
            }
            return total;
        }
    }
}
