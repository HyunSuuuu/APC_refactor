using APC.Rail;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>발표용 알바(`TeamCrew`)의 걷기: 길찾기로 걷고, 기차가 오면 레일 앞에서 기다린다.
    /// R14: 부지 · 레일 · 기차는 주인이 주입받아 넘긴다 (원본 정적 Instance). 레일이 없는 씬이면 track · trains = null.</summary>
    sealed class ShowWalker
    {
        readonly Transform body;
        readonly Site.SiteGrid grid;
        readonly RailTrack track;
        readonly TrainService trains;

        public ShowWalker(Transform body, Site.SiteGrid grid, RailTrack track, TrainService trains)
        {
            this.body = body;
            this.grid = grid;
            this.track = track;
            this.trains = trains;
        }

        /// <summary>걸을 수 있는 가장 가까운 바닥.</summary>
        public static Vector3 Ground(Site.SiteGrid grid, Vector3 p)
        {
            p.y = 0f;
            var nav = StaffNav.Ensure(grid);
            return nav != null && nav.TrySnap(p, out var snapped) ? snapped : p;
        }
    }
}
