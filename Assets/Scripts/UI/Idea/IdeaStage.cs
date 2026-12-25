using System.Collections.Generic;
using APC.Data;
using APC.Staff;
using APC.Workshop;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 아이디어 화면(`IdeaHud`)이 묻는 것 — 씬마다 장소 · 자리 · 채우기 규칙이 다르다: 시연 부지 `IdeaDemo`, 성 맵 `CastleIdea`.
    /// </summary>
    public abstract class IdeaStage : MonoBehaviour
    {
        /// <summary>알바가 일하는 곳 하나. 거미줄 작업장은 냉장고 · 온장고가 따로라 `Web`까지 본다.</summary>
        public readonly struct Place
        {
            public readonly StaffRole Role;
            public readonly StationWeb Web;
            public Place(StaffRole role, StationWeb web = null) => (Role, Web) = (role, web);

            public string Name => Web != null ? Web.DisplayName : StaffRules.PlaceName(Role);
            public bool Has(StaffWorker worker) => worker.Role == Role && worker.Web == Web;
        }

        /// <summary>준비가 끝났다 (끝나야 화면이 뜬다).</summary>
        public bool Ready { get; protected set; }

        /// <summary>지금 열린 장소들.</summary>
        public abstract IReadOnlyList<Place> Places { get; }

        /// <summary>그 장소의 남은 자리.</summary>
        public abstract int FreeSeats(Place place);

        public abstract int Count(Place place);

        /// <summary>빈자리 하나 채우기 — 특성을 갖고 나오기도 한다. 못 채우면 false.</summary>
        public abstract bool FillSeat(Place place);

        /// <summary>일하던 알바를 그 장소로 옮긴다.</summary>
        public abstract bool Move(StaffWorker worker, Place place);

        public abstract TrainingRoom Room { get; }

        /// <summary>교육장이 아직 없을 때 하는 말.</summary>
        public abstract string NoRoom { get; }
    }
}
