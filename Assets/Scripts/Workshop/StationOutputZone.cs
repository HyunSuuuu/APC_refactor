using System.Collections.Generic;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Orders;
using UnityEngine;
using VContainer;

namespace APC.Workshop
{
    /// <summary>
    /// 작업대 옆자리 (IdeaProposal 3.4): 서면 출력칸의 물건을 집는다. 받는 쪽이 가져온다 (3.5) —
    /// 중간 재료(냉팩 …)는 다음 작업대에 빈자리가 있는 만큼(신선 작업장 알바 · 사장), 완성품은 상차 수요만큼(상차 알바 · 사장, 선반과 같은 규칙).
    /// </summary>
    public sealed class StationOutputZone : CargoZone
    {
        [Inject] WorkshopService workshop;
        [Inject] OrderService orderService;
        [Inject] Economy.PartService partService;
        [SerializeField] Workstation station;

        public Workstation Station => station;

        public override bool HasCargoFor(Interactor who) => Find(who, out _) >= 0;

        // 들고 있는 일과 같은 출처만 (플레이어 작업 고정) — 줄 물건에 따라 출처가 달라 하나로 정하지 않는다
        protected override bool CanPick(Interactor who) => Find(who, out _) >= 0;

        /// <summary>그 사람에게 줄 출력칸 번호 (없으면 −1)와 꺼낸 뒤 출처.</summary>
        int Find(Interactor who, out CargoOrigin origin)
        {
            origin = CargoOrigin.None;
            for (var i = station.TrayCount - 1; i >= 0; i--)
            {
                if (station.TrayStock(i) <= 0) continue;
                var item = station.TrayItem(i);
                if (!item.IsMaterial && Ships(who) && who.CanPickOrigin(CargoOrigin.Shelf)
                    && orderService.GetDemand(item) + who.Reserved(this, item) - CarriedIndex.HeldByPlayer(who, item, CargoOrigin.Shelf) > 0)
                {
                    origin = CargoOrigin.Shelf;
                    return i;
                }
                if (MovesMaterials(who) && workshop.AllowanceFor(who, this, item) > 0)
                {
                    origin = item.IsMaterial || who.RestrictToTarget ? CargoOrigin.Material : CargoOrigin.Shelf;
                    if (!who.CanPickOrigin(origin)) continue;
                    return i;
                }
            }
            return -1;
        }

        /// <summary>상차 알바가 실어 갈 완성품 (수요가 있는 것). 없으면 null.</summary>
        internal ItemDefinition WantedProduct(Interactor who)
        {
            var index = Find(who, out var origin);
            return index >= 0 && origin == CargoOrigin.Shelf ? station.TrayItem(index) : null;
        }

        /// <summary>신선 작업장 알바가 이번에 집을 재료를 품목별로 최대 max개. 결과는 plan에 비우고 채운다.</summary>
        internal void PlanMaterials(Interactor who, int max, Dictionary<ItemDefinition, int> plan)
        {
            plan.Clear();
            for (var i = station.TrayCount - 1; i >= 0 && max > 0; i--)
            {
                var item = station.TrayItem(i);
                var n = Mathf.Min(max, station.TrayStock(i), workshop.AllowanceFor(who, null, item));
                if (n <= 0) continue;
                plan[item] = n;
                max -= n;
            }
        }

        static bool Ships(Interactor who) => !who.RestrictToTarget || !who.Materials;       // 상차 알바 · 사장
        static bool MovesMaterials(Interactor who) => !who.RestrictToTarget || who.Materials; // 신선 작업장 알바 · 사장

        protected override bool TryGive(Interactor who, out Cargo cargo)
        {
            cargo = null;
            var index = Find(who, out var origin);
            if (index < 0) return false;
            cargo = station.TakeFromTray(index);
            if (cargo != null) cargo.Origin = origin;
            return cargo != null;
        }

        // 트럭이 떠나 갈 곳이 없어진 완성품을 되돌려 받는다 (선반과 같은 규칙 — 상차 시간이 끝났거나 플레이어)
        protected override bool CanReceive(Cargo cargo, Interactor who)
            => cargo.Origin == CargoOrigin.Shelf && !cargo.Item.IsMaterial && !who.PickedHere && station.Produces(cargo.Item)
               && (!Economy.PartService.OutboundOpen(partService) || (!who.RestrictToTarget && ReferenceEquals(cargo.TakenFrom, station)));

        protected override void Receive(Cargo cargo, Interactor who)
        {
            who.ReturnedHere = true;
            if (!station.PutBack(cargo)) cargo.Release();
        }
    }
}
