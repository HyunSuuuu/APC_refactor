using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Logistics;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Orders
{
    /// <summary>
    /// 상차 트럭 주문 (GDD 7.5~8.4, 변경사항 2). 주문서 큐 · 생성 간격은 없다: **상차 칸이 비면** 그 칸이 `CreateForTruck`으로 새 주문을 바로 만든다.
    /// 주문 = 1색 × 지금 상차 트럭 단계가 싣는 수 (M46-5). 첫 주문만 `FirstOrderBoxes`개.
    /// 다 실으면 Complete로 보상을 받는다. 씬에 하나 둔다 (Site/Logistics).
    /// </summary>
    public sealed class OrderService : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Logistics.OutboundBay> outboundBays; // R3-1
        [Inject] APC.Core.PlayerUpgrades playerUpgrades; // R2-5
        [Inject] APC.Logistics.Warehouse warehouse; // R2-5
        readonly List<Order> orders = new(); // 상차 칸에 붙은 주문
        [Inject] GameDatabase database;
        readonly Dictionary<ItemDefinition, int> reserved = new();
        readonly Dictionary<ItemDefinition, int> reservedWraps = new(); // 래핑 박스 (N5)
        readonly Subject<Order> removed = new();

        /// <summary>첫 상차 트럭이 싣는 상자 수 (튜토리얼_1 설정 8, M46-11).</summary>
        public const int FirstOrderBoxes = 8;

        int nextNumber = 1;
        bool firstOrderMade;

        /// <summary>출발하지 않은 주문 (상차 칸마다 1건).</summary>
        public IReadOnlyList<Order> Orders => orders;

        /// <summary>출발해서 빠진 주문.</summary>
        public Observable<Order> OnRemoved => removed;

        void OnDestroy()
        {
            removed.Dispose();
        }

        /// <summary>
        /// 빈 상차 칸에 들어올 트럭의 주문 1건을 만든다 (GDD 7.5 · 8.2): 그 칸의 색을 지금 트럭 단계가 싣는 수만큼. 첫 트럭만 `FirstOrderBoxes`개 (M46-11).
        /// 선반에 상자가 없어도 온다 — 첫 상자는 하차 팔레트에서 트럭으로 바로 싣는다 (GDD 12.1 구간 3).
        /// </summary>
        public Order CreateForTruck(CompanyDefinition company)
        {
            var quantity = company.GetOutboundCapacity(playerUpgrades.LoadStage);
            if (!firstOrderMade) quantity = Mathf.Min(quantity, FirstOrderBoxes);
            firstOrderMade = true;
            return Add(new Order(nextNumber++, new List<OrderLine> { new(company, quantity) }));
        }

        /// <summary>큰 주문 수량 = 그 색 · 단계 트럭의 2배.</summary>
        internal int BigQuantity(CompanyDefinition company) => company.GetOutboundCapacity(playerUpgrades.LoadStage) * 2;

        internal Order CreateBig(CompanyDefinition company, int quantity)
            => Add(new Order(nextNumber++, new List<OrderLine> { new(company, quantity) }) { Big = true });

        Order Add(Order order)
        {
            order.SetState(OrderState.Arriving);
            orders.Add(order);
            return order;
        }

        public void MarkDocked(Order order) => order.SetState(OrderState.Docked);

        /// <summary>트럭이 떠나는 순간 주문을 끝내고 돈(실린 상자 수 × 색 단가)을 돌려준다 (돈 더미는 베이가 쌓음). 출고 XP 없음.</summary>
        public int Complete(Order order)
        {
            if (!orders.Remove(order)) return 0;

            order.SetState(OrderState.Departed);
            removed.OnNext(order);
            return order.GetReward();
        }

        /// <summary>
        /// 현재 수요 (GDD 7.5) = 정차 중인 트럭 주문의 남은 수량 − 이미 선반에서 꺼내 들고 있는 수 − 예약된 수.
        /// 선반 수거 존은 이만큼만 집게 한다.
        /// </summary>
        public int GetDemand(ItemDefinition item)
        {
            var open = OpenDemand(item);
            var wraps = WrapsUnderway(item);
            return wraps == 0 ? open : open - Mathf.Min(wraps, CountWrapFits(item)) * database.Center.WrapBoxes; // 실을 트럭이 있는 래핑 박스만 뺀다 — 4개 미만 남은 트럭은 일반 상자가 채운다
        }

        int OpenDemand(ItemDefinition item)
        {
            reserved.TryGetValue(item, out var booked);
            return GetDockedRemaining(item) - warehouse.CountCarried(item, CargoOrigin.Shelf) - booked;
        }

        int WrapsUnderway(ItemDefinition item) => warehouse.CountWrapped(item) + (reservedWraps.TryGetValue(item, out var n) ? n : 0);

        /// <summary>정차한 트럭들이 받을 수 있는 그 색 래핑 박스 수 (한 대에 4개 넘게 남은 만큼, GDD 7.7).</summary>
        public int CountWrapFits(ItemDefinition item)
        {
            if (database.Center == null) return 0;
            var n = 0;
            foreach (var order in orders)
                if (order.State.CurrentValue == OrderState.Docked) n += order.GetRemaining(item) / database.Center.WrapBoxes;
            return n;
        }

        public int WrapHandSlots => database.Center != null ? database.Center.WrapHandSlots : 1;

        /// <summary>더 가져와도 되는 래핑 박스 수 — 이미 나르는 상자 · 래핑 박스 · 예약을 뺀다.</summary>
        public int GetWrapDemand(ItemDefinition item)
            => database.Center == null ? 0 : Mathf.Min(CountWrapFits(item), OpenDemand(item) / database.Center.WrapBoxes) - WrapsUnderway(item);

        public void ReserveWraps(ItemDefinition item, int count) => reservedWraps[item] = Mathf.Max(0, (reservedWraps.TryGetValue(item, out var n) ? n : 0) + count);

        /// <summary>정차한 상차 트럭들이 아직 받을 그 품목 수.</summary>
        public int GetDockedRemaining(ItemDefinition item)
        {
            var need = 0;
            foreach (var order in orders)
            {
                if (order.State.CurrentValue == OrderState.Docked) need += order.GetRemaining(item);
            }
            return need;
        }

        /// <summary>알바가 작업을 고를 때 수요를 예약한다 (M6). 같은 수요를 여러 알바가 중복으로 가져가지 않게.</summary>
        public void Reserve(ItemDefinition item, int count)
        {
            reserved.TryGetValue(item, out var current);
            reserved[item] = current + count;
        }

        public void Unreserve(ItemDefinition item, int count)
        {
            reserved.TryGetValue(item, out var current);
            reserved[item] = Mathf.Max(0, current - count);
        }
    }
}
