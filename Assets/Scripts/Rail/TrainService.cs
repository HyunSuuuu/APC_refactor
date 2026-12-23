using System;
using System.Collections.Generic;
using APC.Data;
using APC.Logistics;
using APC.Site;
using DG.Tweening;
using UnityEngine;

namespace APC.Rail
{
    /// <summary>
    /// 레일을 도는 기차 전부 (전체 맵, Full_설계 3.3): 기관차 + 짐칸(칸마다 상자 8개), 한 방향. 싣거나 내릴 것이 있는 역에만 서고, 역원(`StationCrew`)이 다 나르거나 `StationWait`초가 지나면 떠난다.
    /// 알바는 기차가 지나갈 레일 앞에서 멈춰 기다리고(`KeepClear`), 이미 레일 위에 있으면 기차가 멈춰 준다.
    /// 앞 기차와 차 길이 + 2m를 지킨다. 물리 · Animator 없이 이 Update 하나가 모두 옮기고, 차량은 다시 쓴다.
    /// </summary>
    public sealed class TrainService : MonoBehaviour
    {
        const int BoxesPerCar = 8; // 가로 2 × 세로 2 × 2층
        const float VehicleLength = 2.2f;
        const float VehicleGap = 0.2f;
        const float SafeGap = 2f;
        const float RideHeight = 0.16f;  // 레일 윗면
        const float FloorHeight = 0.55f; // 짐칸 바닥
        const float BoxStep = 0.8f;      // 상자 높이

        sealed class Train
        {
            public float head; // 기관차 앞 끝의 거리
            public float waited; // 역에 선 시간
            public float held;   // 앞의 알바 때문에 멈춘 시간
            public RailStation stop;
            public Transform engine;
            public readonly List<Transform> cars = new();
            public readonly List<(Cargo cargo, RailStation from)> slots = new(); // 짐칸 자리 (빈 자리 = null)
        }

        public static TrainService Instance { get; private set; }

        readonly List<Train> trains = new();
        readonly Stack<Transform> spareEngines = new();
        readonly Stack<Transform> spareCars = new();

        /// <summary>산 기차 수 (0 = 기차가 아직 안 열림) · 기차마다 짐칸 수 · 속도(m/s).</summary>
        public int Owned { get; private set; }
        public int Cars { get; private set; }
        public float Speed { get; private set; }

        /// <summary>그 자리에서 가장 가까운 기관차 (reach m 안). 없으면 null.</summary>
        public Transform EngineNear(Vector3 p, float reach)
        {
            Transform best = null;
            var bestDistance = reach * reach;
            foreach (var train in trains)
            {
                var d = (train.engine.position - p).sqrMagnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = train.engine;
            }
            return best;
        }

        /// <summary>지금 도는 기차 수 (레일이 짧으면 산 것보다 적다).</summary>
        public int Running => trains.Count;

        /// <summary>달리는 기차의 맨 앞 레일 거리와 길이 (미니맵).</summary>
        public IEnumerable<(float head, float length)> Trains
        {
            get { foreach (var train in trains) yield return (train.head, TrainLength); }
        }

        static FullMapConfig Config => FullMap.Instance.Config;
        float TrainLength => (Cars + 1) * (VehicleLength + VehicleGap) - VehicleGap;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake() => Instance = this;

        void Start()
        {
            RailTrack.Instance.Changing += ReturnAll;
            RailTrack.Instance.Changed += Rebuild;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>기차 수 · 짐칸 · 속도를 바꾼다 (랜드마크 구매).</summary>
        public void Configure(int owned, int cars, float speed)
        {
            Owned = owned;
            Cars = cars;
            Speed = speed;
            Rebuild();
        }

        void Rebuild()
        {
            var loop = RailTrack.Instance.Loop;
            var fit = loop == null || Owned == 0 ? 0 : Mathf.Clamp(Mathf.FloorToInt((loop.Length - 1f) / (TrainLength + SafeGap)), 1, Owned);
            while (trains.Count > fit) Remove(trains[^1]);
            while (trains.Count < fit) Add(loop.Length);
            foreach (var train in trains)
            {
                while (train.cars.Count < Cars) train.cars.Add(Take(spareCars, Config.TrainCar));
                while (train.slots.Count < Cars * BoxesPerCar) train.slots.Add(default);
                Place(train, loop);
            }
        }

        /// <summary>가장 넓은 빈틈 가운데에 새 기차를 넣는다.</summary>
        void Add(float length)
        {
            var head = 0f;
            var widest = 0f;
            foreach (var train in trains)
            {
                var gap = GapAhead(train, length);
                if (gap <= widest) continue;
                widest = gap;
                head = train.head + gap * 0.5f;
            }
            trains.Add(new Train { head = Mathf.Repeat(head, length), engine = Take(spareEngines, Config.TrainEngine) });
        }

        void Remove(Train train)
        {
            ReturnLoad(train);
            trains.Remove(train);
            Keep(spareEngines, train.engine);
            foreach (var car in train.cars) Keep(spareCars, car);
        }

        Transform Take(Stack<Transform> spare, GameObject prefab)
        {
            if (spare.Count == 0) return Instantiate(prefab, transform).transform;
            var t = spare.Pop();
            t.gameObject.SetActive(true);
            return t;
        }

        static void Keep(Stack<Transform> spare, Transform t)
        {
            t.gameObject.SetActive(false);
            spare.Push(t);
        }

        // ── 달리기 ───────────────────────────────────────────

        void Update()
        {
            var deltaTime = Time.deltaTime;
            var loop = RailTrack.Instance.Loop;
            if (deltaTime <= 0f || loop == null) return;
            foreach (var train in trains)
            {
                if (train.stop != null && Waits(train, deltaTime)) continue;
                train.stop = null;
                Move(train, loop, deltaTime);
                Place(train, loop);
            }
            KeepClear(loop, deltaTime);
        }

        void Move(Train train, RailLoop loop, float deltaTime)
        {
            var step = Speed * deltaTime;
            if (trains.Count > 1) step = Mathf.Min(step, Mathf.Max(0f, GapAhead(train, loop.Length) - TrainLength - SafeGap));
            if (SomeoneAhead(train, loop.Length) && train.held < HoldLimit)
            {
                train.held += deltaTime;
                return;
            }
            train.held = 0f;
            var middle = TrainLength * 0.5f;
            RailStation stop = null;
            foreach (var station in RailStation.All) // 이번 걸음에 지나는 첫 역
            {
                if (!station.OnRail) continue;
                var ahead = Mathf.Repeat(station.At + middle - train.head, loop.Length); // 기차 가운데가 역 앞에 오게
                if (ahead < 0.001f || ahead > step || !HasWork(train, station)) continue;
                step = ahead;
                stop = station;
            }
            train.head = Mathf.Repeat(train.head + step, loop.Length);
            if (stop == null) return;
            train.stop = stop;
            train.waited = 0f;
        }

        // ── 알바와 부딪히지 않게 (2026-12-22 사용자) ─────────────

        const float HoldLimit = 6f;    // 레일 위 알바를 이만큼(초) 기다려도 안 비키면 지나간다 — 영영 멈추지 않게 `임시`
        const float HoldDistance = 2.5f;
        const float LookAhead = 1f;    // 알바가 레일을 살피는 거리 (m)
        const float CrossTime = 1.6f;  // 알바가 레일을 건너는 시간 (초)
        const float StepAsideTime = 0.6f;
        const float StepAsideSpeed = 4f;
        readonly List<float> onRail = new(); // 지금 레일 위에 있는 알바의 레일 거리

        void KeepClear(RailLoop loop, float deltaTime)
        {
            var length = loop.Length;
            onRail.Clear();
            var track = RailTrack.Instance;
            var workers = Staff.StaffWorker.All;
            for (var i = 0; i < workers.Count; i++)
            {
                var t = workers[i].transform;
                if (track.Near(t.position, out var at))
                {
                    onRail.Add(at);
                    var coming = Blocked(at, length, StepAsideTime);
                    workers[i].WaitForTrain(coming);
                    if (!coming || workers[i].CrowdId < 0) continue;
                    // 레일을 따라 걷던 알바도 가까운 쪽 옆으로 비켜선다
                    loop.Sample(at, out var center, out var rotation);
                    var right = rotation * Vector3.right;
                    var away = Vector3.Dot(t.position - center, right) >= 0f ? right : -right;
                    Staff.StaffNav.Shared.Nudge(workers[i].CrowdId, away * (StepAsideSpeed * deltaTime));
                    continue;
                }
                workers[i].WaitForTrain(track.Near(t.position + t.forward * LookAhead, out at) && Blocked(at, length, CrossTime));
            }
        }

        /// <summary>그 자리에 기차가 있거나 seconds 안에 온다.</summary>
        bool Blocked(float at, float length, float seconds)
        {
            foreach (var train in trains)
            {
                if (Mathf.Repeat(train.head - at, length) < TrainLength + 0.6f) return true;
                if (train.stop == null && Mathf.Repeat(at - train.head, length) < Speed * seconds + 1f) return true;
            }
            return false;
        }

        /// <summary>감시원이 깃발을 드는 때: 기차가 와 있거나 4초 안에 온다.</summary>
        public bool Watched(float at) => Blocked(Mathf.Repeat(at, RailTrack.Instance.Loop.Length), RailTrack.Instance.Loop.Length, 4f);

        bool SomeoneAhead(Train train, float length)
        {
            foreach (var at in onRail) if (Mathf.Repeat(at - train.head, length) < HoldDistance) return true;
            return false;
        }

        /// <summary>앞 기차 머리까지의 거리 (혼자면 한 바퀴).</summary>
        float GapAhead(Train train, float length)
        {
            var gap = length;
            foreach (var other in trains) if (other != train) gap = Mathf.Min(gap, Mathf.Repeat(other.head - train.head, length));
            return gap;
        }

        static void Place(Train train, RailLoop loop)
        {
            var at = train.head - VehicleLength * 0.5f;
            PutOnRail(train.engine, loop, at);
            for (var i = 0; i < train.cars.Count; i++) PutOnRail(train.cars[i], loop, at - (i + 1) * (VehicleLength + VehicleGap));
        }

        static void PutOnRail(Transform t, RailLoop loop, float distance)
        {
            loop.Sample(distance, out var p, out var r);
            p.y = RideHeight;
            t.SetPositionAndRotation(p, r);
        }

        // ── 싣고 내리기 ───────────────────────────────────────

        /// <summary>아직 역에 서 있어야 하는가: 옮길 것이나 하던 일이 남았고 `StationWait`초가 안 지났다.</summary>
        bool Waits(Train train, float deltaTime)
        {
            train.waited += deltaTime;
            var stop = train.stop;
            return stop.isActiveAndEnabled && stop.OnRail && train.waited < Config.StationWait && (HasWork(train, stop) || stop.CrewServing);
        }

        Train At(RailStation station)
        {
            foreach (var train in trains) if (train.stop == station) return train;
            return null;
        }

        /// <summary>이 역에 기차가 서 있는가.</summary>
        public bool StoppedAt(RailStation station) => At(station) != null;

        /// <summary>내릴 상자가 있는 짐칸 (역원마다 다른 칸부터). 없으면 −1.</summary>
        public int CarToUnload(RailStation station, int from)
        {
            if (At(station) is not { } train || !station.Arrivals.HasSpace) return -1;
            for (var k = 0; k < train.cars.Count; k++)
            {
                var car = (from + k) % train.cars.Count;
                if (LeavingFrom(train, station, car) >= 0) return car;
            }
            return -1;
        }

        /// <summary>빈자리가 있는 짐칸 (역원마다 다른 칸부터). 없으면 −1.</summary>
        public int CarToLoad(RailStation station, int from)
        {
            if (At(station) is not { } train) return -1;
            for (var k = 0; k < train.cars.Count; k++)
            {
                var car = (from + k) % train.cars.Count;
                if (EmptySlot(train, car) >= 0) return car;
            }
            return -1;
        }

        public int EmptySlots(RailStation station)
        {
            var n = 0;
            if (At(station) is { } train) foreach (var slot in train.slots) if (slot.cargo == null) n++;
            return n;
        }

        /// <summary>그 짐칸 가운데 — 역 앞에서 레일을 따라간 거리 (기차는 가운데가 역 앞에 오게 선다).</summary>
        public float CarAt(RailStation station, int car) => TrainLength * 0.5f - VehicleLength * 0.5f - (car + 1) * (VehicleLength + VehicleGap);

        /// <summary>그 짐칸에서 이 역에 내릴 상자 하나를 꺼낸다. 없으면 null.</summary>
        public Cargo Unload(RailStation station, int car)
        {
            var train = At(station);
            var i = LeavingFrom(train, station, car);
            if (i < 0) return null;
            var cargo = train.slots[i].cargo;
            train.slots[i] = default;
            return cargo;
        }

        /// <summary>그 짐칸 빈자리에 싣는다 (`CarToLoad`로 확인한 뒤).</summary>
        public void Load(RailStation station, Cargo cargo, int car)
        {
            var train = At(station);
            var slot = EmptySlot(train, car);
            train.slots[slot] = (cargo, station);
            RailStation.MarkTransit();
            var place = slot % BoxesPerCar;
            var t = cargo.transform;
            t.DOKill(); // 손으로 뛰어오르던 중이면
            t.SetParent(train.cars[car], true);
            t.DOLocalJump(new Vector3((place & 1) == 0 ? -0.4f : 0.4f, FloorHeight + place / 4 * BoxStep, (place & 2) == 0 ? 0.5f : -0.5f), 1f, 1, 0.3f);
            t.DOLocalRotateQuaternion(Quaternion.identity, 0.3f);
        }

        static bool HasWork(Train train, RailStation station) => Leaving(train, station) || WantsLoad(train, station);

        const float Linger = 4f; // 이만큼 선 뒤에는 새로 오는 상자 몇 개를 기다리지 않고 떠난다 (초)

        static bool WantsLoad(Train train, RailStation station)
            => HasEmpty(train) && Boarding(station) >= 0 && (train.stop != station || train.waited < Linger || station.Boarding.Items.Count >= Config.StaffCarry);

        /// <summary>서 있는 기차에 실을 상자가 있는가.</summary>
        public bool WantsLoad(RailStation station) => At(station) is { } train && WantsLoad(train, station);

        /// <summary>이 역에 내릴 상자가 있는가. 내리는 자리가 가득이면 아니다 (다음 바퀴에 다시).</summary>
        static bool Leaving(Train train, RailStation station)
        {
            if (!station.Arrivals.HasSpace) return false;
            for (var car = 0; car < train.cars.Count; car++) if (LeavingFrom(train, station, car) >= 0) return true;
            return false;
        }

        static int LeavingFrom(Train train, RailStation station, int car)
        {
            for (var i = car * BoxesPerCar; i < (car + 1) * BoxesPerCar; i++)
            {
                var cargo = train.slots[i].cargo;
                if (cargo != null && RailStation.DestinationOf(cargo.Item, cargo.Origin) == station) return i;
            }
            return -1;
        }

        /// <summary>이 역에서 태울 상자 번호 (먼저 놓인 것부터). 내릴 역이 없거나 가득이면 안 태운다.</summary>
        internal static int Boarding(RailStation station)
        {
            var items = station.Boarding.Items;
            for (var i = 0; i < items.Count; i++)
            {
                var to = RailStation.DestinationOf(items[i].Item, items[i].Origin);
                if (to != null && to != station && to.Arrivals.HasSpace) return i;
            }
            return -1;
        }

        static int EmptySlot(Train train, int car)
        {
            for (var i = car * BoxesPerCar; i < (car + 1) * BoxesPerCar; i++) if (train.slots[i].cargo == null) return i;
            return -1;
        }

        static bool HasEmpty(Train train)
        {
            foreach (var slot in train.slots) if (slot.cargo == null) return true;
            return false;
        }

        /// <summary>실린 상자를 처음 태운 역의 싣는 자리로 돌려놓는다 (그 역이 없으면 가장 가까운 역). 자리가 넘쳐도 받는다.</summary>
        static void ReturnLoad(Train train)
        {
            for (var i = 0; i < train.slots.Count; i++)
            {
                var (cargo, from) = train.slots[i];
                if (cargo == null) continue;
                train.slots[i] = default;
                var home = from != null && from.isActiveAndEnabled ? from : RailStation.Nearest(cargo.transform.position);
                home.Boarding.Store(cargo); // 역은 늘 하나 이상 있다 (마지막 역은 못 치움 — ObjectPlacer)
            }
            train.stop = null;
            RailStation.MarkTransit();
        }

        void ReturnAll()
        {
            foreach (var train in trains) ReturnLoad(train);
        }

        public void ForEachCargo(Action<Cargo> visit)
        {
            foreach (var train in trains)
                foreach (var slot in train.slots) if (slot.cargo != null) visit(slot.cargo);
        }
    }
}
