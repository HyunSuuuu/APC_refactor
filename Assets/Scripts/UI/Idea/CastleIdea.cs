using System.Collections;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Orders;
using APC.Site;
using APC.Staff;
using APC.Workshop;
using R3;
using UnityEngine;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 성 맵(`NewGame`)의 아이디어 화면 뒤 (2026-12-25): 장소 = 하차 · 보관 · 상차 + 열린 큰 냉장고 · 온장고.
    /// 성장 카드는 성을 키울 때마다 · 큰 주문을 다 채울 때마다 한 장 `임시` — 이 맵은 레벨을 처음부터 끝까지 올려 두어 레벨업이 없다.
    /// </summary>
    public sealed class CastleIdea : IdeaStage
    {
        [Inject] SiteExpansion expansion;
        [Inject] CannonShow show;
        [Inject] StaffService staff;
        [Inject] OrderService orders;
        [Inject] GrowthPerks perks;
        [Inject] Toasts toasts;
        [Inject] Wallet wallet;
        [Inject] Registry<StationWeb> webs;
        [Inject] Registry<TrainingRoom> rooms;

        readonly List<Place> places = new();

        IEnumerator Start()
        {
            yield return new WaitUntil(() => show.Running); // 시작 배치(`FullMapStart`)가 끝난 뒤
            expansion.Stage.Skip(1).Subscribe(stage => Grant($"성 {stage}단계")).AddTo(this);
            orders.OnRemoved.Subscribe(order => { if (order.Big && order.IsFulfilled) Grant("큰 주문 성공"); }).AddTo(this);
            Ready = true;
        }

        void Grant(string why)
        {
            perks.Grant();
            toasts.Show(ToastKind.Info, $"{why} — 성장 카드를 한 장 고르세요");
        }

        public override IReadOnlyList<Place> Places
        {
            get
            {
                places.Clear();
                places.Add(new Place(StaffRole.Unload));
                places.Add(new Place(StaffRole.Sort));
                places.Add(new Place(StaffRole.Pick));
                foreach (var web in webs) places.Add(new Place(StaffRole.Fresh, web));
                return places;
            }
        }

        public override int Count(Place place) => place.Web != null ? staff.CountWeb(place.Web) : staff.CountRole(place.Role);

        public override int FreeSeats(Place place) => Mathf.Max(0, (place.Web != null ? staff.WebSlots : staff.SlotCount(place.Role)) - Count(place));

        public override bool FillSeat(Place place)
        {
            var before = Count(place);
            staff.SetHeadcount(place.Role, before + 1, place.Web);
            return Count(place) > before;
        }

        public override bool Move(StaffWorker worker, Place place) => FreeSeats(place) > 0 && staff.MoveTo(worker, place.Role, place.Web);

        public override TrainingRoom Room => rooms.Count > 0 ? rooms[0] : null;
        public override string NoRoom => "아직 교육장이 없어요. 저금통에 돈을 모아 성을 2단계로 키우면 생겨요.";
    }
}
