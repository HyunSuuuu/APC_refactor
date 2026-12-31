using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Logistics;
using APC.Site;
using UnityEngine;
using VContainer;

namespace APC.Rail
{
    /// <summary>
    /// 역 (전체 맵, GDD 7.8 · 13.1): 레일 옆 1m 안에 놓는 승강장. 새 물류센터의 정차 지점은 기찻길 위(4 × 4m)에 놓고, 승강장은 비어 있는 옆에 저절로 선다.
    /// 상자는 쌓아 두지 않는다 — 사람이 든 채 기다렸다가 서 있는 기차에 싣고 내린다(`PlatformZone`, 원본 2026-12-24 · 옛: 싣는 자리 · 내리는 자리 더미).
    /// 상자가 내릴 곳은 역이 아니라 구역(`District`)이다. 성 맵은 `WorkZone`, 그 밖은 역마다 하나. 역원 1명은 깃발만 든다.
    /// R14: 원본의 정적 목록 · 내릴 구역 · 오가는 수는 `RailNetwork`(씬 서비스)로, Update는 Ticker로.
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
        [Inject] IPlacementSpace space;

        [SerializeField, Tooltip("사람이 서는 자리 — 레일 반대쪽으로 돌린다")] PlatformZone platform;
        [SerializeField, Tooltip("기찻길 건너편에서 사람이 서는 자리 — 새 물류센터에서 자리가 비어 있는 동안만 켠다")] PlatformZone across;

        /// <summary>레일과 이만큼(m) 안이어야 한다.</summary>
        public const float RailReach = 1f;
        const float CrewOffset = 1.25f; // 레일 가운데에서 역원이 서는 줄까지 (m)
        static readonly Vector2 HalfSize = new(2f, 1f), StopHalf = new(2f, 2f); // 레일 옆 승강장 · 기찻길 위 정차 지점
        const float PlatformOffset = 2f; // 기찻길 가운데에서 승강장 모형까지 (m)
        static readonly Vector3[] Sides = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        public PlatformZone Platform => platform;

        /// <summary>레일에 닿아 기차가 서는 역인가.</summary>
        public bool OnRail { get; private set; }

        /// <summary>레일 위 거리 (m).</summary>
        public float At { get; private set; }

        /// <summary>이 역이 맡은 구역 (0 = 아직 자리를 안 잡음).</summary>
        public int District { get; private set; }

        Vector3 placedAt;
        RailLoop placedOn;
        Vector3 railAt, away; // 승강장을 세운 기찻길 점 · 거기서 바깥쪽
        float nextLook;
        const float LookInterval = 0.5f; // 건너편이 비었는지 다시 보는 간격 (초)
        StationCrew crew;
        int number;
        float side = 1f; // 레일이 가는 방향의 오른쪽(+1) · 왼쪽(−1)에 역이 있다

        void OnEnable()
        {
            if (number == 0 && network != null) number = network.NextStationNumber();
            registration.Enable(this);
            tick.Start(this);
            placedOn = null;
            network?.StationsMoved();
        }

        void OnDisable()
        {
            registration.Disable(this);
            tick.Stop(this);
            network?.StationsMoved();
            if (crew != null) Destroy(crew.gameObject);
            crew = null;
        }

        internal Rect Body
        {
            get
            {
                var size = fullMap.IsCenter() ? StopHalf : HalfSize;
                var half = Mathf.RoundToInt(transform.eulerAngles.y / 90f) % 2 == 0 ? size : new Vector2(size.y, size.x);
                var p = transform.position;
                return new Rect(p.x - half.x, p.z - half.y, half.x * 2f, half.y * 2f);
            }
        }

        public void OnUpdate()
        {
            if (track != null && track.Loop != null && (placedOn != track.Loop || placedAt != transform.position)) Locate(); // 배치 화면에서 옮기는 중(멈춘 시간)에도
            if (across == null || track == null || track.Loop == null || !OnRail || !fullMap.IsCenter() || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + LookInterval;
            LookAcross();
        }

        /// <summary>
        /// 건너편 승강장 (2026-12-30 사용자: 양쪽에서 싣고 내린다): 그 자리가 비어 있는 동안만 연다.
        /// 건물 배치를 막지 않고(`PlacedObject.Unguarded`), 건물이 들어오면 닫힌다.
        /// </summary>
        void LookAcross()
        {
            var strip = PlatformRect(railAt, -away, across.Size);
            var open = !RailTrack.Covers(track.Samples, strip, 0f) && !Blocked(strip);
            if (open)
            {
                Stand(across, -away);
                across.transform.parent.Find("Art").localScale = platform.transform.parent.Find("Art").localScale; // 크기 설정(`SizedModel`)은 이쪽 모형에만 걸린다
            }
            var root = across.transform.parent.gameObject;
            if (root.activeSelf != open) root.SetActive(open);
        }

        /// <summary>지금 레일에 닿아 있는가.</summary>
        bool Beside(RailTrack on) => Reaches(on.Samples);

        /// <summary>그 레일(0.25m마다 찍은 점)에 서는 자리인가: 새 물류센터 = 기찻길 위, 그 밖 = 옆 1m 안.</summary>
        internal bool Reaches(IReadOnlyList<Vector3> samples) => fullMap.IsCenter() ? RailTrack.Covers(samples, Core(transform.position), 0f) : RailTrack.Covers(samples, Body, RailReach);

        /// <summary>정차 지점 가운데 2 × 2m — 여기로 기찻길이 지나가야 한다 (모서리의 곡선도 든다).</summary>
        public static Rect Core(Vector3 center) => new(center.x - 1f, center.z - 1f, 2f, 2f);

        void Locate()
        {
            placedOn = track.Loop;
            placedAt = transform.position;
            OnRail = Beside(track);
            At = track.Loop.Nearest(placedAt);
            track.Loop.Sample(At, out var rail, out var rotation);
            var along = rotation * Vector3.forward;
            if (fullMap.IsCenter())
            {
                District = (int)network.ZoneBeside(placedAt, out var goal);
                StandBeside(Mathf.Max(Mathf.Abs(along.x), Mathf.Abs(along.z)) > 0.99f ? rail : placedAt, goal); // 모서리의 곡선이면 모서리 기준
            }
            else
            {
                District = number;
                // 사람이 서는 쪽(−z)이 레일이면 반대로 돌린다 — 알바가 레일 위에서 일하지 않게
                platform.transform.parent.localRotation = Quaternion.Euler(0f, transform.InverseTransformPoint(rail).z < -1f ? 180f : 0f, 0f);
            }
            side = Vector3.Dot(platform.transform.position - rail, rotation * Vector3.right) >= 0f ? 1f : -1f;
            network.StationsMoved();
            if (OnRail && crew == null && fullMap.IsPreview()) // 새 물류센터는 역원이 없다 (GDD 7.8)
            {
                crew = Spawn.Instantiate(fullMap.Config.StationCrew, trains.transform).GetComponent<StationCrew>(); // 주입받아 생김 (R14)
                crew.Setup(this);
            }
            else if (crew != null) crew.ToStation();
        }

        /// <summary>승강장(모형 · 사람이 서는 자리)을 기찻길 네 옆 중 비어 있는 쪽에 — 여럿이면 짐이 갈 곳(goal)에 가까운 쪽.</summary>
        void StandBeside(Vector3 rail, Vector3 goal)
        {
            var best = Sides[0];
            var bestScore = float.MaxValue;
            foreach (var outward in Sides)
            {
                var strip = PlatformRect(rail, outward, platform.Size);
                if (RailTrack.Covers(track.Samples, strip, 0f)) continue; // 기찻길과 나란한 쪽만
                var center = new Vector3(strip.center.x, 0f, strip.center.y);
                var score = (center - goal).magnitude + (Blocked(strip) ? 1000f : 0f);
                if (score >= bestScore) continue;
                bestScore = score;
                best = outward;
            }
            (railAt, away) = (rail, best);
            nextLook = 0f;
            Stand(platform, best);
        }

        /// <summary>그 바닥에 다른 건물이 있거나 땅이 안 열렸다.</summary>
        bool Blocked(Rect strip) => space.BodyOverlapping(strip, GetComponent<PlacedObject>(), 0.05f) != null
            || !space.IsOpen(new Vector3(strip.xMin, 0f, strip.yMin)) || !space.IsOpen(new Vector3(strip.xMax, 0f, strip.yMax));

        /// <summary>승강장(모형 · 사람이 서는 자리)을 기찻길의 그 옆에. 사람이 서는 쪽(−z) = 기찻길 바깥.</summary>
        void Stand(PlatformZone zone, Vector3 outward) => zone.transform.parent.SetPositionAndRotation(railAt + outward * PlatformOffset, Quaternion.LookRotation(-outward));

        /// <summary>사람이 서는 자리의 바닥 사각형. away = 기찻길에서 바깥쪽.</summary>
        public static Rect PlatformRect(Vector3 rail, Vector3 away, Vector2 size)
        {
            var center = rail + away * (PlatformOffset + 0.3f); // 프리팹에서 존이 모형 가운데보다 0.3m 바깥
            if (Mathf.Abs(away.x) > 0.5f) size = new Vector2(size.y, size.x);
            return new Rect(new Vector2(center.x, center.z) - size * 0.5f, size);
        }

        // ── 역원 자리 ─────────────────────────────────────────

        internal bool HasTrack => placedOn != null;

        /// <summary>레일을 따라 along(m, 역 앞 = 0)만큼 간 자리의 레일 가운데 · 역원이 서는 줄.</summary>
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

        /// <summary>승강장 끝 바깥의 레일 거리.</summary>
        internal float EndAlong => Mathf.Repeat(placedOn.Nearest(transform.position - transform.right * (HalfSize.x + 0.6f)) - At + placedOn.Length * 0.5f, placedOn.Length) - placedOn.Length * 0.5f;

        // ── 태울 상자 ─────────────────────────────────────────

        /// <summary>여기서 기차에 태울 상자인가: 방금 내린 것 · 상차할 것이 아니고, 다른 구역에 내릴 상자.</summary>
        public bool Boards(in CargoInfo cargo) => OnRail && !cargo.RodeTrain && cargo.Origin != CargoOrigin.Shelf && network.RouteOf(cargo.Item, cargo.Origin) is var to && to != 0 && to != District;

        public bool Boards(Cargo cargo) => Boards(cargo.Info);

        /// <summary>이 역 구역의 분류기. 없으면 null.</summary>
        public LandmarkSorter Sorter => network.SorterIn(District);

        readonly List<(BoxKind kind, int count)> waiting = new();

        /// <summary>여기서 태울 상자를 종류별로: 이 구역 분류기의 나오는 자리(받을 자리까지만) + 승강장에서 사람이 든 것. 다음에 부르면 바뀐다.</summary>
        internal List<(BoxKind kind, int count)> CollectWaiting()
        {
            waiting.Clear();
            if (Sorter is { } sorter)
                foreach (var line in sorter.Lines)
                {
                    if (!line.isActiveAndEnabled || line.Pile.Count == 0) continue;
                    var item = line.Pile[0].Item;
                    var origin = line.Kind == StorageKind.Transfer ? line.IntakeOrigin : CargoOrigin.Storage;
                    var to = network.DistrictFor(item, origin); // 구역별 빈자리가 LastRooms에 남는다
                    if (to == 0 || to == District) continue;
                    if (fullMap.IsCenter() && !network.WorthRiding(item, origin, line.transform.position, transform.position)) continue; // 알바가 걸어서 나를 상자는 안 기다린다
                    var room = 0;
                    foreach (var one in network.LastRooms) if (one.district != District) room += Mathf.Max(0, one.room);
                    AddWaiting(BoxKind.Of(item, origin), Mathf.Min(line.Pile.Count, room));
                }
            AddCarried(platform);
            if (across != null && across.isActiveAndEnabled) AddCarried(across);
            return waiting;
        }

        void AddCarried(PlatformZone zone)
        {
            var people = zone.Occupants;
            for (var i = 0; i < people.Count; i++)
            {
                var who = people[i];
                if (who.Stack == null || who.RestrictToTarget && (who.Target != zone || !who.AllowDrop)) continue; // 지나가는 알바의 짐을 기다리면 기차와 알바가 서로를 막는다
                foreach (var cargo in who.Stack.Items) if (Boards(cargo)) AddWaiting(BoxKind.Of(cargo.Item, cargo.Origin), 1);
            }
        }

        void AddWaiting(BoxKind kind, int count)
        {
            for (var i = 0; i < waiting.Count; i++)
            {
                if (!waiting[i].kind.Equals(kind)) continue;
                waiting[i] = (kind, waiting[i].count + count);
                return;
            }
            waiting.Add((kind, count));
        }

        public int WaitingCount()
        {
            var n = 0;
            foreach (var one in CollectWaiting()) n += one.count;
            return n;
        }
    }
}
