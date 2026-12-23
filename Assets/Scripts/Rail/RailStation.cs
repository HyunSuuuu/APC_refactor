using System.Collections.Generic;
using APC.Data;
using APC.Logistics;
using APC.Site;
using UnityEngine;

namespace APC.Rail
{
    /// <summary>
    /// 역 (전체 맵, Full_설계 3.2): 레일 옆 1m 안에 놓는 승강장. 싣는 자리(`boarding`)와 내리는 자리(`arrivals`)가 있다.
    /// 싣고 내리기와 3m 안 분류기로 옮기기는 역에 딸린 역원(`StationCrew`)이 손으로 한다 (2026-12-22, 옛: 자동).
    /// 레일을 바꿔 1m 밖이 되면 쉬는 역 — 남은 상자는 내리는 자리로 옮겨 사람이 나른다.
    /// </summary>
    public sealed class RailStation : MonoBehaviour
    {
        [SerializeField, Tooltip("싣는 자리 (StationIn)")] SharedStorage boarding;
        [SerializeField, Tooltip("내리는 자리 (StationOut)")] SharedStorage arrivals;

        /// <summary>레일과 이만큼(m) 안이어야 한다.</summary>
        public const float RailReach = 1f;
        const float SorterReach = 3f;
        const float TransferInterval = 0.1f;
        const float CrewOffset = 1.25f; // 레일 가운데에서 역원이 걷는 줄까지 (m) — 기차와 승강장 사이
        const float RouteLife = 0.5f; // 목적지를 다시 고르는 간격 — 알바 판단마다 적재함 전부를 훑지 않게
        static readonly Vector2 HalfSize = new(2f, 1f);

        static readonly List<RailStation> Registered = new();
        static readonly Dictionary<(ItemDefinition, int origin), (RailStation station, float until)> Routes = new(); // 출처는 int로 — 튜플 안 enum은 해시할 때마다 박싱된다
        static readonly Dictionary<(ItemDefinition, int origin), int> Transit = new();
        static readonly List<RailStation> Attached = new();
        static readonly List<Vector3> Points = new();
        static readonly List<Vector3> Targets = new();
        static int unsortedInTransit;
        static bool transitDirty;

        public static List<RailStation> All => Registered; // 읽기만 한다 — 구체 타입은 foreach 박싱 방지

        public SharedStorage Boarding => boarding;
        public SharedStorage Arrivals => arrivals;

        /// <summary>레일에 닿아 기차가 서는 역인가.</summary>
        public bool OnRail { get; private set; }

        /// <summary>레일 위 거리 (m).</summary>
        public float At { get; private set; }

        Vector3 placedAt;
        RailLoop placedOn;
        float nextTransfer;
        readonly List<StationCrew> crew = new();
        float side = 1f; // 레일이 가는 방향의 오른쪽(+1) · 왼쪽(−1)에 역이 있다

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Registered.Clear();
            Routes.Clear();
            Transit.Clear();
            unsortedInTransit = 0;
            transitDirty = false;
        }

        void OnEnable()
        {
            Registered.Add(this);
            placedOn = null;
            MarkTransit();
            Routes.Clear();
        }

        void OnDisable()
        {
            Registered.Remove(this);
            MarkTransit();
            Routes.Clear();
            foreach (var one in crew) if (one != null) Destroy(one.gameObject);
            crew.Clear();
        }

        Rect Body
        {
            get
            {
                var half = Mathf.RoundToInt(transform.eulerAngles.y / 90f) % 2 == 0 ? HalfSize : new Vector2(HalfSize.y, HalfSize.x);
                var p = transform.position;
                return new Rect(p.x - half.x, p.z - half.y, half.x * 2f, half.y * 2f);
            }
        }

        void Update()
        {
            var track = RailTrack.Instance;
            if (track != null && track.Loop != null && (placedOn != track.Loop || placedAt != transform.position)) Locate(track); // 배치 화면에서 옮기는 중(멈춘 시간)에도
            if (Time.time < nextTransfer || Time.deltaTime <= 0f) return;
            nextTransfer = Time.time + TransferInterval;
            ToArrivals();
        }

        /// <summary>지금 레일에 닿아 있는가.</summary>
        internal bool Beside(RailTrack track) => track.Covers(Body, RailReach);

        void Locate(RailTrack track)
        {
            placedOn = track.Loop;
            placedAt = transform.position;
            OnRail = Beside(track);
            At = track.Loop.Nearest(placedAt);
            Routes.Clear();
            track.Loop.Sample(At, out var rail, out var rotation);
            side = Vector3.Dot(placedAt - rail, rotation * Vector3.right) >= 0f ? 1f : -1f;
            // 사람이 서는 쪽(−z)이 레일이면 더미를 반대로 돌린다 — 알바가 레일 위에서 일하지 않게
            var turn = Quaternion.Euler(0f, transform.InverseTransformPoint(rail).z < -1f ? 180f : 0f, 0f);
            boarding.transform.parent.localRotation = turn;
            arrivals.transform.parent.localRotation = turn;
            if (OnRail && crew.Count == 0)
            {
                var config = FullMap.Instance.Config;
                var count = NearSorter() != null ? config.CrewAtSorter : config.CrewPerStation;
                for (var i = 0; i <= count; i++) // 마지막 한 명 = 감시원
                {
                    var one = Instantiate(config.StationCrew, TrainService.Instance.transform).GetComponent<StationCrew>();
                    crew.Add(one);
                    one.Setup(this, i, i == count);
                }
            }
            else foreach (var one in crew) one.ToStation();
        }

        // ── 역원 자리 ─────────────────────────────────────────

        internal bool HasTrack => placedOn != null;

        /// <summary>레일을 따라 along(m, 역 앞 = 0)만큼 간 자리의 레일 가운데 · 역원이 걷는 줄.</summary>
        internal Vector3 RailPoint(float along)
        {
            placedOn.Sample(At + along, out var p, out _);
            return p;
        }

        internal Vector3 RailSide(float along)
        {
            placedOn.Sample(At + along, out var p, out var rotation);
            return p + rotation * Vector3.right * (side * CrewOffset);
        }

        /// <summary>승강장 양 끝 (which = −1 · 1) 바깥 0.6m.</summary>
        internal Vector3 End(int which) => transform.position + transform.right * (which * (HalfSize.x + 0.6f));

        internal float EndAlong(int which) => AlongOf(End(which));
        internal float PileAlong(SharedStorage pile) => AlongOf(pile.transform.position);
        internal int NearestEnd(Vector3 to) => (End(1) - to).sqrMagnitude < (End(-1) - to).sqrMagnitude ? 1 : -1;

        float AlongOf(Vector3 world) => Mathf.Repeat(placedOn.Nearest(world) - At + placedOn.Length * 0.5f, placedOn.Length) - placedOn.Length * 0.5f;

        // ── 역원 일감 ─────────────────────────────────────────

        /// <summary>기차를 위해 일하는 역원이 있는가 (기차가 기다려 준다).</summary>
        internal bool CrewServing
        {
            get
            {
                foreach (var one in crew) if (one.ServingTrain) return true;
                return false;
            }
        }

        /// <summary>역원이 기차에 실으려고 든 상자 수.</summary>
        internal int BeingLoaded
        {
            get
            {
                var n = 0;
                foreach (var one in crew) if (one.Loading) n += Mathf.Max(1, one.Held.Count);
                return n;
            }
        }

        /// <summary>내리는 자리에서 그 분류기 입구가 받을 상자 번호. 없으면 −1.</summary>
        internal int FindFor(SharedStorage intake)
        {
            for (var i = arrivals.Items.Count - 1; i >= 0; i--) if (intake.CanAccept(arrivals.Items[i])) return i;
            return -1;
        }

        /// <summary>여기서 태울 상자가 있는 분류기 자리 (역원마다 다른 색부터). 없으면 null.</summary>
        internal SharedStorage LineToBoard(LandmarkSorter sorter, int from)
        {
            var lines = sorter.Lines;
            for (var k = 0; k < lines.Length; k++) if (WouldBoard(lines[(from + k) % lines.Length])) return lines[(from + k) % lines.Length];
            return null;
        }

        internal bool WouldBoard(SharedStorage line)
            => line.isActiveAndEnabled && line.Items.Count > 0 && boarding.HasSpace && DestinationOf(line.Item, line.Kind == StorageKind.Transfer ? line.IntakeOrigin : CargoOrigin.Storage) is { } to && to != this;

        /// <summary>역원이 든 상자 전부 (상자 수 점검).</summary>
        public static void ForEachHeld(System.Action<Cargo> visit)
        {
            foreach (var station in Registered) foreach (var one in station.crew) foreach (var cargo in one.Held) visit(cargo);
        }

        /// <summary>그 레일을 깔면 서는 역이 하나도 없는가 (실린 상자를 돌려놓을 곳이 없어진다).</summary>
        public static bool NoneBeside(RailLoop loop)
        {
            if (Registered.Count == 0) return false; // 처음 깔 때
            var points = RailTrack.Points(loop);
            foreach (var station in Registered) if (RailTrack.Covers(points, station.Body, RailReach)) return false;
            return true;
        }

        // ── 목적지 ───────────────────────────────────────────

        /// <summary>그 상자를 내릴 역 = 받을 곳(분류기 · 빈 적재함 · 그 색 트럭)과 가장 가까운 역. 받을 곳이 없으면 null.</summary>
        public static RailStation DestinationOf(ItemDefinition item, CargoOrigin origin)
        {
            var key = (origin is CargoOrigin.Unscanned or CargoOrigin.Cold or CargoOrigin.Green ? null : item, (int)origin);
            if (Routes.TryGetValue(key, out var route) && Time.time < route.until) return route.station;
            Attached.Clear();
            Points.Clear();
            foreach (var station in Registered)
            {
                if (!station.OnRail) continue;
                Attached.Add(station);
                Points.Add(station.transform.position);
            }
            CollectTargets(item, origin);
            var index = RailRouting.Destination(-1, Points, Targets);
            var found = index >= 0 ? Attached[index] : null;
            Routes[key] = (found, Time.time + RouteLife);
            return found;
        }

        static void CollectTargets(ItemDefinition item, CargoOrigin origin)
        {
            Targets.Clear();
            switch (origin)
            {
                case CargoOrigin.Unscanned or CargoOrigin.Cold or CargoOrigin.Green:
                    foreach (var sorter in LandmarkSorter.All) if (LandmarkSorter.OriginOf(sorter.Branch) == origin) Targets.Add(sorter.Intake.transform.position);
                    break;
                case CargoOrigin.Storage when Warehouse.Instance != null:
                    foreach (var shelf in Warehouse.Instance.Shelves) if (shelf.Item == item && shelf.HasSpace) Targets.Add(shelf.transform.position);
                    break;
                case CargoOrigin.Shelf:
                    foreach (var bay in OutboundBay.All) if (bay.DockedTruck != null && bay.DockedTruck.Order.GetRemaining(item) > 0) Targets.Add(bay.transform.position);
                    break;
            }
        }

        /// <summary>싣는 자리가 받을 상자인가: 방금 내린 것이 아니고, 다른 역에 내릴 상자.</summary>
        public bool Boards(Cargo cargo) => OnRail && !cargo.RodeTrain && DestinationOf(cargo.Item, cargo.Origin) is { } to && to != this;

        // ── 역 · 기차에 있는 상자 수 (적재함 · 분류기가 넘치게 보내지 않도록 들고 있는 수처럼 센다) ──

        internal static void MarkTransit() => transitDirty = true;

        public static int UnsortedInTransit
        {
            get
            {
                CountTransit();
                return unsortedInTransit;
            }
        }

        public static int InTransit(ItemDefinition item, CargoOrigin origin)
        {
            CountTransit();
            return Transit.TryGetValue((item, (int)origin), out var n) ? n : 0;
        }

        /// <summary>그 출처 전부 (품목 상관없이).</summary>
        public static int InTransit(CargoOrigin origin)
        {
            CountTransit();
            var n = 0;
            foreach (var pair in Transit) if (pair.Key.origin == (int)origin) n += pair.Value;
            return n;
        }

        static void CountTransit()
        {
            if (!transitDirty) return;
            transitDirty = false;
            Transit.Clear();
            unsortedInTransit = 0;
            foreach (var station in Registered)
            {
                foreach (var cargo in station.boarding.Items) CountOne(cargo);
                foreach (var cargo in station.arrivals.Items) CountOne(cargo);
            }
            ForEachHeld(CountOne);
            if (TrainService.Instance != null) TrainService.Instance.ForEachCargo(CountOne);
        }

        static readonly System.Action<Cargo> CountOne = cargo =>
        {
            if (cargo.Origin == CargoOrigin.Unscanned) unsortedInTransit++;
            var key = (cargo.Item, (int)cargo.Origin);
            Transit[key] = Transit.TryGetValue(key, out var n) ? n + 1 : 1;
        };

        /// <summary>같은 승강장 안 자리 바꿈만 자동으로 한다.</summary>
        void ToArrivals()
        {
            // 여기서 더 태워 보낼 데가 없는 상자(이 역이 가장 가까워짐 · 레일에서 떨어짐)는 사람이 집게 내리는 자리로
            if (arrivals.HasSpace)
            {
                for (var i = boarding.Items.Count - 1; i >= 0; i--)
                {
                    var cargo = boarding.Items[i];
                    if (OnRail && DestinationOf(cargo.Item, cargo.Origin) != this) continue;
                    arrivals.Store(boarding.TakeAt(i));
                    break;
                }
            }
        }

        internal LandmarkSorter NearSorter()
        {
            var body = Body;
            const float reach = LandmarkSorter.HalfSize + SorterReach;
            foreach (var sorter in LandmarkSorter.All)
            {
                var p = sorter.transform.position;
                if (body.xMin <= p.x + reach && body.xMax >= p.x - reach && body.yMin <= p.z + reach && body.yMax >= p.z - reach) return sorter;
            }
            return null;
        }

        /// <summary>역을 치우기 직전: 쌓인 상자를 가장 가까운 다른 역으로 넘긴다.</summary>
        public void HandOver()
        {
            var to = Nearest(transform.position, this);
            if (to == null) return;
            foreach (var one in crew) one.PutBack();
            while (boarding.Items.Count > 0) to.boarding.Store(boarding.TakeAt(boarding.Items.Count - 1));
            while (arrivals.Items.Count > 0) to.arrivals.Store(arrivals.TakeAt(arrivals.Items.Count - 1));
        }

        public static RailStation Nearest(Vector3 from, RailStation except = null)
        {
            RailStation best = null;
            var bestDistance = float.MaxValue;
            foreach (var station in Registered)
            {
                var d = (station.transform.position - from).sqrMagnitude;
                if (station == except || d >= bestDistance) continue;
                best = station;
                bestDistance = d;
            }
            return best;
        }
    }
}
