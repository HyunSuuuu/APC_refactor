using System.Collections.Generic;
using APC.Core;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>벨트 Start (GDD 7.7): 벨트에 올릴 화물 1개를 꺼낸다 — 그 End가 받을 것만. 없으면 null.</summary>
    public interface IBeltStart
    {
        Cargo TakeForBelt(IBeltEnd end);

        /// <summary>철거 · 회차로 벨트 위 화물을 되돌려 받는다 — 가득 찼어도 넣는다 (넘침 허용, GDD 7.7). 출처(Origin)도 원래대로.</summary>
        void ReturnFromBelt(Cargo cargo);
    }

    /// <summary>
    /// 벨트 End (GDD 7.7). `Wants` = 이 화물을 보내도 되는가 (종류 + 이미 벨트로 오는 수를 뺀 자리, Start가 꺼내기 전에 묻는다),
    /// `CanTakeFromBelt` = 벨트 from 맨 앞 화물을 지금 받을 자리가 있는가, `ReceiveFromBelt` = 받기.
    /// R9-1: 벨트 위 상자는 데이터 — GameObject가 필요한 쪽(더미로 날아감)은 `from.Spawn`으로 만든다.
    /// </summary>
    public interface IBeltEnd
    {
        bool Wants(in CargoInfo cargo);
        bool CanTakeFromBelt(ConveyorBelt from, in CargoInfo cargo);
        void ReceiveFromBelt(ConveyorBelt from, in CargoInfo cargo);

        /// <summary>더 보낼 자리가 있는가 — 없고 벨트가 비었으면 벨트가 선 것으로 보인다 (GDD 7.7).</summary>
        bool HasBeltSpace { get; }
    }

    /// <summary>
    /// 컨베이어 벨트 1개 (GDD 7.7, M18-1). 꺾임 점을 잇는 경로를 따라 화물을 `beltCellSize` 간격 · 초당 `beltCellsPerSecond`칸으로 옮긴다.
    /// Start는 첫 칸이 비면 하나 올리고, End가 못 받으면 맨 앞부터 줄지어 멈췄다가 자리가 나면 다시 간다.
    /// 벨트 위 화물은 아무 스택 · 더미에도 없으므로 누구도 집지 못한다. 벨트는 벽처럼 막는다 — 사람 · 알바가 못 지나감 (M20-4).
    /// R9-1: 벨트 위 상자는 데이터(`CargoInfo` + 거리)이고 `CargoRenderer`가 그린다. GameObject는 Start에서 첫 칸으로 뛰어오르는 동안만.
    /// </summary>
    public sealed class ConveyorBelt : MonoBehaviour, ICargoDrawn, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        APC.Core.Registration<ConveyorBelt> registration; // 켜진 동안 Registry<ConveyorBelt>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<ConveyorBelt> registry) => registration.Bind(registry, this);
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] CargoPool cargoPool; // R9-1: 끝에서 GameObject로 만들 때 · 그림 목록


        readonly List<Vector3> points = new();
        struct Slot
        {
            public CargoInfo Info;
            public Cargo Body;      // Start → 첫 칸 점프 중 (그동안 그리지 않음)
            public float LandTime;  // 점프가 끝나는 Time.time — 그 전엔 첫 칸에서 기다림
            public float Distance;  // 경로 위 거리 (0 = Start)
        }

        readonly List<Slot> slots = new(); // 0 = End에 가장 가까운 것
        int version;
        bool tracked;
        IBeltStart start;
        IBeltEnd end;
        float length;

        /// <summary>벨트 위 상자 수 (뛰어오르는 중 포함).</summary>
        public int CargoCount => slots.Count;
        public IReadOnlyList<Vector3> Points => points;

        /// <summary>설치비 (철거 환불 기준: 설치 상태 철거 50%, 모듈 재배치 철거 100%, GDD 7.7).</summary>
        public int Cost { get; set; }
        public IBeltStart Start => start;
        public IBeltEnd End => end;
        public float Length => length;

        readonly List<BeltGate> gates = new();

        /// <summary>게이트 (M28-4): 플레이어가 지나가는 동안 벨트가 멈춘다.</summary>
        public IReadOnlyList<BeltGate> Gates => gates;

        internal void AddGate(BeltGate gate) { if (!gates.Contains(gate)) gates.Add(gate); }
        internal void RemoveGate(BeltGate gate) => gates.Remove(gate);

        /// <summary>게이트에 플레이어가 있어 멈춤.</summary>
        bool Halted
        {
            get
            {
                foreach (var gate in gates)
                {
                    if (gate != null && gate.Occupied) return true;
                }
                return false;
            }
        }
        float lastFeed; // 같은 Start의 벨트끼리 번갈아 올리기 (오래 못 받은 벨트 먼저)
        static int fedFrame = -1;
        static readonly Core.Registry<ConveyorBelt> None = new(); // 컨테이너 없는 씬 = 빈 목록 (옛 정적 목록이 비었을 때와 같게)
        static readonly Core.Registry<BeltJunction> NoJunctions = new();

        /// <summary>벨트 위 그 품목 · 출처 화물 수. 클로저 없이 — Warehouse.CountCarried가 빈 상차 칸마다 매 프레임 부른다 (2026-11-25 GC).</summary>
        public static int CountOnBelts(Core.Registry<ConveyorBelt> all, Data.ItemDefinition item, CargoOrigin origin) // R3-1: 목록을 인자로
        {
            var n = 0;
            foreach (var belt in all ?? None)
            {
                foreach (var slot in belt.slots)
                {
                    if (ReferenceEquals(slot.Info.Item, item) && slot.Info.Origin == origin) n++;
                }
            }
            return n;
        }

        /// <summary>벨트 위 화물 중 조건에 맞는 수 (End가 맞는 벨트만). '찼다' 계산에 손에 든 수처럼 더한다 (GDD 7.7).</summary>
        public static int CountOnBelts(Core.Registry<ConveyorBelt> all, System.Func<ConveyorBelt, bool> beltMatch, System.Func<CargoInfo, bool> cargoMatch)
        {
            var n = 0;
            foreach (var belt in all ?? None)
            {
                if (!beltMatch(belt)) continue;
                foreach (var slot in belt.slots)
                {
                    if (cargoMatch(slot.Info)) n++;
                }
            }
            return n;
        }


        /// <summary>
        /// 이을 수 있는 Start → End: **하차 팔레트 → 분류 작업대 보관함** 하나뿐 (2026-11-24 축소, 옛 7구간 삭제 — GDD 7.7).
        /// </summary>
        public static bool CanConnect(Core.Registry<ConveyorBelt> all, IBeltStart start, IBeltEnd end)
            => (start is SharedStorage { Kind: StorageKind.Pallet } || start is BeltJunction) // 합류 · 분리 지점도 (M40, GDD 7.7)
            && (end is SharedStorage { Kind: StorageKind.Scan } && CanTakeBelt(all, end) || end is BeltJunction); // 그리기 규칙(벨트 → 벨트 금지 등)은 설치 화면 (M40-2)

        /// <summary>그 끝으로 들어오는 벨트가 이미 있는가 — 분류 작업대마다 1줄 (M28-3).</summary>
        /// <summary>벨트를 하나 더 받을 수 있나: 옛 분류 테이블 1줄 (M28-3), 분류 작업대 임시 보관함은 작업대 아닌 세 면에 1줄씩 (M54).</summary>
        public static bool CanTakeBelt(Core.Registry<ConveyorBelt> all, IBeltEnd end)
        {
            if (end is not SharedStorage { Bench: not null }) return !HasBeltInto(all, end);
            var n = 0;
            foreach (var belt in all ?? None)
            {
                if (belt.End == end) n++;
            }
            return n < 3;
        }

        public static bool HasBeltInto(Core.Registry<ConveyorBelt> all, IBeltEnd end)
        {
            foreach (var belt in all ?? None)
            {
                if (belt.End == end) return true;
            }
            return false;
        }

        /// <summary>착지 후 beltPickupDelay가 지났는가 — 쌓이자마자 벨트로 빠져 순간이동처럼 보이지 않게 (GDD 7.7).</summary>
        public static bool Settled(float landedAt, Data.LogisticsConfig config) => Time.time >= landedAt + config.BeltPickupDelay; // R2-5: 설정을 인자로, R9-1: 착지 시각만

        /// <summary>벨트 폭 (m) — 판 · 막는 상자 · 설치 판정이 같이 쓴다 (R2-5: 옛 정적 `Width` — 밖에서는 `LogisticsConfig.BeltWidth`).</summary>
        public float Width => database.Logistics.BeltWidth;

        /// <summary>이 벨트의 물류 설정 (게이트가 씀).</summary>
        internal Data.LogisticsConfig Config => database.Logistics;

        /// <summary>a → b 구간 중심선 위 0.25m마다 표본 (양 끝 포함). 판정은 표본마다 벨트 폭 사각형으로.</summary>
        public static void Footprint(Vector3 a, Vector3 b, List<Vector3> output)
        {
            var length = Vector3.Distance(a, b);
            if (length <= 0f) return;
            var steps = Mathf.CeilToInt(length / 0.25f);
            for (var i = 0; i <= steps; i++) output.Add(Vector3.Lerp(a, b, (float)i / steps));
        }

        public static float PathLength(IReadOnlyList<Vector3> path)
        {
            var length = 0f;
            for (var i = 1; i < path.Count; i++) length += Vector3.Distance(path[i - 1], path[i]);
            return length;
        }

        /// <summary>설치비 = 길이(m, 올림, 최소 1) × beltCostPerMeter (GDD 7.7 M20-4).</summary>
        public static int CostOf(IReadOnlyList<Vector3> path, Data.LogisticsConfig config) // R2-5: 설정을 인자로
            => Mathf.Max(1, Mathf.CeilToInt(PathLength(path) - 0.01f)) * config.BeltCostPerMeter;

        /// <summary>경로 구간마다 벨트가 막는 바닥 사각형 (x = 월드 x, y = 월드 z, 꺾이는 곳 이어지게 끝을 폭 절반 늘림). 가로 · 세로 구간만.</summary>
        public static void BlockRects(IReadOnlyList<Vector3> path, float width, float inflate, List<Rect> output) // R2-5: 폭을 인자로
        {
            var half = width * 0.5f + inflate;
            for (var i = 1; i < path.Count; i++)
            {
                var a = path[i - 1];
                var b = path[i];
                output.Add(Rect.MinMaxRect(Mathf.Min(a.x, b.x) - half, Mathf.Min(a.z, b.z) - half, Mathf.Max(a.x, b.x) + half, Mathf.Max(a.z, b.z) + half));
            }
        }

        /// <summary>벨트를 만든다. path = Start 쪽 끝부터 꺾임 점 · End 쪽 끝 (월드, 가로 · 세로로만 이어짐).</summary>
        public static ConveyorBelt Create(IBeltStart start, IBeltEnd end, IReadOnlyList<Vector3> path)
        {
            var belt = new GameObject("ConveyorBelt").AddComponent<ConveyorBelt>();
            Core.Spawn.Resolver?.Inject(belt); // R2-5 코드로 붙임 — 주입 직접 (Awake는 주입값을 안 씀)
            belt.start = start;
            belt.end = end;
            foreach (var p in path)
            {
                if (belt.points.Count == 0 || belt.points[^1] != p) belt.points.Add(p); // 길이 0 구간 빼기 (방향을 못 정함)
            }
            for (var i = 1; i < belt.points.Count; i++) belt.length += Vector3.Distance(belt.points[i - 1], belt.points[i]);
            if (start is BeltJunction from) from.Attach(belt); // 합류 · 분리 지점 (M40)
            if (end is BeltJunction to) to.Attach(belt);
            belt.BuildVisual();
            Staff.StaffNav.NotifyObstacleChanged(belt.points, belt.Width); // 알바 A* 격자에 막는 상자 반영
            return belt;
        }

        /// <summary>
        /// 철거 (GDD 7.7): 벨트 위 화물을 모두 Start로 되돌리고(넘침 허용) 없앤다. 환불은 부르는 쪽 (설치 상태 50% · 모듈 재배치 100%).
        /// </summary>
        public void Dismantle()
        {
            foreach (var slot in slots)
            {
                var cargo = slot.Body != null ? slot.Body : Spawn(in slot.Info, slot.Distance);
                cargo.transform.DOKill();
                if ((start as Object) != null) start.ReturnFromBelt(cargo);
                else cargo.Release();
            }
            slots.Clear();
            Changed();
            if (start is BeltJunction from && from != null) from.Detach(this);
            if (end is BeltJunction to && to != null) to.Detach(this);
            gameObject.SetActive(false); // 바로 목록에서 빠지게 (Destroy는 프레임 끝)
            Staff.StaffNav.NotifyObstacleChanged(points, Width); // 꺼진 막는 상자는 물리에서 빠졌으므로 바로 다시 굽는다
            Destroy(gameObject);
        }

        /// <summary>
        /// 경로 위 거리 along 자리에서 둘로 자른다 (M40-2): Start → junction, junction → End. 위 상자 · 게이트 · 설치비를 나눠 옮기고 이 벨트는 없앤다.
        /// along은 꺾임 점 · 양 끝과 겹치지 않아야 한다 (설치 화면이 1m 떨어진 곳만 고름).
        /// </summary>
        public void SplitAt(float along, BeltJunction junction)
        {
            var first = new List<Vector3> { points[0] };
            var second = new List<Vector3>();
            Pose(along, out var cut, out _);
            cut.y = 0f;
            var walked = 0f;
            for (var i = 1; i < points.Count; i++)
            {
                walked += Vector3.Distance(points[i - 1], points[i]);
                if (Mathf.Abs(walked - along) < 0.01f) // 꺾인 점에서 자름 — 그 점을 자른 점으로 (부동소수 오차로 짧은 토막이 안 생기게)
                {
                    cut = points[i];
                    continue;
                }
                (walked < along ? first : second).Add(points[i]);
            }
            first.Add(cut);
            second.Insert(0, cut);

            if (start is BeltJunction from && from != null) from.Detach(this);
            if (end is BeltJunction to && to != null) to.Detach(this);
            var a = Create(start, junction, first);
            var b = Create(junction, end, second);
            a.lastFeed = lastFeed;
            a.Cost = Mathf.RoundToInt(Cost * along / Mathf.Max(0.01f, length)); // shortcut: 게이트 값도 길이 비율로 나뉨 — 환불 몇 원 차이
            b.Cost = Cost - a.Cost;
            MoveContents(b, d => d >= along, -along); // 0 = End 쪽 순서 그대로
            MoveContents(a, d => d < along, 0f);
            Retire();
        }

        /// <summary>
        /// 지점에 줄이 2개(들어옴 1 · 나감 1)만 남았을 때 (M40-6, GDD 7.7): 두 구간을 한 벨트로 다시 잇고 지점을 없앤다.
        /// 위 상자 · 게이트 · 설치비는 그대로 옮긴다. 지점 값 환불은 부르는 쪽.
        /// </summary>
        public static ConveyorBelt JoinAt(BeltJunction junction)
        {
            var a = junction.Inputs[0];
            var b = junction.Outputs[0];
            var path = new List<Vector3>(a.points);
            for (var i = 1; i < b.points.Count; i++) path.Add(b.points[i]);
            var k = a.points.Count - 1; // 지점 점 — 곧게 이어지면 빼서 꺾임으로 안 남김
            if (k > 0 && k + 1 < path.Count && Vector3.Cross(path[k] - path[k - 1], path[k + 1] - path[k]).sqrMagnitude < 0.0001f) path.RemoveAt(k);
            junction.Detach(a);
            junction.Detach(b);
            if (a.start is BeltJunction from && from != null) from.Detach(a);
            if (b.end is BeltJunction to && to != null) to.Detach(b);
            var joined = Create(a.start, b.end, path);
            joined.Cost = a.Cost + b.Cost;
            joined.lastFeed = a.lastFeed;
            b.MoveContents(joined, _ => true, a.length); // End 쪽(b) 먼저 — 0 = End 쪽 순서
            a.MoveContents(joined, _ => true, 0f);
            a.Retire();
            b.Retire();
            junction.gameObject.SetActive(false);
            Destroy(junction.gameObject);
            return joined;
        }

        /// <summary>
        /// 철거 묶음 (M40-6, GDD 7.7): seeds + 그 바람에 하차 팔레트나 분류 작업대에 안 닿게 된 구간(지점 너머로 이어 따라감).
        /// junctions = 남는 줄이 0개(없앰)이거나 들어옴 1 · 나감 1(한 줄로 이음)이 되어 값을 돌려줄 지점.
        /// </summary>
        public static void CollectRemoval(Core.Registry<ConveyorBelt> all, Core.Registry<BeltJunction> allJunctions, IEnumerable<ConveyorBelt> seeds, List<ConveyorBelt> belts, List<BeltJunction> junctions) // R3-1: 목록을 인자로
        {
            belts.Clear();
            junctions.Clear();
            foreach (var seed in seeds)
            {
                if (seed != null && !belts.Contains(seed)) belts.Add(seed);
            }
            for (var changed = true; changed;)
            {
                changed = false;
                foreach (var belt in all ?? None)
                {
                    if (belts.Contains(belt) || (!Cut(belt.start, belts, true) && !Cut(belt.end, belts, false))) continue;
                    belts.Add(belt);
                    changed = true;
                }
            }
            foreach (var junction in allJunctions ?? NoJunctions)
            {
                int inputs = Alive(junction.Inputs, belts), outputs = Alive(junction.Outputs, belts);
                if (inputs + outputs == 0 || inputs == 1 && outputs == 1) junctions.Add(junction); // 성한 지점은 늘 3줄 이상 — 불러오기에서 줄이 빠진 지점도 잡힘 (M40-7)
            }
        }

        /// <summary>그 끝이 끊겼나: 없어졌거나, 지점인데 (Start 쪽이면) 남는 들어오는 줄 · (End 쪽이면) 남는 나가는 줄이 없음.</summary>
        static bool Cut(object part, List<ConveyorBelt> removed, bool isStart)
        {
            if ((part as Object) == null) return true;
            return part is BeltJunction junction && Alive(isStart ? junction.Inputs : junction.Outputs, removed) == 0;
        }

        static int Alive(IReadOnlyList<ConveyorBelt> lines, List<ConveyorBelt> removed)
        {
            var n = 0;
            foreach (var line in lines)
            {
                if (line != null && !removed.Contains(line)) n++;
            }
            return n;
        }

        /// <summary>
        /// 철거 묶음을 실제로 철거하고 돌려줄 돈을 센다 (구간 Cost · 지점 Cost × rate, 내림 — 설치 화면 50% · 모듈 재배치 100%).
        /// 구간 위 상자는 처음 하차 팔레트로. 남는 줄 0개 지점은 없애고, 1 · 1 남은 지점은 한 줄로 이음(`JoinAt`).
        /// </summary>
        public static int Remove(List<ConveyorBelt> belts, List<BeltJunction> junctions, float rate)
        {
            var refund = 0;
            foreach (var belt in belts)
            {
                if (belt == null) continue;
                refund += Mathf.FloorToInt(belt.Cost * rate);
                belt.Dismantle();
            }
            foreach (var junction in junctions)
            {
                if (junction == null) continue;
                refund += Mathf.FloorToInt(junction.Cost * rate);
                if (junction.Inputs.Count == 1 && junction.Outputs.Count == 1) JoinAt(junction);
                else
                {
                    junction.gameObject.SetActive(false);
                    Destroy(junction.gameObject);
                }
            }
            return refund;
        }

        /// <summary>위 상자 · 게이트 중 keep(거리)인 것을 target으로 (target 거리 = 거리 + shift). 이 벨트 순서(0 = End 쪽)대로 붙인다.</summary>
        void MoveContents(ConveyorBelt target, System.Func<float, bool> keep, float shift)
        {
            foreach (var slot in slots)
            {
                if (!keep(slot.Distance)) continue;
                var moved = slot;
                moved.Distance += shift;
                if (moved.Body != null) moved.Body.transform.SetParent(target.transform, true);
                target.Append(moved);
            }
            foreach (var gate in gates)
            {
                if (gate != null && keep(gate.Distance)) BeltGate.Create(target, gate.Distance + shift);
            }
        }

        /// <summary>내용을 옮긴 뒤 이 벨트만 없앤다 (상자는 되돌리지 않음 — 이미 옮김).</summary>
        void Retire()
        {
            slots.Clear();
            Changed();
            foreach (var gate in new List<BeltGate>(gates))
            {
                if (gate != null) Destroy(gate.gameObject);
            }
            gates.Clear();
            if (start is BeltJunction from && from != null) from.Detach(this);
            if (end is BeltJunction to && to != null) to.Detach(this);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        /// <summary>
        /// 모듈 재배치 때 같이 철거할 벨트인가 (GDD 7.7): Start · End가 그 공간 안이거나, 경로가 그 공간 바닥을 지나감.
        /// </summary>
        public bool Touches(Site.Area area)
        {
            if (area == null) return false;
            if (Owned(start, area) || Owned(end, area)) return true;
            var half = area.HalfSize - Vector2.one * 0.05f; // 경계선 위는 안 침
            var rect = Interaction.InteractionZone.FootprintRect(area.Root, half);
            for (var i = 1; i < points.Count; i++)
            {
                var length = Vector3.Distance(points[i - 1], points[i]);
                var steps = Mathf.Max(1, Mathf.CeilToInt(length / 0.5f));
                for (var k = 0; k <= steps; k++)
                {
                    var p = Vector3.Lerp(points[i - 1], points[i], (float)k / steps);
                    if (rect.Contains(new Vector2(p.x, p.z))) return true;
                }
            }
            return false;
        }

        /// <summary>점 p에서 이 벨트 경로까지 가장 가까운 거리 (설치 상태에서 누른 벨트 찾기).</summary>
        public float DistanceTo(Vector3 p)
        {
            var best = float.MaxValue;
            for (var i = 1; i < points.Count; i++)
            {
                var ab = points[i] - points[i - 1];
                var t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(p - points[i - 1], ab) / ab.sqrMagnitude) : 0f;
                var q = points[i - 1] + ab * t;
                best = Mathf.Min(best, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(q.x, q.z)));
            }
            return best;
        }

        static bool Owned(object part, Site.Area area) => part is Component c && c != null && area.Owns(c);

        void OnEnable() { registration.Enable(this); tick.Start(this); }

        void OnDisable() { registration.Disable(this); tick.Stop(this); }

        void APC.Core.IUpdate.OnUpdate()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f || (start as Object) == null || (end as Object) == null || Halted) return; // 게이트를 지나는 동안 멈춤 (M28-4)
            var config = database.Logistics;
            var spacing = config.BeltCellSize;
            var speed = spacing * config.BeltCellsPerSecond;

            // shortcut: 뛰어오르는 중인 맨 앞(길이 0에 가까운 벨트)은 넘기지 않음 — 벨트는 1m 넘게만 놓임
            if (HasArrived && slots[0].Body == null && end.CanTakeFromBelt(this, slots[0].Info))
            {
                var front = slots[0].Info;
                end.ReceiveFromBelt(this, in front);
                slots.RemoveAt(0);
                Changed();
            }
            if (!HasArrived && (slots.Count > 0 || end.HasBeltSpace)) FlowArrows(speed * dt); // 맨 앞 상자가 막혔거나, 빈 채로 끝이 가득 차 더 못 보내면 벨트도 선 것으로 보이게

            // 앞 화물과 한 칸 간격을 두고 따라감 (End가 막히면 줄지어 멈춤)
            var limit = length;
            var now = Time.time;
            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (now < slot.LandTime) // 올라가는 점프 중: 첫 칸을 차지한 채 기다림
                {
                    limit = slot.Distance - spacing;
                    continue;
                }
                var d = Mathf.Max(slot.Distance, Mathf.Min(slot.Distance + speed * dt, limit));
                limit = d - spacing;
                if (slot.Body == null && d == slot.Distance) continue;
                if (slot.Body != null) // 첫 칸에 내려앉음 → 데이터로 (그사이 바뀐 값은 GameObject 쪽)
                {
                    slot.Info = slot.Body.Info;
                    slot.Body.transform.DOKill();
                    slot.Body.Release();
                    slot.Body = null;
                }
                slot.Distance = d;
                slots[i] = slot;
                version++;
            }

            if (fedFrame != Time.frameCount)
            {
                fedFrame = Time.frameCount;
                FeedAll();
            }
        }

        /// <summary>첫 칸이 비었다 (Start가 하나 올리거나 지점이 넘길 수 있음).</summary>
        internal bool ReadyToFeed => slots.Count == 0 || slots[^1].Distance >= database.Logistics.BeltCellSize;

        /// <summary>맨 앞 상자가 End에 닿아 기다린다 — 합류 지점이 차례를 정할 때 (M40).</summary>
        internal bool HasArrived => slots.Count > 0 && slots[0].Distance >= length;

        /// <summary>지점에서 넘겨받은 상자를 첫 칸(거리 0)에 바로 놓는다 — 지점 = 이 구간의 시작점이라 위치가 이어진다 (M40).</summary>
        internal void PushFromStart(in CargoInfo cargo) => Append(new Slot { Info = cargo });

        /// <summary>벨트 위 거리 distance 자리에 그 상자를 GameObject로 만든다 (End의 더미로 날아갈 때 · 철거로 되돌릴 때).</summary>
        internal Cargo Spawn(in CargoInfo info, float distance)
        {
            Pose(distance, out var position, out var rotation);
            var cargo = cargoPool.Spawn(info.Item, info.State, null, position);
            cargo.transform.rotation = rotation;
            cargo.Become(in info);
            return cargo;
        }

        void Append(Slot slot)
        {
            if (!tracked && cargoPool != null) // 처음 상자가 올라올 때 그림 목록에 (CargoRenderer)
            {
                cargoPool.Drawn.Add(this);
                tracked = true;
            }
            slots.Add(slot);
            Changed();
        }

        void Changed() => version++;

        // ── 그림 (CargoRenderer) ─────────────────────────────
        Transform ICargoDrawn.Root => transform;
        bool ICargoDrawn.Visible => slots.Count > 0;
        bool ICargoDrawn.Forgotten => destroyed;
        int ICargoDrawn.Version => version;
        bool ICargoDrawn.Animating => false;
        /// <summary>플레이어를 가리는 동안 벨트 위 상자에도 구멍 (WallCutout, 2026-12-28).</summary>
        public bool Holed
        {
            set { if (holed != value) { holed = value; Changed(); } }
        }

        bool ICargoDrawn.Cut => holed;
        bool holed;
        CargoRenderer.PileCache ICargoDrawn.RenderCache { get; set; }
        bool destroyed;

        void ICargoDrawn.ForEachDrawn<T>(ref T visitor)
        {
            foreach (var slot in slots)
            {
                if (slot.Body != null) continue;
                Pose(slot.Distance, out var position, out var rotation);
                visitor.VisitWorld(in slot.Info, position, rotation);
            }
        }

        /// <summary>한 프레임에 한 번: 첫 칸이 빈 벨트마다 Start에서 하나 올린다. 오래 못 받은 벨트부터 → 같은 Start의 벨트끼리 번갈아.</summary>
        static readonly List<ConveyorBelt> ready = new(); // 매 프레임 새로 만들지 않음 (최적화 3차 C1)

        void FeedAll()
        {
            ready.Clear();
            foreach (var belt in registration.Registry ?? None)
            {
                if (belt.ReadyToFeed && (belt.start as Object) != null && (belt.end as Object) != null) ready.Add(belt);
            }
            ready.Sort((a, b) => a.lastFeed.CompareTo(b.lastFeed));
            foreach (var belt in ready)
            {
                var cargo = belt.start.TakeForBelt(belt.end);
                if (cargo == null) continue;
                belt.lastFeed = Time.time;
                cargo.transform.DOKill();
                cargo.transform.SetParent(belt.transform, true);
                // 꺼낸 자리 → 벨트 첫 점: 플레이어가 집을 때와 같은 포물선 (GDD 7.7). 내려앉으면 데이터로
                var carry = database.Carry;
                belt.Append(new Slot { Info = cargo.Info, Body = cargo, LandTime = Time.time + carry.FlyDuration });
                belt.Pose(0f, out var position, out var rotation);
                cargo.transform.DOJump(position, carry.JumpPower, 1, carry.FlyDuration);
                cargo.transform.DORotateQuaternion(rotation, carry.FlyDuration);
            }
        }

        /// <summary>경로 위 거리 → 바닥 위치 · 진행 방향 (스캔 구역 놓기).</summary>
        public void PoseAt(float distance, out Vector3 point, out Vector3 direction)
        {
            Pose(distance, out var position, out var rotation);
            point = new Vector3(position.x, 0f, position.z);
            direction = rotation * Vector3.forward;
        }

        /// <summary>바닥 점 p에 가장 가까운 경로 위 거리.</summary>
        public float DistanceAlong(Vector3 p)
        {
            var best = float.MaxValue;
            var result = 0f;
            var walked = 0f;
            for (var i = 1; i < points.Count; i++)
            {
                var ab = points[i] - points[i - 1];
                var segment = ab.magnitude;
                var t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(p - points[i - 1], ab) / ab.sqrMagnitude) : 0f;
                var q = points[i - 1] + ab * t;
                var d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(q.x, q.z));
                if (d < best)
                {
                    best = d;
                    result = walked + segment * t;
                }
                walked += segment;
            }
            return result;
        }

        /// <summary>경로 위 거리 → 화물 위치 · 방향 (벨트 위 높이).</summary>
        void Pose(float distance, out Vector3 position, out Quaternion rotation)
        {
            var height = database.Logistics.BeltHeight;
            position = points.Count > 0 ? points[0] : transform.position;
            rotation = Quaternion.identity;
            for (var i = 1; i < points.Count; i++)
            {
                var segment = Vector3.Distance(points[i - 1], points[i]);
                if (distance > segment && i < points.Count - 1)
                {
                    distance -= segment;
                    continue;
                }
                var dir = (points[i] - points[i - 1]).normalized;
                position = points[i - 1] + dir * Mathf.Min(distance, segment) + Vector3.up * height;
                rotation = Quaternion.LookRotation(dir);
                return;
            }
        }

        /// <summary>
        /// shortcut: 구간마다 회색 판 하나 (화살표 · 움직이는 무늬 없음) — 벨트 모델이 오면 교체 (GDD 7.7).
        /// 구간마다 막는 상자(충돌체 + 네비메시 장애물 carving) — 사람 · 알바가 못 지나감 (M20-4). 충돌체가 바닥으로 구워지지 않게 굽기에서 뺀다 (선반과 같음).
        /// </summary>
        void BuildVisual()
        {
            var config = database.Logistics;
            var width = Width;
            gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
            for (var i = 1; i < points.Count; i++)
            {
                var a = points[i - 1];
                var b = points[i];
                var block = new GameObject("BeltBlock");
                block.transform.SetParent(transform, false);
                block.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(b - a));
                var size = new Vector3(width, config.BeltBlockHeight, Vector3.Distance(a, b) + width);
                var center = new Vector3(0f, config.BeltBlockHeight * 0.5f, 0f);
                var box = block.AddComponent<BoxCollider>();
                box.center = center;
                box.size = size;
                var obstacle = block.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                obstacle.center = center;
                obstacle.size = size;
                obstacle.carving = true;
            }
            if (config.BeltLine.model == null)
            {
                for (var i = 1; i < points.Count; i++)
                {
                    var a = points[i - 1];
                    var b = points[i];
                    var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(piece.GetComponent<Collider>());
                    piece.name = "BeltPiece";
                    piece.transform.SetParent(transform, false);
                    piece.transform.SetPositionAndRotation((a + b) * 0.5f + Vector3.up * config.BeltHeight * 0.5f, Quaternion.LookRotation(b - a));
                    piece.transform.localScale = new Vector3(width, config.BeltHeight, Vector3.Distance(a, b) + width); // 꺾이는 곳이 이어지게 끝을 늘림
                    if (config.BeltMaterial != null) piece.GetComponent<Renderer>().sharedMaterial = config.BeltMaterial;
                }
                return;
            }
            BuildPieces(config);
        }

        /// <summary>
        /// 1m 조각 깔기 (M36-2 C, 2026-12-07): 꺾인 점 = 커브 한 칸, 그 사이 직선은 1m 조각 — 남는 길이는 같은 구간 조각들을 고르게 늘여 맞춤(시설 변에서 나오는 토막).
        /// 하차 팔레트 쪽 첫 칸 = 시작 끝, 분류 작업대 쪽 마지막 칸 = 도착 끝(M40-9로 끝 칸은 늘 곧음). 지점 쪽 끝은 지점 모델이 반 칸을 차지.
        /// </summary>
        void BuildPieces(Data.LogisticsConfig config)
        {
            var points = new List<Vector3> { this.points[0] }; // 모양만: 겹친 점 · 안 꺾이는 점(꺾임 지정 뒤 일직선)은 빼서 직선 조각으로 (2026-12-07 버그)
            for (var i = 1; i < this.points.Count; i++)
            {
                var p = this.points[i];
                if ((p - points[^1]).sqrMagnitude < 0.0001f) continue;
                if (points.Count >= 2 && Vector3.Cross(points[^1] - points[^2], p - points[^1]).sqrMagnitude < 0.0001f) points[^1] = p;
                else points.Add(p);
            }
            var last = points.Count - 1;
            for (var i = 1; i < points.Count; i++)
            {
                var a = points[i - 1];
                var b = points[i];
                var dir = (b - a).normalized;
                var cutA = i - 1 > 0 || start is BeltJunction ? 0.5f : 0f; // 꺾인 점 · 지점 칸 절반은 커브 · 지점 몫
                var cutB = i < last || end is BeltJunction ? 0.5f : 0f;
                var span = Vector3.Distance(a, b) - cutA - cutB;
                var count = Mathf.Max(1, Mathf.RoundToInt(span));
                var size = span / count;
                for (var k = 0; span > 0.05f && k < count; k++)
                {
                    var piece = i == 1 && k == 0 && !(start is BeltJunction) ? config.BeltLineStart
                        : i == last && k == count - 1 && !(end is BeltJunction) ? config.BeltLineEnd
                        : config.BeltLine;
                    var tile = Place(piece.model != null ? piece : config.BeltLine, a + dir * (cutA + size * (k + 0.5f)), dir);
                    tile.transform.localScale = new Vector3(1f, 1f, size);
                }
                if (i < last)
                {
                    var next = (points[i + 1] - b).normalized;
                    Place(Vector3.Cross(dir, next).y > 0f ? config.BeltCurveRight : config.BeltCurveLeft, b, dir);
                }
            }
            if (config.BeltArrowMaterial != null) BuildArrows(points, config.BeltArrowMaterial);
        }

        const float ArrowHeight = 0.36f;        // 벨트 고무판 윗면 0.35 바로 위 (모델의 삼각형 윗면과 같음)
        const float ArrowStripHalfWidth = 0.22f;
        const float EndTrim = 0.12f;            // 끝 조각은 고무판이 여기서 아래로 꺾인다
        const float JunctionTrim = 0.3f;        // 지점 지붕 밑에서 사라지고, 다른 줄의 띠와 겹치지 않게
        static readonly int OffsetId = Shader.PropertyToID("_Offset");
        static readonly int SpacingId = Shader.PropertyToID("_Spacing");
        Material arrowMaterial; // 벨트마다 하나 — 따로 멈춰야 해서
        Mesh arrowMesh;
        float arrowOffset;

        /// <summary>
        /// 흐르는 삼각형 띠 (2026-12-12): 경로를 따라 메시 하나, 꺾인 점은 호로 돌린다. uv는 셰이더(APC/BeltArrow) 머리 주석.
        /// 경로 거리는 상자와 같은 자(꺾인 점까지 곧게 잰 길이)라 커브를 지나도 상자와 어긋나지 않는다.
        /// </summary>
        void BuildArrows(List<Vector3> path, Material source)
        {
            var from = start is BeltJunction ? JunctionTrim : EndTrim;
            var to = length - (end is BeltJunction ? JunctionTrim : EndTrim);
            if (to <= from) return;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector4>();
            void Add(Vector3 at, Vector3 heading, float distance)
            {
                var right = Vector3.Cross(Vector3.up, heading) * ArrowStripHalfWidth;
                at.y = ArrowHeight;
                vertices.Add(at - right);
                vertices.Add(at + right);
                uvs.Add(new Vector4(-ArrowStripHalfWidth, distance, distance - from, to - distance));
                uvs.Add(new Vector4(ArrowStripHalfWidth, distance, distance - from, to - distance));
            }

            var last = path.Count - 1;
            var walked = 0f;
            Add(path[0] + (path[1] - path[0]).normalized * from, (path[1] - path[0]).normalized, from);
            for (var i = 1; i < last; i++)
            {
                var dir = (path[i] - path[i - 1]).normalized;
                var next = (path[i + 1] - path[i]).normalized;
                var before = Vector3.Distance(path[i - 1], path[i]);
                var after = Vector3.Distance(path[i], path[i + 1]);
                walked += before;
                var radius = Mathf.Max(0f, Mathf.Min(0.5f, i == 1 ? before - from : before * 0.5f, i + 1 == last ? after - (length - to) : after * 0.5f));
                const int steps = 48; // 거칠면 커브에서 삼각형 변이 톱니처럼 보임 (안팎 길이가 달라 사각형마다 uv가 꺾임)
                for (var k = 0; k <= steps; k++)
                {
                    var t = (float)k / steps;
                    var sin = Mathf.Sin(t * Mathf.PI * 0.5f);
                    var cos = Mathf.Cos(t * Mathf.PI * 0.5f);
                    Add(path[i] + (next - dir + dir * sin - next * cos) * radius, dir * cos + next * sin, walked + radius * (2f * t - 1f));
                }
            }
            var final = (path[last] - path[last - 1]).normalized;
            Add(path[last] - final * (length - to), final, to);
            Debug.Assert(Mathf.Abs(walked + Vector3.Distance(path[last - 1], path[last]) - length) < 0.01f, "벨트 삼각형 띠 길이가 경로와 다름", this);

            var triangles = new List<int>();
            for (var v = 0; v + 3 < vertices.Count; v += 2) triangles.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
            arrowMesh = new Mesh { name = "BeltArrows" };
            arrowMesh.SetVertices(vertices);
            arrowMesh.SetUVs(0, uvs);
            arrowMesh.SetTriangles(triangles, 0);
            arrowMaterial = new Material(source);
            var strip = new GameObject("BeltArrows");
            strip.transform.SetParent(transform, false);
            strip.AddComponent<MeshFilter>().sharedMesh = arrowMesh;
            var arrows = strip.AddComponent<MeshRenderer>();
            arrows.sharedMaterial = arrowMaterial;
            arrows.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arrows.receiveShadows = false;
        }

        void FlowArrows(float distance)
        {
            if (arrowMaterial == null) return;
            arrowOffset = Mathf.Repeat(arrowOffset + distance, arrowMaterial.GetFloat(SpacingId));
            arrowMaterial.SetFloat(OffsetId, arrowOffset);
        }

        void OnDestroy()
        {
            destroyed = true;
            Destroy(arrowMaterial);
            Destroy(arrowMesh);
        }

        GameObject Place(Data.BeltPiece piece, Vector3 at, Vector3 forward)
        {
            if (piece.model == null) return null;
            var tile = Core.Spawn.Instantiate(piece.model, at, Quaternion.LookRotation(forward) * Quaternion.Euler(0f, piece.yaw, 0f), transform);
            tile.name = piece.model.name;
            if (database.Logistics.BeltArrowMaterial != null) // 멈춘 삼각형 대신 BuildArrows의 띠
            {
                foreach (Transform child in tile.transform)
                {
                    if (child.name.EndsWith("_Arrow")) Destroy(child.gameObject);
                }
            }
            return tile;
        }
    }
}
