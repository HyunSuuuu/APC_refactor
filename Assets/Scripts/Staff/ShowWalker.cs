using APC.Rail;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>발표용 알바(`CannonCrew` · `TeamCrew`)의 걷기: 길찾기로 걷고, 기차가 오면 레일 앞에서 기다린다.
    /// R14: 부지 · 레일 · 기차는 주인이 주입받아 넘긴다 (원본 정적 Instance). 레일이 없는 씬이면 track · trains = null.</summary>
    sealed class ShowWalker
    {
        readonly Transform body;
        readonly Site.SiteGrid grid;
        readonly RailTrack track;
        readonly TrainService trains;
        int crowdId = -1;
        bool walking;
        bool paused;
        float since;

        public ShowWalker(Transform body, Site.SiteGrid grid, RailTrack track, TrainService trains)
        {
            this.body = body;
            this.grid = grid;
            this.track = track;
            this.trains = trains;
        }

        public Vector3 Ground(Vector3 p) => Ground(grid, p);

        /// <summary>걸을 수 있는 가장 가까운 바닥.</summary>
        public static Vector3 Ground(Site.SiteGrid grid, Vector3 p)
        {
            p.y = 0f;
            var nav = StaffNav.Ensure(grid);
            return nav != null && nav.TrySnap(p, out var snapped) ? snapped : p;
        }

        /// <summary>매 프레임 부른다. 닿았거나 길이 없으면 true.</summary>
        public bool Walk(Vector3 goal, float speed)
        {
            var nav = StaffNav.Ensure(grid);
            if (nav == null) return true;
            if (crowdId < 0) crowdId = nav.Register(body, speed);
            if (!walking)
            {
                nav.Warp(crowdId, Ground(body.position));
                if (!nav.SetPath(crowdId, Ground(goal), speed)) return true;
                walking = true;
                since = Time.time;
                return false;
            }
            WaitForTrain(nav);
            if (nav.Remaining(crowdId) > 0.2f && Time.time - since < 60f) return false;
            Stop();
            return true;
        }

        public void Stop()
        {
            if (!walking) return;
            walking = false;
            if (StaffNav.Shared == null) return;
            SetPaused(StaffNav.Shared, false);
            StaffNav.Shared.Stop(crowdId);
        }

        /// <summary>사라질 때: 길찾기 명단에서 뺀다. 다시 걸으면 새로 들어간다.</summary>
        public void Release()
        {
            Stop();
            if (crowdId >= 0 && StaffNav.Shared != null) StaffNav.Shared.Release(crowdId);
            crowdId = -1;
        }

        /// <summary>레일을 밟기 직전이고 기차가 오면 멈춘다.</summary>
        void WaitForTrain(StaffNav nav)
        {
            SetPaused(nav, track != null && track.Loop != null && !track.Near(body.position, out _)
                && track.Near(body.position + body.forward * 1.2f, out var at) && trains != null && trains.Watched(at));
        }

        void SetPaused(StaffNav nav, bool value)
        {
            if (paused == value) return;
            paused = value;
            nav.Pause(crowdId, value);
        }
    }
}
