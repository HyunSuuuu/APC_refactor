using System.Collections.Generic;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Orders;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 알바가 지금 맡은 일감 (R6-1, 옛 StaffWorker 필드): 대상 존 · 서는 위치 · 일 종류(집기 · 내려놓기 · 분류 · 수리) · 집을 수 · 작업 시간 + 화물 예약.
    /// </summary>
    internal sealed class StaffJob
    {
        public CargoZone Zone;
        public InteractionZone ScanStation; // 분류 알바가 서서 스캔하는 자리 (IScanStation — Zone 대신)
        /// <summary>내려놓으러 감. ReleaseAll(Clear)로 꺼지지 않는다 — 해고 · 퇴근이 배달 중인지 볼 때 옛 규칙 그대로.</summary>
        public bool Dropping;
        public bool Scanning; // 분류 알바가 분류 작업대로 감 · 분류 중 (GDD 7.3)
        public bool Repairing; // 터진 파레트 · 선반 고치러 감 · 고치는 중 (Zone = 그 둘레 존, 2026-12-10)
        public int PickBudget = -1; // 보관 알바: 이번에 집을 최대 수 = 출발할 때 스캔돼 있던 상자 (GDD 7.3). -1 = 제한 없음
        public float WorkTime;
        public float IdleTime;
        public int LastCount;
        public readonly StaffReservation Reservation = new();
        bool hasStand;
        Vector3 standLocal; // 서는 위치 (대상 존 로컬 — 모듈이 옮겨져도 같이 따라간다)

        /// <summary>가거나 일하는 존 (분류 자리가 있으면 그것).</summary>
        public InteractionZone Target => ScanStation != null ? ScanStation : Zone;

        public bool HasStand => hasStand;

        /// <summary>서는 위치 (월드). HasStand이고 Target이 있을 때만.</summary>
        public Vector3 Stand => Target.transform.TransformPoint(standLocal);

        public void SetStand(InteractionZone target, Vector3 world)
        {
            standLocal = target.transform.InverseTransformPoint(world);
            hasStand = true;
        }

        /// <summary>대상 · 서는 위치 · 분류 · 수리 · 집을 수를 푼다 (Dropping은 그대로).</summary>
        public void Clear()
        {
            Zone = null;
            ScanStation = null;
            hasStand = false;
            Scanning = false;
            Repairing = false;
            PickBudget = -1;
        }
    }

    /// <summary>
    /// 집으러 출발할 때 잡는 화물 예약 (GDD 7.5, R6-1 나눔). 여러 알바가 같은 화물 · 수요를 두고 같은 곳으로 가지 않게.
    /// 하차 = 트럭 남은 화물, 분류 = 선반 빈자리(품목별), 피킹 = 주문 수요. 2026-11-26: 람다 대신 필드 — 판단마다 풀고 다시 잡아 클로저 · Dictionary가 쌓였다.
    /// </summary>
    internal sealed class StaffReservation
    {
        enum Kind { None, Truck, ShelfSpace, Demand, Material }

        Kind kind;
        InboundTruck truck;
        Workshop.WorkshopService workshop; // 작업대 재료 예약 (Kind.Material)
        SharedStorage storage; // 분류: 상자를 예약한 더미 (plan = 선반 빈자리 = 그 더미 상자, 품목별)
        ItemDefinition item;
        int count;
        readonly Dictionary<ItemDefinition, int> plan = new(); // 선반 빈자리 예약 (품목별)

        public void Reserve(CargoZone zone, CarryStack stack, Warehouse warehouse, OrderService orders, Interactor who, Workshop.WorkshopService shop)
        {
            var room = stack.Capacity.CurrentValue - stack.Count.CurrentValue;
            if (room <= 0) return;

            switch (zone)
            {
                // 작업대 재료 (IdeaProposal 3.5): 다음 작업대 빈자리를 품목별로 잡는다
                case StorageZone palletZone when who.Materials && shop != null:
                {
                    storage = palletZone.Storage;
                    storage.PlanMaterials(who, room, plan);
                    foreach (var pair in plan)
                    {
                        shop.Reserve(pair.Key, pair.Value);
                        storage.ReserveBoxes(pair.Key, pair.Value);
                    }
                    workshop = shop;
                    kind = Kind.Material;
                    break;
                }
                case Workshop.StationOutputZone tray when who.Materials && shop != null:
                {
                    tray.PlanMaterials(who, room, plan);
                    foreach (var pair in plan) shop.Reserve(pair.Key, pair.Value);
                    workshop = shop;
                    kind = Kind.Material;
                    break;
                }
                case Workshop.StationOutputZone tray when orders != null: // 상차 알바: 완성품 = 선반과 같은 수요 예약
                {
                    var wanted = tray.WantedProduct(who);
                    var n = wanted != null ? Mathf.Min(room, orders.GetDemand(wanted)) : 0;
                    if (n <= 0) return;
                    orders.Reserve(wanted, n);
                    kind = Kind.Demand;
                    item = wanted;
                    count = n;
                    break;
                }
                case TruckPickupZone pickup when pickup.Bay.DockedTruck != null:
                {
                    var docked = pickup.Bay.DockedTruck;
                    var n = Mathf.Min(room, Mathf.Min(docked.Available, pickup.Room)); // 그 칸 공간 빈자리까지 (GDD 7.5)
                    if (n <= 0) return;
                    docked.Reserve(n);
                    kind = Kind.Truck;
                    truck = docked;
                    count = n;
                    break;
                }
                case StorageZone storageZone when warehouse != null:
                {
                    storageZone.Storage.PlanForShelves(room, plan);
                    storage = storageZone.Storage;
                    foreach (var pair in plan)
                    {
                        warehouse.ReserveShelfSpace(pair.Key, pair.Value);
                        storage.ReserveBoxes(pair.Key, pair.Value); // 같은 상자에 여러 명이 몰려가지 않게 (2026-11-26)
                    }
                    kind = Kind.ShelfSpace;
                    break;
                }
                case ShelfZone shelfZone when orders != null && shelfZone.Shelf.Item != null:
                {
                    var wanted = shelfZone.Shelf.Item;
                    var n = Mathf.Min(room, orders.GetDemand(wanted));
                    if (n <= 0) return;
                    orders.Reserve(wanted, n);
                    kind = Kind.Demand;
                    item = wanted;
                    count = n;
                    break;
                }
            }
        }

        /// <summary>존이 내줄 때 더해 볼 자기 예약 (Interactor.OwnReservation). 대상 존 확인은 부르는 쪽.</summary>
        public int Own(ItemDefinition wanted) => kind switch
        {
            Kind.Truck => count,
            Kind.Demand => wanted == item ? count : 0,
            Kind.ShelfSpace or Kind.Material => wanted != null && plan.TryGetValue(wanted, out var n) ? n : 0,
            _ => 0,
        };

        /// <summary>새로 집은 상자(stack [from, to))만큼 예약을 줄인다 — 이제 들고 있는 수가 그 몫을 잡는다.</summary>
        public void Consume(CarryStack stack, int from, int to, Warehouse warehouse, OrderService orders)
        {
            if (kind == Kind.None || to <= from) return;
            var items = stack.Items;
            for (var i = from; i < to && i < items.Count; i++)
            {
                switch (kind)
                {
                    case Kind.Truck when count > 0:
                        if (truck != null) truck.Unreserve(1);
                        count--;
                        break;
                    case Kind.Demand when count > 0 && items[i].Item == item:
                        if (orders != null) orders.Unreserve(item, 1);
                        count--;
                        break;
                    case Kind.Material when items[i].Item != null && plan.TryGetValue(items[i].Item, out var m) && m > 0:
                        workshop.Unreserve(items[i].Item, 1);
                        if (storage != null) storage.UnreserveBoxes(items[i].Item, 1);
                        plan[items[i].Item] = m - 1;
                        break;
                    case Kind.ShelfSpace when items[i].State == CargoState.Normal && items[i].Item != null && plan.TryGetValue(items[i].Item, out var n) && n > 0:
                        if (warehouse != null) warehouse.UnreserveShelfSpace(items[i].Item, 1);
                        if (storage != null) storage.UnreserveBoxes(items[i].Item, 1);
                        plan[items[i].Item] = n - 1;
                        break;
                }
            }
        }

        public void Release(Warehouse warehouse, OrderService orders)
        {
            var was = kind;
            kind = Kind.None; // 먼저 비운다 (푸는 중 다시 불려도 두 번 풀지 않게)
            switch (was)
            {
                case Kind.Truck:
                    if (truck != null) truck.Unreserve(count);
                    break;
                case Kind.ShelfSpace:
                    if (warehouse != null)
                    {
                        foreach (var pair in plan) warehouse.UnreserveShelfSpace(pair.Key, pair.Value);
                    }
                    if (storage != null)
                    {
                        foreach (var pair in plan) storage.UnreserveBoxes(pair.Key, pair.Value);
                    }
                    plan.Clear();
                    break;
                case Kind.Demand:
                    if (orders != null) orders.Unreserve(item, count);
                    break;
                case Kind.Material:
                    foreach (var pair in plan)
                    {
                        workshop.Unreserve(pair.Key, pair.Value);
                        if (storage != null) storage.UnreserveBoxes(pair.Key, pair.Value);
                    }
                    plan.Clear();
                    break;
            }
            truck = null;
            workshop = null;
            storage = null;
            item = null;
        }
    }
}
