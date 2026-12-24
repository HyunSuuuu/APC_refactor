using System.Collections.Generic;
using APC.Core;
using APC.Logistics;
using APC.Site;
using UnityEngine;
using VContainer;

namespace APC.Rail
{
    /// <summary>
    /// 역 (전체 맵, Full_설계 3.2): 레일 옆 1m 안에 놓는 승강장. 싣는 자리(`boarding`)와 내리는 자리(`arrivals`)가 있다.
    /// 싣고 내리기와 3m 안 분류기로 옮기기는 역에 딸린 역원(`StationCrew`)이 손으로 한다 (2026-12-22, 옛: 자동).
    /// 레일을 바꿔 1m 밖이 되면 쉬는 역 — 남은 상자는 내리는 자리로 옮겨 사람이 나른다.
    /// R14: 원본의 정적 목록 · 목적지 · 오가는 수는 `RailNetwork`(씬 서비스)로, Update는 Ticker로.
    /// </summary>
    public sealed class RailStation : MonoBehaviour, IUpdate
    {
        /// <summary>오브젝트 목록(ObjectCatalog) id. 배치 규칙 · 기차역 랜드마크가 같이 쓴다.</summary>
        public const string Id = "RailStation";

        Registration<RailStation> registration;
        [Inject] void BindRegistry(Registry<RailStation> registry) => registration.Bind(registry, this);
        TickSlot tick;
        [Inject] void BindTicker(Ticker ticker) => tick.Bind(ticker, this);
        [Inject] RailNetwork network;
        [Inject] RailTrack track;
        [Inject] TrainService trains;
        [Inject] FullMap fullMap;
        [Inject] Registry<LandmarkSorter> sorters;

        [SerializeField, Tooltip("싣는 자리 (StationIn)")] SharedStorage boarding;
        [SerializeField, Tooltip("내리는 자리 (StationOut)")] SharedStorage arrivals;

        /// <summary>레일과 이만큼(m) 안이어야 한다.</summary>
        public const float RailReach = 1f;
        const float SorterReach = 3f;
        const float TransferInterval = 0.1f;
        const float CrewOffset = 1.25f; // 레일 가운데에서 역원이 걷는 줄까지 (m) — 기차와 승강장 사이
        static readonly Vector2 HalfSize = new(2f, 1f);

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

        void OnEnable()
        {
            registration.Enable(this);
            tick.Start(this);
            placedOn = null;
            Changed();
        }

        void OnDisable()
        {
            registration.Disable(this);
            tick.Stop(this);
            Changed();
            foreach (var one in crew) if (one != null) Destroy(one.gameObject);
            crew.Clear();
        }

        void Changed()
        {
            if (network == null) return;
            network.MarkTransit();
            network.ForgetRoutes();
        }

        internal Rect Body
        {
            get
            {
                var half = Mathf.RoundToInt(transform.eulerAngles.y / 90f) % 2 == 0 ? HalfSize : new Vector2(HalfSize.y, HalfSize.x);
                var p = transform.position;
                return new Rect(p.x - half.x, p.z - half.y, half.x * 2f, half.y * 2f);
            }
        }

        public void OnUpdate()
        {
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
            network?.ForgetRoutes();
            track.Loop.Sample(At, out var rail, out var rotation);
            side = Vector3.Dot(placedAt - rail, rotation * Vector3.right) >= 0f ? 1f : -1f;
            // 사람이 서는 쪽(−z)이 레일이면 더미를 반대로 돌린다 — 알바가 레일 위에서 일하지 않게
            var turn = Quaternion.Euler(0f, transform.InverseTransformPoint(rail).z < -1f ? 180f : 0f, 0f);
            boarding.transform.parent.localRotation = turn;
            arrivals.transform.parent.localRotation = turn;
            if (OnRail && crew.Count == 0)
            {
                var config = fullMap.Config;
                var count = NearSorter() != null ? config.CrewAtSorter : config.CrewPerStation;
                for (var i = 0; i <= count; i++) // 마지막 한 명 = 감시원
                {
                    var one = Spawn.Instantiate(config.StationCrew, trains.transform).GetComponent<StationCrew>(); // 주입받아 생김 (R14)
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
            var pile = arrivals.Pile;
            for (var i = pile.Count - 1; i >= 0; i--) if (intake.CanAccept(in pile[i])) return i;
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
            => line.isActiveAndEnabled && line.Pile.Count > 0 && boarding.HasSpace && network.DestinationOf(line.Item, line.Kind == StorageKind.Transfer ? line.IntakeOrigin : CargoOrigin.Storage) is { } to && to != this;

        /// <summary>이 역 역원이 든 상자 전부 (RailNetwork가 센다).</summary>
        internal void ForEachHeld(System.Action<Cargo> visit)
        {
            foreach (var one in crew) foreach (var cargo in one.Held) visit(cargo);
        }

        /// <summary>싣는 자리가 받을 상자인가: 방금 내린 것이 아니고, 다른 역에 내릴 상자.</summary>
        public bool Boards(in CargoInfo cargo) => OnRail && !cargo.RodeTrain && network.DestinationOf(cargo.Item, cargo.Origin) is { } to && to != this;

        /// <summary>그 상자를 내릴 역 (RailNetwork에 묻는다 — 역원 · 기차가 씀).</summary>
        internal RailStation DestinationOf(in CargoInfo cargo) => network.DestinationOf(cargo.Item, cargo.Origin);

        internal void MarkTransit() => network.MarkTransit();

        /// <summary>같은 승강장 안 자리 바꿈만 자동으로 한다.</summary>
        void ToArrivals()
        {
            // 여기서 더 태워 보낼 데가 없는 상자(이 역이 가장 가까워짐 · 레일에서 떨어짐)는 사람이 집게 내리는 자리로
            if (arrivals.HasSpace)
            {
                var pile = boarding.Pile;
                for (var i = pile.Count - 1; i >= 0; i--)
                {
                    if (OnRail && DestinationOf(in pile[i]) != this) continue;
                    arrivals.Store(boarding.TakeAt(i));
                    break;
                }
            }
        }

        internal LandmarkSorter NearSorter()
        {
            var body = Body;
            const float reach = LandmarkSorter.HalfSize + SorterReach;
            foreach (var sorter in sorters)
            {
                var p = sorter.transform.position;
                if (body.xMin <= p.x + reach && body.xMax >= p.x - reach && body.yMin <= p.z + reach && body.yMax >= p.z - reach) return sorter;
            }
            return null;
        }

        /// <summary>역을 치우기 직전: 쌓인 상자를 가장 가까운 다른 역으로 넘긴다.</summary>
        public void HandOver()
        {
            var to = network.Nearest(transform.position, this);
            if (to == null) return;
            foreach (var one in crew) one.PutBack();
            while (boarding.Pile.Count > 0) to.boarding.Store(boarding.TakeAt(boarding.Pile.Count - 1));
            while (arrivals.Pile.Count > 0) to.arrivals.Store(arrivals.TakeAt(arrivals.Pile.Count - 1));
        }
    }
}
