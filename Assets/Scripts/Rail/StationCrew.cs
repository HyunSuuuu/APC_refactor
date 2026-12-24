using System.Collections.Generic;
using APC.Core;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using UnityEngine;
using VContainer;

namespace APC.Rail
{
    /// <summary>
    /// 역에 딸린 알바 (전체 맵, 2026-12-22 사용자): 역원은 기차 짐칸 ↔ 역 더미 ↔ 분류기를 손으로 나르고, 감시원은 기차가 오면 깃발을 든다.
    /// 고용 명단(`StaffService`)에 없고 일급도 없다 `임시`. 기차 쪽에서는 레일을 따라(`along`), 그 밖에서는 길찾기로 걷는다.
    /// R14: 역이 `Spawn.Instantiate`로 만들어 주입받는다 (원본 정적 TrainService · FullMap), Update는 Ticker로.
    /// </summary>
    public sealed class StationCrew : MonoBehaviour, IUpdate
    {
        TickSlot tick;
        [Inject] void BindTicker(Ticker ticker) => tick.Bind(ticker, this);
        [Inject] TrainService trains;
        [Inject] FullMap fullMap;
        [Inject] SiteGrid siteGrid;

        enum Job { Idle, PickTrain, DropArrivals, PickBoarding, DropTrain, PickArrivals, DropIntake, PickLine, DropBoarding }

        [SerializeField] CarryStack stack;
        [SerializeField, Tooltip("켤 모델 하나를 무작위로")] GameObject[] models;
        [SerializeField, Tooltip("감시원 깃발 — 기차가 오면 세운다")] Transform flag;

        const float Speed = 5f;
        const float HandInterval = 0.12f;
        const float GiveUp = 5f; // 받는 곳이 가득이면 이만큼 기다렸다가 역에 돌려놓는다

        RailStation station;
        int index;
        bool guard;
        Job job;
        float nextHand;
        float waited;
        int car;
        SharedStorage line;
        bool railSide; // 레일과 역 사이에 있다
        bool atGate;   // 승강장 끝에서 기차 쪽으로 들어가는 중
        float along;   // 역 앞에서 레일을 따라간 거리 (m)
        int crowdId = -1;
        Vector3 walkGoal;
        bool walking;

        /// <summary>기차가 기다려 줄 일을 하는 중.</summary>
        public bool ServingTrain => job is Job.PickTrain or Job.PickBoarding or Job.DropTrain;
        public bool Loading => job is Job.PickBoarding or Job.DropTrain;
        public List<Cargo> Held => stack.Items;

        internal void Setup(RailStation owner, int number, bool isGuard)
        {
            station = owner;
            index = number;
            guard = isGuard;
            var pick = isGuard ? 0 : Random.Range(0, models.Length);
            for (var i = 0; i < models.Length; i++) models[i].SetActive(i == pick);
            Visuals.SkinnedCombine.Combine(models[pick]);
            Visuals.BlobShadow.Attach(gameObject, 1.1f);
            flag.gameObject.SetActive(isGuard);
            stack.SetCapacity(fullMap.Config.StaffCarry);
            ToStation();
        }

        /// <summary>역이 옮겨졌거나 레일이 바뀌었다 — 제자리로 (든 상자는 그대로).</summary>
        internal void ToStation()
        {
            railSide = true;
            walking = atGate = false;
            along = HomeAlong;
            transform.position = station.RailSide(along);
            if (job != Job.Idle && stack.Items.Count == 0) job = Job.Idle;
        }

        /// <summary>든 상자를 역에 돌려놓는다 (역을 치울 때).</summary>
        internal void PutBack()
        {
            var to = job is Job.DropArrivals or Job.DropIntake or Job.PickTrain or Job.PickArrivals ? station.Arrivals : station.Boarding;
            while (stack.TakeTopMatching(Any) is { } cargo) to.Store(cargo);
            job = Job.Idle;
            station.MarkTransit();
        }

        static readonly System.Func<Cargo, bool> Any = _ => true;

        float HomeAlong => guard ? station.EndAlong(-1) - 1.2f : station.EndAlong(index % 2 == 0 ? -1 : 1) + (index / 2) * 0.9f;

        void OnDestroy()
        {
            if (crowdId >= 0 && StaffNav.Shared != null) StaffNav.Shared.Release(crowdId);
        }

        void OnEnable() => tick.Start(this);

        void OnDisable() => tick.Stop(this);

        public void OnUpdate()
        {
            if (station == null || Time.deltaTime <= 0f || !station.HasTrack) return;
            if (guard)
            {
                Guard();
                return;
            }
            if (job == Job.Idle) Choose();
            Work();
        }

        void Guard()
        {
            if (!GoAlong(HomeAlong)) return;
            Face(station.RailPoint(along));
            var up = trains.Watched(station.At + along);
            flag.localRotation = Quaternion.RotateTowards(flag.localRotation, Quaternion.Euler(up ? 0f : 100f, 0f, 0f), 360f * Time.deltaTime);
        }

        // ── 일 고르기 ─────────────────────────────────────────

        void Choose()
        {
            waited = 0f;
            if (trains.StoppedAt(station))
            {
                car = trains.CarToUnload(station, index);
                if (car >= 0)
                {
                    job = Job.PickTrain;
                    return;
                }
                if (trains.EmptySlots(station) > station.BeingLoaded && trains.WantsLoad(station))
                {
                    job = Job.PickBoarding;
                    return;
                }
            }
            var sorter = station.NearSorter();
            if (sorter == null) return;
            if (station.FindFor(sorter.Intake) >= 0) job = Job.PickArrivals;
            else if (station.OnRail && station.Boarding.HasSpace && (line = station.LineToBoard(sorter, index)) != null) job = Job.PickLine;
        }

        // ── 일하기 ────────────────────────────────────────────

        void Work()
        {
            switch (job)
            {
                case Job.Idle:
                    if (GoAlong(HomeAlong)) Face(station.RailPoint(along));
                    break;
                case Job.PickTrain:
                    if (!trains.StoppedAt(station)) Next(Job.DropArrivals);
                    else if (GoAlong(trains.CarAt(station, car)) && Ready())
                    {
                        Face(station.RailPoint(along));
                        if (stack.IsFull) Next(Job.DropArrivals);
                        else if (trains.Unload(station, car) is { } cargo) Take(cargo);
                        else if ((car = trains.CarToUnload(station, index)) < 0) Next(Job.DropArrivals);
                    }
                    break;
                case Job.PickBoarding:
                    if (GoAlong(station.PileAlong(station.Boarding)) && Ready())
                    {
                        Face(station.Boarding.transform.position);
                        var i = stack.IsFull || !trains.StoppedAt(station) || trains.EmptySlots(station) <= stack.Items.Count ? -1 : trains.Boarding(station);
                        if (i >= 0) Take(station.Boarding.TakeAt(i));
                        else Next(Job.DropTrain);
                    }
                    break;
                case Job.DropTrain:
                    car = trains.StoppedAt(station) ? trains.CarToLoad(station, index) : -1;
                    if (car < 0) job = Job.DropBoarding;
                    else if (GoAlong(trains.CarAt(station, car)) && Ready())
                    {
                        Face(station.RailPoint(along));
                        trains.Load(station, Give(), car);
                        Finish();
                    }
                    break;
                case Job.DropArrivals:
                    Drop(station.Arrivals, station.Arrivals.HasSpace);
                    break;
                case Job.DropBoarding:
                    Drop(station.Boarding, true);
                    break;
                case Job.PickArrivals:
                    if (GoAlong(station.PileAlong(station.Arrivals)) && Ready())
                    {
                        Face(station.Arrivals.transform.position);
                        var sorter = station.NearSorter();
                        var i = stack.IsFull || sorter == null ? -1 : station.FindFor(sorter.Intake);
                        if (i >= 0) Take(station.Arrivals.TakeAt(i));
                        else Next(Job.DropIntake);
                    }
                    break;
                case Job.DropIntake:
                    var near = station.NearSorter();
                    if (near == null || waited > GiveUp) job = Job.DropArrivals;
                    else if (Walk(Beside(near, near.Intake)) && Ready())
                    {
                        Face(near.Intake.transform.position);
                        if (near.Intake.CanAccept(in stack.Items[^1].Info)) near.Intake.Store(Give());
                        else waited += HandInterval;
                        Finish();
                    }
                    break;
                case Job.PickLine:
                    var from = station.NearSorter();
                    if (from == null) Next(Job.DropBoarding);
                    else if (Walk(Beside(from, line)) && Ready())
                    {
                        Face(line.transform.position);
                        if (!stack.IsFull && station.WouldBoard(line) && line.TakeForShelves() is { } sorted) Take(sorted);
                        else Next(Job.DropBoarding);
                    }
                    break;
            }
        }

        void Drop(SharedStorage pile, bool room)
        {
            if (!GoAlong(station.PileAlong(pile)) || !Ready()) return;
            Face(pile.transform.position);
            if (room) pile.Store(Give());
            Finish();
        }

        void Take(Cargo cargo)
        {
            stack.TryAdd(cargo);
            station.MarkTransit();
        }

        Cargo Give()
        {
            station.MarkTransit();
            return stack.TakeTopMatching(Any);
        }

        /// <summary>집기를 마쳤다 — 든 것이 있으면 놓으러, 없으면 다음 일.</summary>
        void Next(Job drop) => job = stack.Items.Count > 0 ? drop : Job.Idle;

        void Finish()
        {
            if (stack.Items.Count == 0) job = Job.Idle;
        }

        bool Ready()
        {
            if (Time.time < nextHand) return false;
            nextHand = Time.time + HandInterval;
            return true;
        }

        // ── 걷기 ─────────────────────────────────────────────

        /// <summary>기차 쪽에서 레일을 따라 그 자리까지. 바깥에 있으면 승강장 끝을 돌아 들어간다. 닿았으면 true.</summary>
        bool GoAlong(float to)
        {
            if (!railSide)
            {
                var end = station.NearestEnd(transform.position);
                if (!atGate && !Walk(station.End(end))) return false;
                atGate = true;
                if (!Straight(station.RailSide(station.EndAlong(end)))) return false;
                atGate = false;
                railSide = true;
                along = station.EndAlong(end);
            }
            if (Mathf.Abs(to - along) < 0.05f) return true;
            along = Mathf.MoveTowards(along, to, Speed * Time.deltaTime);
            var p = station.RailSide(along);
            Face(p);
            transform.position = p;
            return false;
        }

        /// <summary>역 바깥 자리까지 길찾기로. 닿았으면 true.</summary>
        bool Walk(Vector3 to)
        {
            if (railSide)
            {
                var end = station.NearestEnd(to);
                if (!GoAlong(station.EndAlong(end)) || !Straight(station.End(end))) return false;
                railSide = false;
            }
            var nav = StaffNav.Ensure(siteGrid);
            if (nav == null) return Straight(to);
            if (crowdId < 0) crowdId = nav.Register(transform, Speed);
            if (!walking || (walkGoal - to).sqrMagnitude > 0.01f)
            {
                if ((transform.position - to).sqrMagnitude < 4f) return true; // 길찾기는 가까운 칸에 붙어 딱 닿지 않는다
                walking = true;
                walkGoal = to;
                nav.Warp(crowdId, transform.position);
                if (!nav.SetPath(crowdId, to, Speed)) walking = false;
                return !walking && Straight(to);
            }
            if (nav.Remaining(crowdId) > 0.15f) return false;
            nav.Stop(crowdId);
            walking = false;
            return true;
        }

        bool Straight(Vector3 to)
        {
            if ((transform.position - to).sqrMagnitude < 0.01f) return true;
            Face(to);
            transform.position = Vector3.MoveTowards(transform.position, to, Speed * Time.deltaTime);
            return false;
        }

        void Face(Vector3 to)
        {
            var d = to - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d);
        }

        /// <summary>분류기 더미 바깥쪽 옆자리.</summary>
        static Vector3 Beside(LandmarkSorter sorter, SharedStorage pile)
        {
            var out_ = pile.transform.position - sorter.transform.position;
            out_.y = 0f;
            var p = pile.transform.position + out_.normalized * 1.2f;
            p.y = 0f;
            return p;
        }
    }
}
