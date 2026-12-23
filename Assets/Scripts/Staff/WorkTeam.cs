using System.Collections.Generic;
using APC.Site;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 함께 다니는 한 조 (`TeamShow`). 일하는 조 · 설비 전문가는 집는 곳과 놓는 곳을 한 명씩 끊임없이 오가고, 나머지는 함께 줄지어 다닌다. 머무는 시간이 다 되면 나간다.
    /// 맨 앞 한 명이 구역 색 깃발을 든다.
    /// </summary>
    sealed class WorkTeam
    {
        /// <summary>일 · 교육 · 휴식 · 설비 전문가 · 매니저(조들을 돌아봄).</summary>
        public enum Duty { Work, Lesson, Rest, Pro, Manager }

        const float StepGap = 0.35f;   // 줄지어 걷게 한 명씩 늦게 출발
        const float RouteTime = 25f;   // 이만큼 나르면 다른 물건으로 `임시`
        const float WalkLimit = 40f;   // 못 온 사람이 있어도 이만큼 지나면 시작

        readonly TeamShow show;
        readonly float stay;
        float leaveAt = float.MaxValue;
        float until;
        bool busy;
        bool hurry; // 급한 일: 첫 자리까지 달린다
        int step;
        (Vector3 from, Vector3 to) route;

        public readonly int Zone;
        public readonly Duty Job;
        public readonly List<TeamCrew> Crew;
        /// <summary>쉬러 간 사람 수.</summary>
        public int Away;
        public Vector3 Spot { get; private set; }
        public bool Leaving { get; private set; }
        public bool Gone => Crew.Count == 0 && (Leaving || Away == 0);

        /// <summary>stay = 첫 자리에 닿은 뒤 머무는 시간(초). hurry = 급한 일이라 구역 건물 앞으로 달려간다.</summary>
        public WorkTeam(TeamShow show, int zone, Duty job, List<TeamCrew> crew, float stay, bool hurry = false)
        {
            this.show = show;
            this.stay = stay;
            this.hurry = hurry;
            Zone = zone;
            Job = job;
            Crew = crew;
            foreach (var one in crew)
            {
                one.Loaded = false;
                one.DoneAt = 0f;
            }
            RefreshFlag();
            Next();
        }

        /// <summary>물건 사이를 오가며 일하는 조.</summary>
        bool Hauls => Job is Duty.Work or Duty.Pro;

        public void RefreshFlag()
        {
            var color = show.Zones[Zone].color;
            for (var i = 0; i < Crew.Count; i++)
            {
                Crew[i].SetFlag(i == 0 && Job != Duty.Manager ? color : (Color?)null);
                Crew[i].SetDisc(show.Disc(color));
            }
        }

        Vector3 Place(int i) => Job switch
        {
            Duty.Rest => Ring(step * 0.7f + i * Mathf.PI * 2f / Crew.Count),  // 연못 둘레에 빙 둘러앉는다
            Duty.Lesson => Ring(step * 1.3f - i * 0.28f),                     // 교육장을 줄지어 돈다
            _ => Spot + (Crew.Count == 1 ? Vector3.zero : FanSectors.Direction(i * Mathf.PI * 2f / Crew.Count + step) * 1.6f),
        };

        Vector3 Ring(float angle) => show.Zones[Zone].at + FanSectors.Direction(angle) * 4.6f;

        void Next()
        {
            step++;
            busy = false;
            if (Hauls)
            {
                NewRoute();
                if (hurry) route.from = show.UrgentSpot(Zone);
                for (var i = 0; i < Crew.Count; i++) Send(i);
                return;
            }
            until = Time.time + WalkLimit;
            Spot = Job switch { Duty.Rest or Duty.Lesson => show.Zones[Zone].at, _ => show.TeamToVisit(Zone) };
            for (var i = 0; i < Crew.Count; i++) Send(i);
        }

        void NewRoute()
        {
            route = show.NewRoute(Zone);
            Spot = route.to;
            until = Time.time + RouteTime;
        }

        void Haul(int i)
        {
            var crew = Crew[i];
            var zone = show.Zones[Zone];
            var cart = i == 1 ? zone.cart : null;
            var box = crew.Loaded ? zone.box : null;
            crew.Push(cart, cart != null ? box : null);
            crew.Hold(cart == null ? box : null);
            crew.DoneAt = 0f;
            var along = route.to - route.from;
            var side = Vector3.Cross(Vector3.up, along.normalized) * ((i - 1.5f) * 1.1f); // 오가는 줄이 겹치지 않게 옆으로 벌린다
            var goal = crew.Loaded ? route.to : route.from;
            crew.Look = goal + (crew.Loaded ? along : -along).normalized * 2f + side;
            crew.Go(goal + side, busy ? 0f : i * StepGap, hurry);
        }

        /// <summary>닿은 사람부터 집거나 놓고, 바로 반대쪽으로 간다.</summary>
        void TickHaul()
        {
            for (var i = 0; i < Crew.Count; i++)
            {
                var crew = Crew[i];
                if (!crew.Arrived) continue;
                if (crew.DoneAt <= 0f)
                {
                    if (!busy)
                    {
                        busy = true;
                        hurry = false;
                        leaveAt = Time.time + stay;
                        show.Reached(this);
                    }
                    crew.Hold(null);
                    crew.Do(TeamCrew.Pose.Pack, crew.Look);
                    crew.DoneAt = Time.time + (Job == Duty.Pro && crew.Loaded ? Random.Range(5f, 8f) : Random.Range(1f, 1.8f)); // 고치는 일은 오래
                }
                else if (Time.time >= crew.DoneAt)
                {
                    crew.Loaded = !crew.Loaded;
                    if (!crew.Loaded && Time.time >= until) NewRoute();
                    Haul(i);
                }
            }
            if (Time.time >= leaveAt) Leave();
        }

        void Send(int i)
        {
            if (Hauls)
            {
                Haul(i);
                return;
            }
            var zone = show.Zones[Zone];
            Crew[i].Push(null);
            Crew[i].Hold(Job == Duty.Lesson && zone.box != null && (i + step) % 2 == 0 ? zone.box : null); // 번갈아 든다
            Crew[i].Go(Place(i), i * StepGap);
        }

        public void Tick()
        {
            if (Leaving)
            {
                for (var i = Crew.Count - 1; i >= 0; i--)
                {
                    if (!Crew[i].Arrived) continue;
                    var crew = Crew[i];
                    Crew.RemoveAt(i);
                    show.Dismiss(crew, Job);
                }
                return;
            }
            if (Hauls)
            {
                TickHaul();
                return;
            }
            if (!busy)
            {
                if (Time.time < until && !Crew.TrueForAll(c => c.Arrived)) return;
                busy = true;
                if (leaveAt == float.MaxValue) leaveAt = Time.time + stay;
                until = Time.time + Random.Range(4f, 7f);
                for (var i = 0; i < Crew.Count; i++)
                {
                    if (!Crew[i].Arrived) continue;
                    Crew[i].Hold(null);
                    var pose = Job switch { Duty.Rest => TeamCrew.Pose.Sit, Duty.Manager => TeamCrew.Pose.None, _ => TeamCrew.Pose.Pack };
                    Crew[i].Do(pose, Spot);
                }
                return;
            }
            if (Time.time < until) return;
            if (Time.time >= leaveAt) Leave();
            else Next();
        }

        /// <summary>일 · 휴식을 마치면 바깥쪽으로 나가고, 교육을 마치면 사장실로 돌아온다. 쉬던 사람은 원래 조가 남아 있으면 그리로.</summary>
        public void Leave()
        {
            if (Leaving) return;
            Leaving = true;
            for (var i = Crew.Count - 1; i >= 0; i--)
            {
                var crew = Crew[i];
                if (Job != Duty.Rest || crew.Home == null) continue;
                var home = crew.Home;
                crew.Home = null;
                home.Away--;
                if (home.Leaving) continue;
                Crew.RemoveAt(i);
                show.Rested(crew);
                crew.Loaded = false;
                home.Crew.Add(crew);
                home.Send(home.Crew.Count - 1);
                home.RefreshFlag();
            }
            var door = Job == Duty.Lesson ? show.Door(Zone) : show.Exit(Zone);
            for (var i = 0; i < Crew.Count; i++)
            {
                show.ClearTired(Crew[i]); // 퇴근하는 사람은 휴식 요청에서 뺀다
                Crew[i].Hold(null);
                Crew[i].Push(null);
                Crew[i].Go(door, i * StepGap);
            }
        }
    }
}
