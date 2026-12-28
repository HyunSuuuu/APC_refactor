using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>창고 전체의 선반 목록과 재고 집계. 씬에 하나 둔다.</summary>
    public sealed class Warehouse : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Logistics.SharedStorage> sharedStorages; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.ConveyorBelt> conveyorBelts; // R3-1
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Orders.OrderService orderService; // R2-5
        [Inject] CarriedIndex carried; // R3-1
        [Inject] Rail.RailNetwork rail; // 전체 맵에만 (R14) — 기차 · 역에 탄 상자도 센다
        readonly List<Shelf> shelves = new();

        public List<Shelf> Shelves => shelves; // 읽기만 한다 — 구체 타입은 foreach 박싱 방지

        void Awake()
        {
        }

        void OnDestroy()
        {
        }

        /// <summary>그 품목 선반 중 빈자리가 있고 from에서 가장 가까운 것 (같은 색 선반이 여럿, GDD 7.4). 없으면 null.</summary>
        public Shelf NearestShelfWithSpace(ItemDefinition item, Vector3 from)
        {
            Shelf best = null;
            var bestDistance = float.MaxValue;
            foreach (var shelf in shelves)
            {
                if (shelf.Item != item || !shelf.HasSpace) continue;
                var d = (shelf.transform.position - from).sqrMagnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = shelf;
            }
            return best;
        }

        /// <summary>그 품목 선반이 하나라도 있나 (= 그 색 보관 구역이 지어졌나, GDD 6.2).</summary>
        public bool HasShelf(ItemDefinition item)
        {
            foreach (var shelf in shelves)
            {
                if (shelf.Item == item) return true;
            }
            return false;
        }

        /// <summary>선반 오브젝트(랙 1개, M31-2)를 자리의 품목 · 용량으로 설정하고 등록한다 (팝 연출). ShelfSlot.Start가 부른다.</summary>
        public Shelf SetupShelf(ShelfSlot slot, Shelf shelf)
        {
            shelf.name = $"Shelf_{slot.Item.Id}";
            shelf.Setup(slot.Item, slot.Capacity > 0 ? slot.Capacity : database.Logistics.ShelfCapacity);
            slot.Occupant = shelf;
            shelves.Add(shelf);
            // 멈춘 시간에도 팝: 배치 화면(게임 멈춤)에서 꺼낸 선반이 크기 0에 머물러 안 보였다 (2026-12-01)
            FacilityPop.Play(shelf.transform, database.Logistics.FacilityPopDuration).SetUpdate(true);
            return shelf;
        }

        /// <summary>선반 오브젝트가 사라질 때 (배치에서 뺌 · 모듈 철거, M31-2).</summary>
        public void Unregister(Shelf shelf) => shelves.Remove(shelf);

        // ── 선반 단계 (GDD 7.4 · 19b, M31-2 2026-11-30: 선반마다 따로 — 옛 보관 모듈 단위). 용량 = Shelf.CapacityAt → 랙 1개 6 · 8 · 10 `임시`
        public int GetShelfStage(Shelf shelf) => shelf.Stage;

        /// <summary>그 선반을 다음 단계로 (돈 · 최대 확인은 부르는 쪽).</summary>
        public void RaiseShelfStage(Shelf shelf)
        {
            shelf.Stage++;
            shelf.SetCapacity(shelf.CapacityAt(shelf.Stage));
            // 크기 0에서 키우는 FacilityPop은 쓰지 않는다 — 팝업으로 멈춘 동안 0에 머물러 그때 들어온 상자가 크기 0으로 붙음
            shelf.transform.DOKill(true);
            shelf.transform.DOPunchScale(Vector3.one * 0.12f, 0.35f, 6, 0.5f).SetLink(shelf.gameObject);
        }

        readonly Dictionary<ItemDefinition, int> reservedShelfSpace = new();

        /// <summary>분류 알바가 채우러 오는 중인 선반 빈자리 (GDD 7.5 예약). 공용 보관소가 그만큼 덜 내준다.</summary>
        public int GetReservedShelfSpace(ItemDefinition item) => reservedShelfSpace.TryGetValue(item, out var n) ? n : 0;

        public void ReserveShelfSpace(ItemDefinition item, int count) => reservedShelfSpace[item] = GetReservedShelfSpace(item) + count;

        public void UnreserveShelfSpace(ItemDefinition item, int count) => reservedShelfSpace[item] = Mathf.Max(0, GetReservedShelfSpace(item) - count);

        /// <summary>그 품목 선반들의 빈자리 합.</summary>
        public int GetShelfFreeSpace(ItemDefinition item)
        {
            var free = 0;
            foreach (var shelf in shelves)
            {
                if (shelf.Item == item) free += shelf.FreeSpace;
            }
            return free;
        }

        /// <summary>재고 = 선반 + 공용 보관소에 있는 그 품목 수 (교착 방지 가중치용, 옛 GDD 7.8).</summary>
        /// <summary>선반(팔레트 랙 포함)에 올라가 있는 그 품목 수만 (상차 트럭 조건, 2026-11-19).</summary>
        public int GetShelfCount(ItemDefinition item)
        {
            var count = 0;
            foreach (var shelf in shelves)
            {
                if (shelf.Item == item) count += shelf.Count.CurrentValue;
            }
            return count;
        }

        public int GetStock(ItemDefinition item)
        {
            var stock = 0;
            foreach (var shelf in shelves)
            {
                if (shelf.Item == item) stock += shelf.Count.CurrentValue;
            }
            foreach (var storage in sharedStorages) stock += storage.CountOf(item);
            return stock;
        }

        /// <summary>D 가구(대형) 품목인가 (CompanyDefinition.IsLarge, GDD 5.1).</summary>
        public bool IsLarge(ItemDefinition item)
        {
            var company = item != null ? database.GetCompanyOf(item) : null;
            return company != null && company.IsLarge;
        }

        /// <summary>
        /// D(노랑) 물류가 열렸나: 노랑 색 라인 + 노랑 선반이 있을 때 (2026-12-10 사용자, 옛 M31-8: 지게차 구역 + 지게차 1대도).
        /// 열리면 하차 트럭의 미분류 상자가 스캔에서 D로도 정해진다 (D 전용 트럭은 없음).
        /// </summary>
        public static bool LargeOpen(Warehouse warehouse) // R2-5: 옛 정적 속성 — 창고를 인자로
        {
            if (warehouse == null) return false;
            foreach (var company in warehouse.database.Companies)
            {
                if (company == null || !company.IsLarge || company.Items.Count == 0) continue;
                var item = company.Items[0];
                if (warehouse.HasShelf(item) && SharedStorage.HasSorted(warehouse.sharedStorages, item)) return true;
            }
            return false;
        }

        /// <summary>그 사람이 그 품목을 다룰 수 있는가: 모두 다룸 (2026-12-10, 사용자 — D도 일반 상자와 같음, 지게차는 적재량만 많음).</summary>
        public static bool CanHandle(Interactor who, ItemDefinition item) => who != null; // D도 일반 상자와 같음 (2026-12-10, 사용자) — 옛: 지게차만

        /// <summary>D 하차 트럭에서 더 꺼낼 수 있는 수 = 팔레트 랙 빈자리 − 트럭에서 꺼내 든 수. 예외(바로 상차)면 상차 수요까지 (GDD 10.3).</summary>
        public int LargeRoom(ItemDefinition item)
        {
            var room = GetShelfFreeSpace(item) - CountCarried(item, CargoOrigin.Truck) - CountCarried(item, CargoOrigin.Shelf); // 꺼내 든 상차용 D는 되돌릴 자리 (M17-1)
            if (DirectLoad(item)) room = Mathf.Max(room, orderService.GetDemand(item) - CountCarried(item, CargoOrigin.Truck));
            return room;
        }

        /// <summary>예외: 팔레트 랙에 D가 없고 상차 트럭이 D를 요구 중 → 하차 트럭에서 꺼낸 D를 랙을 거치지 않고 바로 상차 (GDD 10.3).</summary>
        public bool DirectLoad(ItemDefinition item)
        {
            var orders = orderService;
            return orders != null && GetStock(item) == 0 && orders.GetDemand(item) > 0;
        }

        /// <summary>알바가 든 그 색 래핑 박스 수 (N5).</summary>
        public int CountWrapped(ItemDefinition item) => carried.Wrapped(item);

        /// <summary>플레이어 · 알바가 지금 들고 있는 화물 + 벨트 위(GDD 7.7) · 기차에 실린 화물(전체 맵) 중 조건에 맞는 수.</summary>
        public int CountCarried(ItemDefinition item, CargoOrigin origin) // R3-1: 인스턴스로 (벨트 목록 주입)
        {
            // 인덱스로 돈다: IReadOnlyList foreach는 열거자 박싱 — 빈 상차 칸마다 매 프레임 불려 GC (2026-11-25)
            return ConveyorBelt.CountOnBelts(conveyorBelts, item, origin) + carried.Count(item, origin) + (rail != null ? rail.InTransit(item, origin) : 0); // 손에 든 수는 한 번 세어 둔 값 (2026-11-26)
        }
    }
}
