using System;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Rail
{
    /// <summary>
    /// 레일을 도는 기차 전부 (전체 맵, GDD 13.1): 기관차 + 짐칸(칸마다 상자 8개), 한 방향. 한 칸에는 한 종류만 싣는다.
    /// 싣거나 내릴 것이 있는 역에만 서고, 사람이 승강장(`PlatformZone`)에서 다 옮기거나 `StationWait`초가 지나면 떠난다.
    /// 알바는 기차가 지나갈 레일 앞에서 멈춰 기다리고(`KeepClear`), 이미 레일 위에 있으면 기차가 멈춰 준다.
    /// 앞 기차와 차 길이 + 2m를 지킨다. 물리 · Animator 없이 이 Update 하나가 모두 옮기고, 차량은 다시 쓴다.
    /// R14: 원본 정적 Instance → 전체 맵 씬 스코프에 등록(`Scene<TrainService>`), 역 · 레일 · 알바 목록 · 내릴 구역(`RailNetwork`)은 주입.
    /// </summary>
    public sealed class TrainService : MonoBehaviour
    {
        [Inject] RailTrack track;
        [Inject] RailNetwork network;
        [Inject] FullMap fullMap;
        [Inject] Data.GameDatabase database;
        [Inject] Registry<RailStation> stations;
        [Inject] Registry<Staff.StaffWorker> workers;
        [Inject] Registry<Interactor> people;

        const int BoxesPerCar = 8; // 가로 2 × 세로 2 × 2층
        const float VehicleLength = 2.2f;
        const float VehicleGap = 0.2f;
        const float SafeGap = 2f;
        const float RideHeight = 0.16f;  // 레일 윗면
        const float FloorHeight = 0.47f; // 짐칸 바닥
        const float BoxScale = 0.62f;    // 짐칸(안쪽 폭 1.02m)에 두 줄로 들어가게 실린 동안만 줄인다 — 내리면 든 사람 · 쌓는 곳이 되돌린다
        const float BoxStep = 0.8f * BoxScale; // 상자 높이
        const float BoxSide = 0.255f, BoxAlong = 0.45f; // 칸 가운데에서 상자까지

        sealed class Train
        {
            public float head; // 기관차 앞 끝의 거리
            public float waited; // 역에 선 시간
            public float held;   // 앞의 알바 때문에 멈춘 시간
            public RailStation stop;
            public Transform engine;
            public readonly List<Transform> cars = new();
            public readonly List<(Cargo cargo, float from)> slots = new(); // 짐칸 자리 (빈 자리 = null) · 실을 때의 `run`
            public float run;  // 달린 거리 (누적)
            public int quota;  // 설 때 기다리던 상자 중 아직 안 실은 몫 — 새로 오는 상자를 끝없이 기다리지 않게
        }

        readonly List<Train> trains = new();
        readonly Stack<Transform> spareEngines = new();
        readonly Stack<Transform> spareCars = new();

        /// <summary>산 기차 수 (0 = 기차가 아직 안 열림) · 기차마다 짐칸 수 · 속도(m/s).</summary>
        public int Owned { get; private set; }
        public int Cars { get; private set; }
        public float Speed { get; private set; }

        /// <summary>지금 도는 기차 수 (레일이 짧으면 산 것보다 적다).</summary>
        public int Running => trains.Count;

        /// <summary>달리는 기차의 맨 앞 레일 거리와 길이 (미니맵).</summary>
        public IEnumerable<(float head, float length)> Trains
        {
            get { foreach (var train in trains) yield return (train.head, TrainLength); }
        }

        FullMapConfig Config => fullMap.Config;
        float TrainLength => (Cars + 1) * (VehicleLength + VehicleGap) - VehicleGap;

        void Start()
        {
            track.Changing += ReturnAll;
            track.Changed += Rebuild;
        }

        void OnDestroy()
        {
            if (track == null) return;
            track.Changing -= ReturnAll;
            track.Changed -= Rebuild;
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
            var loop = track.Loop;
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
            if (spare.Count == 0)
            {
                var made = Spawn.Instantiate(prefab, transform);
                AttachShadow(made);
                Visuals.SizedModel.Attach(made, database, sizes => sizes.Train, made.transform.Find("Art"));
                return made.transform;
            }
            var t = spare.Pop();
            t.gameObject.SetActive(true);
            return t;
        }

        /// <summary>저사양 등급용 블롭 (보통 등급은 실시간 그림자).</summary>
        public static void AttachShadow(GameObject vehicle) => Visuals.BlobShadow.Attach(vehicle, "BlobShadow", new Vector2(2.3f, 2.8f), Vector3.zero);

        static void Keep(Stack<Transform> spare, Transform t)
        {
            t.gameObject.SetActive(false);
            spare.Push(t);
        }

        // ── 달리기 ───────────────────────────────────────────

        void Update()
        {
            var deltaTime = Time.deltaTime;
            var loop = track.Loop;
            if (deltaTime <= 0f || loop == null) return;
            if (rebind) RebindNow();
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
            foreach (var station in stations) // 이번 걸음에 지나는 첫 역
            {
                if (!station.OnRail) continue;
                var ahead = Mathf.Repeat(station.At + middle - train.head, loop.Length); // 기차 가운데가 역 앞에 오게
                if (ahead < 0.001f || ahead > step || UnloadFor(train, station.District, 0f) == 0 && Loadable(train, station) == 0) continue;
                step = ahead;
                stop = station;
            }
            train.head = Mathf.Repeat(train.head + step, loop.Length);
            train.run += step;
            CheckLaps(train, train.run - step, loop.Length);
            if (stop == null) return;
            train.stop = stop;
            train.waited = 0f;
            train.quota = stop.WaitingCount();
        }

        // ── 알바와 부딪히지 않게 (2026-12-22 사용자) ─────────────

        const float HoldLimit = 6f;    // 레일 위 알바를 이만큼(초) 기다려도 안 비키면 지나간다 — 영영 멈추지 않게 `임시`
        const float HoldDistance = 2.5f;
        const float LookAhead = 1f;    // 알바가 레일을 살피는 거리 (m)
        const float CrossTime = 1.6f;  // 알바가 레일을 건너는 시간 (초)
        const float StepAsideTime = 0.6f;
        const float StepAsideSpeed = 4f;
        const float AsidePatience = 0.3f; // 돌아가다 스치는 것은 봐준다 — 이만큼 밀리고도 못 지나가면 서서 기다린다 (초) `임시`
        const float AsideReach = 3f;   // 비켜선 자리로 보는 거리 — 손으로 옮긴 알바는 기다리지 않는다 (m)
        readonly List<float> onRail = new(); // 지금 레일 위에 있는 알바의 레일 거리

        void KeepClear(RailLoop loop, float deltaTime)
        {
            var length = loop.Length;
            onRail.Clear();
            for (var i = 0; i < workers.Count; i++)
            {
                var t = workers[i].transform;
                if (track.Near(t.position, out var at))
                {
                    onRail.Add(at);
                    var coming = Blocked(at, length, StepAsideTime);
                    workers[i].WaitForTrain(coming);
                    if (!coming || workers[i].CrowdId < 0) continue;
                    if (!workers[i].BesideTrain || (workers[i].AsideTime += deltaTime) > AsidePatience) workers[i].AsideAt = at;
                    // 레일을 따라 걷던 알바도 가까운 쪽 옆으로 비켜선다
                    loop.Sample(at, out var center, out var rotation);
                    var right = rotation * Vector3.right;
                    var away = Vector3.Dot(t.position - center, right) >= 0f ? right : -right;
                    Staff.StaffNav.Shared.Nudge(workers[i].CrowdId, away * (StepAsideSpeed * deltaTime));
                    continue;
                }
                // 비켜섰으면 그 기차가 떠날 때까지 선다 — 길이 레일 위로 이어지면 들어갔다 밀려나기를 되풀이했다 (제자리걸음, 2026-12-30)
                if (workers[i].AsideAt is { } aside)
                {
                    loop.Sample(aside, out var center, out _);
                    if ((center - t.position).sqrMagnitude < AsideReach * AsideReach && Blocked(aside, length, StepAsideTime))
                    {
                        workers[i].WaitForTrain(true);
                        continue;
                    }
                    workers[i].AsideAt = null;
                    if (workers[i].GoingAround) workers[i].RefreshPath(); // 돌아갈 기차가 없다 → 원래 목적지로
                }
                if (!workers[i].BesideTrain) workers[i].AsideTime = 0f;
                var blocked = !workers[i].BesideTrain && track.Near(t.position + t.forward * LookAhead, out at) && Blocked(at, length, CrossTime);
                if (blocked && !workers[i].GoingAround && workers[i].Heading is { } goal && TryGoAround(loop, at, t.position, goal, out var near, out var far))
                {
                    workers[i].GoAround(near, far);
                    blocked = !workers[i].GoingAround;
                }
                workers[i].WaitForTrain(blocked);
            }
        }

        const float AroundSide = 2.6f; // 돌아가는 길목: 레일 가운데에서 옆으로 (m)
        const float AroundEnd = 1.5f;  // 기차 끝에서 더 나간 거리 (m)
        const float AroundSpeed = 3f;  // 돌아갈지 정할 때 어림잡는 걸음 (m/s)

        /// <summary>역에 선 기차가 막았고 목적지가 건너편이면, 떠나기 전에 닿는 가까운 끝의 길목 두 곳(이쪽 · 건너편).</summary>
        bool TryGoAround(RailLoop loop, float at, Vector3 from, Vector3 goal, out Vector3 near, out Vector3 far)
        {
            near = far = default;
            loop.Sample(at, out var center, out var rotation);
            var right = rotation * Vector3.right;
            var side = Mathf.Sign(Vector3.Dot(from - center, right));
            if (side * Vector3.Dot(goal - center, right) > 0f) return false;
            foreach (var train in trains)
            {
                var toHead = Mathf.Repeat(train.head - at, loop.Length);
                if (train.stop == null || toHead >= TrainLength + 0.6f) continue;
                var ahead = toHead + AroundEnd;
                var back = TrainLength - toHead + AroundEnd;
                var reach = (Config.StationWait - train.waited) * AroundSpeed;
                for (var turn = 0; turn < 2; turn++)
                {
                    var forward = ahead <= back == (turn == 0); // 가까운 끝부터
                    if ((forward ? ahead : back) > reach) continue;
                    var end = Mathf.Repeat(at + (forward ? ahead : -back), loop.Length);
                    if (Blocked(end, loop.Length, CrossTime)) continue;
                    loop.Sample(end, out center, out rotation);
                    var offset = rotation * Vector3.right * (side * AroundSide);
                    (near, far) = (center + offset, center - offset);
                    return true;
                }
                return false;
            }
            return false;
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
        public bool Watched(float at) => Blocked(Mathf.Repeat(at, track.Loop.Length), track.Loop.Length, 4f);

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

        readonly List<BoxKind?> kinds = new();
        readonly List<int> free = new();

        /// <summary>아직 역에 서 있어야 하는가: 내릴 것이나 실을 몫이 남았고 `StationWait`초가 안 지났다.</summary>
        bool Waits(Train train, float deltaTime)
        {
            train.waited += deltaTime;
            var stop = train.stop;
            return stop.isActiveAndEnabled && stop.OnRail && !TrainRules.Leaves(train.waited, Config.StationWait, UnloadFor(train, stop.District, 0f), Mathf.Min(train.quota, Loadable(train, stop)), UnloadFor(train, stop.District, track.Loop.Length)); // 한 바퀴를 놓친 상자는 이번에도 못 내리면 두 바퀴를 돈다 → 두 배까지 기다린다
        }

        /// <summary>이 구역에 지금 내릴 수 있는 상자 수 (놓을 자리가 없는 칸은 뺌). ridden = 이만큼 실려 달린 상자만.</summary>
        int UnloadFor(Train train, int district, float ridden)
        {
            var n = 0;
            for (var car = 0; car < train.cars.Count; car++)
            {
                var checkedRoom = false; // 한 칸은 한 종류라 한 번만 묻는다
                for (var i = car * BoxesPerCar; i < (car + 1) * BoxesPerCar; i++)
                {
                    var (cargo, from) = train.slots[i];
                    if (cargo == null || cargo.District != district || train.run - from < ridden) continue;
                    if (!checkedRoom && !network.RoomNow(cargo.Info)) break;
                    checkedRoom = true;
                    n++;
                }
            }
            return n;
        }

        Train At(RailStation station)
        {
            foreach (var train in trains) if (train.stop == station) return train;
            return null;
        }

        /// <summary>이 역에 기차가 서 있는가.</summary>
        public bool StoppedAt(RailStation station) => At(station) != null;

        /// <summary>짐칸마다 실린 종류(빈 칸 = null)와 빈자리.</summary>
        void ReadCars(Train train)
        {
            kinds.Clear();
            free.Clear();
            for (var car = 0; car < train.cars.Count; car++)
            {
                BoxKind? kind = null;
                var empty = 0;
                for (var i = car * BoxesPerCar; i < (car + 1) * BoxesPerCar; i++)
                {
                    if (train.slots[i].cargo is { } cargo) kind = BoxKind.Of(cargo.Item, cargo.Origin);
                    else empty++;
                }
                kinds.Add(kind);
                free.Add(empty);
            }
        }

        /// <summary>이 역에서 지금 실을 수 있는 수: 기다리는 상자를 종류별로, 그 종류가 들어갈 칸의 빈자리까지.</summary>
        int Loadable(Train train, RailStation station)
        {
            var waiting = station.CollectWaiting();
            if (waiting.Count == 0) return 0;
            ReadCars(train);
            var n = 0;
            foreach (var (kind, count) in waiting)
            {
                var room = 0;
                for (var i = 0; i < kinds.Count; i++) if (kinds[i] is not { } loaded || loaded.Equals(kind)) room += free[i];
                n += Mathf.Min(count, room);
            }
            return n;
        }

        static int CountFor(Train train, int district)
        {
            var n = 0;
            foreach (var slot in train.slots) if (slot.cargo != null && slot.cargo.District == district) n++;
            return n;
        }

        const float Soon = 15f; // 알바가 다른 구역에서 걸어가 맞이할 시간 (초) `임시`

        /// <summary>그 구역 역에 서 있거나 `Soon`초 안에 닿을 기차에서 거기 내릴 상자 수.</summary>
        internal int SoonFor(int district)
        {
            var n = 0;
            foreach (var train in trains)
                foreach (var station in stations)
                {
                    if (!station.OnRail || station.District != district || train.stop != station && Mathf.Repeat(station.At - train.head, track.Loop.Length) > Speed * Soon) continue;
                    n += CountFor(train, district);
                    break;
                }
            return n;
        }

        /// <summary>그 구역에 내릴 상자 수 (기차 전부).</summary>
        internal int CountFor(int district)
        {
            var n = 0;
            foreach (var train in trains) n += CountFor(train, district);
            return n;
        }

        /// <summary>그 구역에 내릴 그 종류 상자 수 (기차 전부).</summary>
        internal int CountBound(int district, BoxKind kind)
        {
            var n = 0;
            foreach (var train in trains)
                foreach (var slot in train.slots)
                    if (slot.cargo != null && slot.cargo.District == district && BoxKind.Of(slot.cargo.Item, slot.cargo.Origin).Equals(kind)) n++;
            return n;
        }

        /// <summary>서 있는 기차에 그 상자를 실을 수 있는가 (받을 구역 · 같은 종류 칸).</summary>
        public bool CanLoad(RailStation station, Cargo cargo) => CanLoad(station, cargo.Info);

        /// <summary>더미에 데이터로 있는 상자도 (점검 · R9 더미).</summary>
        public bool CanLoad(RailStation station, in CargoInfo cargo)
        {
            if (At(station) is not { } train || !station.Boards(in cargo)) return false;
            ReadCars(train);
            return TrainRules.CarFor(kinds, free, BoxKind.Of(cargo.Item, cargo.Origin)) >= 0;
        }

        /// <summary>싣는다 (`CanLoad`로 확인한 뒤). 내릴 구역은 이 순간 정한다.</summary>
        public void Load(RailStation station, Cargo cargo)
        {
            var train = At(station);
            ReadCars(train);
            var car = TrainRules.CarFor(kinds, free, BoxKind.Of(cargo.Item, cargo.Origin));
            var slot = car * BoxesPerCar;
            while (train.slots[slot].cargo != null) slot++;
            var to = network.DistrictFor(cargo.Item, cargo.Origin);
            cargo.District = to != 0 ? to : network.RouteOf(cargo.Item, cargo.Origin); // 방금 걸어온 사람이 마지막 자리를 채웠으면 `Boards`가 본 곳으로 — 0이면 아무도 못 내린다
            train.slots[slot] = (cargo, train.run);
            train.quota--;
            network.MarkTransit();
            var place = slot % BoxesPerCar;
            var t = cargo.transform;
            t.DOKill(); // 손으로 뛰어오르던 중이면
            t.SetParent(train.cars[car], true);
            t.DOLocalJump(new Vector3((place & 1) == 0 ? -BoxSide : BoxSide, FloorHeight + place / 4 * BoxStep, (place & 2) == 0 ? BoxAlong : -BoxAlong), 1f, 1, 0.3f);
            t.DOLocalRotateQuaternion(Quaternion.identity, 0.3f);
            t.DOScale(BoxScale, 0.3f);
        }

        /// <summary>서 있는 기차에 이 역 구역에서 내릴 상자가 있는가. who가 알바면 놓을 자리가 지금 있는 것만.</summary>
        public bool HasFor(RailStation station, Interactor who = null) => At(station) is { } train && FindFor(train, station, station.transform.position, who) >= 0;

        /// <summary>near에서 가장 가까운 칸부터 하나 내린다. 없으면 null.</summary>
        public Cargo Unload(RailStation station, Vector3 near, Interactor who = null)
        {
            if (At(station) is not { } train) return null;
            var i = FindFor(train, station, near, who);
            if (i < 0) return null;
            var cargo = train.slots[i].cargo;
            train.slots[i] = default;
            cargo.RodeTrain = true;
            network.MarkTransit();
            return cargo;
        }

        int FindFor(Train train, RailStation station, Vector3 near, Interactor who)
        {
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = train.slots.Count - 1; i >= 0; i--) // 위층부터
            {
                var cargo = train.slots[i].cargo;
                if (cargo == null || cargo.District != station.District || who != null && !who.CanPickOrigin(cargo.Origin)) continue;
                var distance = (train.cars[i / BoxesPerCar].position - near).sqrMagnitude;
                if (distance >= bestDistance || who != null && who.RestrictToTarget && !network.RoomNow(cargo.Info)) continue;
                best = i;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>실린 채 두 바퀴 넘게 돈 상자 수 (누적, 점검용).</summary>
        public int OverTwoLaps { get; private set; }

        /// <summary>한 바퀴 돌 때까지 못 내린 상자는 그 구역이 찬 것 — 다른 구역에 자리가 있으면 바꾼다.</summary>
        void CheckLaps(Train train, float before, float length)
        {
            for (var i = 0; i < train.slots.Count; i++)
            {
                var (cargo, from) = train.slots[i];
                if (cargo == null || (int)((train.run - from) / length) == (int)((before - from) / length)) continue;
                if ((int)((train.run - from) / length) == 2) OverTwoLaps++;
                var to = network.DistrictFor(cargo.Item, cargo.Origin);
                if (to == 0) continue;
                cargo.District = to;
                network.MarkTransit();
            }
        }

        bool rebind;

        /// <summary>역이 옮겨지거나 없어졌다 — 내릴 역이 없어진 상자의 구역을 다시 정한다 (다음 움직임 때, 역이 모두 자리를 잡은 뒤).</summary>
        internal void Rebind() => rebind = true;

        void RebindNow()
        {
            rebind = false;
            foreach (var train in trains)
                for (var i = 0; i < train.slots.Count; i++)
                {
                    var cargo = train.slots[i].cargo;
                    if (cargo == null || network.HasStop(cargo.District)) continue;
                    cargo.District = 0;
                    cargo.District = network.DistrictFor(cargo.Item, cargo.Origin);
                    if (cargo.District != 0) continue;
                    train.slots[i] = default;
                    network.HomeOf(cargo).Store(cargo);
                }
            foreach (var who in people)
                if (who.Stack != null)
                    foreach (var cargo in who.Stack.Items) if (cargo.District != 0 && !network.HasStop(cargo.District)) cargo.District = 0;
            network.MarkTransit();
        }

        /// <summary>실린 상자를 나온 자리(투입구 · 색 자리)로 돌려놓는다. 자리가 넘쳐도 받는다.</summary>
        void ReturnLoad(Train train)
        {
            for (var i = 0; i < train.slots.Count; i++)
            {
                var cargo = train.slots[i].cargo;
                if (cargo == null) continue;
                train.slots[i] = default;
                network.HomeOf(cargo).Store(cargo);
            }
            train.stop = null;
            network.MarkTransit();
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

        /// <summary>두 종류가 섞인 칸 수 (늘 0이어야 한다, 점검용).</summary>
        public int MixedCars
        {
            get
            {
                var n = 0;
                foreach (var train in trains)
                    for (var car = 0; car < train.cars.Count; car++)
                    {
                        BoxKind? first = null;
                        for (var i = car * BoxesPerCar; i < (car + 1) * BoxesPerCar; i++)
                        {
                            if (train.slots[i].cargo is not { } cargo) continue;
                            var kind = BoxKind.Of(cargo.Item, cargo.Origin);
                            if (first is { } other && !other.Equals(kind))
                            {
                                n++;
                                break;
                            }
                            first = kind;
                        }
                    }
                return n;
            }
        }
    }
}
