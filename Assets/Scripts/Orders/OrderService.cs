using System.Collections.Generic;
using APC.Contracts;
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
    /// 주문 = 1색 × 그 색 · 상차 트럭 단계 싣는 수 (M46-5, 옛 합계 3~6). 상차 트럭이 0대면 안 생긴다 (M56-5 색 없이 대수 · 단계 하나). 첫 주문(튜토리얼)만 선반에 있는 만큼, 그 뒤는 **선반 재고와 상관없이** 선반 있는 색으로 바로 생긴다 (2026-12-02, 옛 2026-11-19 '선반에 있을 때만').
    /// 다 실으면 Complete로 보상을 받는다. 씬에 하나 둔다 (Site/Logistics).
    /// </summary>
    public sealed class OrderService : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Logistics.OutboundBay> outboundBays; // R3-1
        [Inject] APC.Core.PlayerUpgrades playerUpgrades; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] APC.Logistics.Warehouse warehouse; // R2-5
        [Inject] Contracts.ContractService contractService; // R2-5
        [Inject] APC.Site.FullMap fullMap; // 새 물류센터: 선반보다 상차 트럭이 먼저 온다 (N2-1)
        readonly List<Order> orders = new(); // 상차 칸에 붙은 주문
        [Inject] GameDatabase database;
        readonly Dictionary<ItemDefinition, int> reserved = new();
        readonly Dictionary<ItemDefinition, int> reservedWraps = new(); // 래핑 박스 (N5)
        readonly Subject<Order> removed = new();
        readonly List<CompanyDefinition> candidates = new();
        readonly Dictionary<CompanyDefinition, int> free = new(); // 재사용: 빈 상차 칸마다 매 프레임 부른다 (새로 만들면 8칸 × 프레임당 8.6KB GC, 2026-11-25)

        int nextNumber = 1;
        bool firstOrderMade; // 첫 상차 트럭은 선반에 있는 만큼만 (튜토리얼)

        /// <summary>출발하지 않은 주문 (상차 칸마다 1건).</summary>
        public IReadOnlyList<Order> Orders => orders;

        /// <summary>출발해서 빠진 주문.</summary>
        public Observable<Order> OnRemoved => removed;

        void Awake()
        {
        }

        void OnDestroy()
        {
            removed.Dispose();
        }

        /// <summary>
        /// 지금 새 상차 트럭(주문)이 생길 수 있는가 = 선반 여유 합 ≥ 다음 주문 수량 (`CreateForTruck`과 같은 기준, 만들지는 않음 — 남은 시간 보너스 판단, M17-3).
        /// </summary>
        public bool CanCreateForTruck()
        {
            var contracts = contractService;
            if (contracts == null || !contracts.HasAnyContract || warehouse == null) return false;
            var upgrades = playerUpgrades;
            var contracted = contracts.Contracted;
            for (var i = 0; i < contracted.Count; i++) // 1색만 (M45-5) — 한 색 여유가 그 색 싣는 수만큼
            {
                if (!OutboundBay.HasBayFor(outboundBays, contracted[i]) || upgrades.LoadTrucks <= 0) continue; // 그 색 상차 칸 · 트럭이 없으면 못 옴 (M56-5 색 없이 삼)
                var stage = upgrades.LoadStage;
                var cap = contracted[i].GetOutboundCapacity(stage);
                var n = Free(contracted[i].Items[0], cap);
                if (firstOrderMade ? n >= cap : n > 0) return true;
            }
            return false;
        }

        /// <summary>
        /// 빈 상차 칸이 들어올 트럭의 주문 1건을 만든다 (GDD 7.5 · 8.2). **선반에 주문 수량만큼 있을 때만** 만든다 (2026-11-19) —
        /// 없으면 null(트럭이 아직 안 옴, OutboundBay가 매 프레임 다시 부름). 수량은 한 번 뽑아 두고 주문이 생길 때까지 그대로 (작은 수가 유리해지지 않게).
        /// 색 = 선반 여유(선반 수 − 다른 주문에 잡힌 수)가 주문 수량만큼 있는 색 중 가중치로, **1색만** (M45-5 — 트럭은 그 색 상자만 받음, 옛 최대 2색).
        /// </summary>
        /// <param name="only">그 상차 칸의 색 (`OutboundBay.Company`) — 그 색만. null = 아무 색 (테스트 모듈).</param>
        public Order CreateForTruck(CompanyDefinition only = null)
        {
            var contracts = contractService;
            if (contracts == null || !contracts.HasAnyContract || warehouse == null) return null;

            var upgrades = playerUpgrades;
            candidates.Clear();
            free.Clear();
            var contracted = contracts.Contracted;
            for (var i = 0; i < contracted.Count; i++) // foreach는 IReadOnlyList 열거자 박싱 (매 프레임 호출)
            {
                var company = contracted[i];
                if (only != null && company != only) continue; // 상차 칸 = 지역 1색 (2026-12-11)
                if (upgrades.LoadTrucks <= 0) continue; // 트럭을 아직 안 삼 (M56-5)
                var n = Free(company.Items[0], company.GetOutboundCapacity(upgrades.LoadStage)); // 수량 = 그 색 · 단계 싣는 수 (M46-5, 옛 3~6 뽑기)
                if (n <= 0) continue;
                candidates.Add(company);
                free[company] = n;
            }
            // 1색만 (M45-5): 그 색만으로 수량을 채울 수 있는 색 중 가중치로. 첫 상차 트럭(튜토리얼)은 TutorialBoxes개 (M46-11)
            if (firstOrderMade)
            {
                for (var i = candidates.Count - 1; i >= 0; i--)
                {
                    if (free[candidates[i]] < candidates[i].GetOutboundCapacity(upgrades.LoadStage)) candidates.RemoveAt(i);
                }
            }
            if (candidates.Count == 0) return null; // 선반에 아직 모자람
            var first = Rules.WeightedPick.Pick(candidates, c => c.Weight, Random.value); // 회사 가중치 비율 (GDD 7.5, 옛 StockBalancer)
            var total = first.GetOutboundCapacity(upgrades.LoadStage);
            if (!firstOrderMade && (fullMap.IsCenter() || Economy.PartService.TutorialPhase(partService))) total = Mathf.Min(total, Economy.PartService.TutorialBoxes); // 튜토리얼 첫 상차 트럭 8개 (튜토리얼_1 설정)
            var lines = new List<OrderLine> { new(first, total) };
            firstOrderMade = true;

            var order = new Order(nextNumber++, lines);
            order.SetState(OrderState.Arriving);
            orders.Add(order);
            return order;
        }

        /// <summary>큰 주문 수량 = 그 색 · 단계 트럭의 2배.</summary>
        internal int BigQuantity(CompanyDefinition company) => company.GetOutboundCapacity(playerUpgrades.LoadStage) * 2;

        internal Order CreateBig(CompanyDefinition company, int quantity)
        {
            var order = new Order(nextNumber++, new List<OrderLine> { new(company, quantity) }) { Big = true };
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

        /// <summary>
        /// 새 주문에 그 색을 몇 개까지 넣을 수 있나: **선반 재고와 상관없이** 선반이 있는 색이면 주문 수량 전부 (2026-12-02 —
        /// 선반에 있을 때만 트럭이 와서 시스템이 답을 아는 것처럼 보였다). 튜토리얼 첫 주문도 같다 (M46-11 — 트럭을 사면 바로 옴).
        /// 새 물류센터는 선반이 없어도 온다 — 첫 상자는 하차 팔레트에서 트럭으로 바로 싣는다 (GDD 12.1 구간 3).
        /// </summary>
        int Free(ItemDefinition item, int total) => fullMap.IsCenter() || warehouse.HasShelf(item) ? total : 0;
    }
}
