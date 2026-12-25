using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Workshop
{
    /// <summary>작업대가 멈춘 까닭 (IdeaProposal 3.4) — 셋 중 하나만 크게 보여 준다.</summary>
    public enum StationBlock { None, NoMaterial, NoWorker, OutputFull }

    /// <summary>
    /// 작업대 1대 (IdeaProposal 3.4): 입력칸에 재료가 다 있으면 사람이 서 있는 동안(냉장고는 혼자) 게이지가 차고, 결과물이 출력칸에 쌓인다.
    /// 만들 것은 고르지 않는다 — 놓인 재료에 맞는 레시피를 알아서 (`WorkshopConfig.Recipes`에서 이 종류 · 열린 것). 출력칸이 차면 멈춘다(터지지 않음).
    /// 입력칸 · 출력칸은 쌓인 상자와 같은 `CargoPile` — 그림은 `CargoRenderer`.
    /// </summary>
    public sealed class Workstation : MonoBehaviour, IUpdate
    {
        TickSlot tick;
        [Inject] void BindTicker(Ticker ticker) => tick.Bind(ticker, this);
        Registration<Workstation> registration;
        [Inject] void BindRegistry(Registry<Workstation> registry) => registration.Bind(registry, this);
        [Inject] GameDatabase database;
        [Inject] CargoPool cargoPool;
        [Inject] WorkshopService workshop;

        [SerializeField] StationKind kind;
        [SerializeField] StationInputZone inputZone;
        [SerializeField] StationOutputZone outputZone;
        [SerializeField, Tooltip("입력칸 자리 (레시피 × 재료 순서)")] Transform[] inputRoots;
        [SerializeField, Tooltip("출력칸 자리 (레시피 순서)")] Transform[] outputRoots;
        [SerializeField, Tooltip("재료가 모이고 결과물이 튀어나오는 곳")] Transform workPoint;
        [SerializeField, Tooltip("작업 중 들썩이는 몸통 (기계)")] Transform shaker;
        [SerializeField, Min(0.3f), Tooltip("칸 하나의 앞뒤 길이 (m) — 물건 깊이에 맞춰 줄을 나눈다")] float slotDepth = 1.14f;
        [SerializeField, Min(0.1f), Tooltip("칸 하나에 쌓여 보이는 높이 (m) — 넘으면 개수 글자만")] float slotHeight = 1.15f;
        [SerializeField, Tooltip("이름 · 게이지 · 막힌 까닭이 뜨는 자리 (로컬)")] Vector3 viewSpot = new(0f, 2.9f, 0f);

        const float UsageSeconds = 20f; // 가동률을 재는 시간 (초)

        /// <summary>입력칸 하나 = 레시피 재료 하나.</summary>
        sealed class Bin
        {
            public StationRecipe Recipe;
            public RecipeInput Input;
            public CargoPile Pile;
        }

        sealed class Tray
        {
            public StationRecipe Recipe;
            public CargoPile Pile;
        }

        readonly List<Bin> bins = new();
        readonly List<Tray> trays = new();
        readonly List<Interactor> workers = new();
        readonly List<Interactor> posing = new(); // 만드는 동작 중인 사람
        readonly Dictionary<ItemDefinition, int> incoming = new(); // 벨트로 오는 중
        readonly float[] usage = new float[4]; // StationBlock마다 최근 비율 (0 = 작업 중)
        StationInfo info;
        StationRecipe current;
        StationView view;
        StationWeb web;
        bool built;
        float progress;

        public StationKind Kind => kind;
        public StationInfo Info => info ??= database.Workshop != null ? database.Workshop.Info(kind) : null;
        public string DisplayName => Info != null ? Info.displayName : kind.ToString();
        public StationInputZone InputZone => inputZone;
        public StationOutputZone OutputZone => outputZone;
        public Transform WorkPoint => workPoint;
        public bool NeedsWorker => Info == null || Info.needsWorker;
        internal Vector3 ViewSpot => viewSpot;

        /// <summary>이 작업대가 딸린 큰 냉장고 · 온장고 작업장 (성 맵). 없으면 null.</summary>
        public StationWeb Web { get { Build(); return web; } }

        /// <summary>그 라인 일을 하는 작업대인가 — 작업장에 딸린 것은 자기 라인만.</summary>
        internal bool Serves(MaterialLine line) => Web == null || web.Line == line;

        /// <summary>지금 막힌 까닭과 모자란 재료.</summary>
        public StationBlock Block { get; private set; }
        public RecipeInput Missing { get; private set; }

        /// <summary>작업 게이지 0 ~ 1.</summary>
        public float Progress => progress;
        public StationRecipe Current => current;
        public int WorkerCount => workers.Count;

        /// <summary>지금까지 만든 수 (결과물).</summary>
        public int Made { get; private set; }

        /// <summary>최근 20초 동안 그 상태였던 비율 (None = 일하는 중).</summary>
        public float Usage(StationBlock block) => usage[(int)block];

        void Build()
        {
            if (built || workshop == null || database == null || database.Workshop == null) return;
            built = true;
            web = GetComponentInParent<StationWeb>(true);
            var at = 0;
            foreach (var recipe in database.Workshop.Recipes)
            {
                if (recipe.kind != kind || web != null && !web.Makes(recipe)) continue;
                foreach (var input in recipe.inputs)
                {
                    var root = inputRoots[Mathf.Min(at++, inputRoots.Length - 1)];
                    bins.Add(new Bin { Recipe = recipe, Input = input, Pile = NewPile(root, input.items) });
                }
                trays.Add(new Tray { Recipe = recipe, Pile = NewPile(outputRoots[Mathf.Min(trays.Count, outputRoots.Length - 1)], recipe.output) });
            }
        }

        // 물건 모델 크기로 줄 수 · 층 높이를 정한다 (납작한 냉팩은 촘촘히, 상자는 두 줄)
        CargoPile NewPile(Transform root, params ItemDefinition[] items)
        {
            var size = new Vector3(0f, 0.05f, 0.05f);
            foreach (var item in items)
                if (item != null && item.BoxModel != null && item.BoxModel.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
                    size = Vector3.Max(size, filter.sharedMesh.bounds.size * item.ModelScale);
            var rows = Mathf.Max(1, Mathf.FloorToInt(slotDepth / (size.z + 0.02f)));
            var layout = new CargoGridLayout(1, rows, slotDepth / rows, size.y);
            return new CargoPile(root, i => layout.GetLocalPosition(i), () => database.Carry, () => cargoPool)
            {
                VisibleMax = rows * Mathf.Max(1, Mathf.FloorToInt(slotHeight / size.y)),
                Shown = isActiveAndEnabled,
            };
        }

        /// <summary>칸 하나 (화면 표시용): 자리 · 놓을 물건 · 지금 수 · 최대 · 열렸나.</summary>
        internal readonly struct SlotInfo
        {
            public readonly Transform Root;
            public readonly ItemDefinition Item;
            public readonly StationRecipe Recipe;
            public readonly bool Input;
            readonly CargoPile pile;
            public readonly int Capacity;
            public int Count => pile.Count;

            public SlotInfo(CargoPile pile, ItemDefinition item, StationRecipe recipe, int capacity, bool input)
            {
                this.pile = pile;
                Root = pile.Root;
                Item = item;
                Recipe = recipe;
                Capacity = capacity;
                Input = input;
            }
        }

        internal List<SlotInfo> SlotInfos()
        {
            Build();
            var list = new List<SlotInfo>();
            foreach (var bin in bins) list.Add(new SlotInfo(bin.Pile, bin.Input.items[0], bin.Recipe, bin.Input.capacity, true));
            foreach (var tray in trays) list.Add(new SlotInfo(tray.Pile, tray.Recipe.output, tray.Recipe, tray.Recipe.outputCapacity, false));
            return list;
        }

        void Start()
        {
            Build();
            view = StationView.Create(this, database, workshop);
        }

        void OnEnable()
        {
            registration.Enable(this);
            tick.Start(this);
            Show(true);
        }

        void OnDisable()
        {
            registration.Disable(this);
            tick.Stop(this);
            workers.Clear();
            Pose(false, 0f);
            Show(false);
        }

        void OnDestroy()
        {
            foreach (var bin in bins) bin.Pile.Forget();
            foreach (var tray in trays) tray.Pile.Forget();
        }

        void Show(bool on)
        {
            foreach (var bin in bins) bin.Pile.Shown = on;
            foreach (var tray in trays) tray.Pile.Shown = on;
        }

        // ── 입력칸 ─────────────────────────────

        /// <summary>그 물건을 더 받을 수 있는 수 (열린 레시피 칸만, 벨트로 오는 중은 뺌).</summary>
        public int Free(ItemDefinition item)
        {
            Build();
            var n = 0;
            foreach (var bin in bins)
                if (workshop.IsOpen(bin.Recipe) && bin.Input.Accepts(item)) n += Mathf.Max(0, bin.Input.capacity - bin.Pile.Count);
            return incoming.TryGetValue(item, out var coming) ? Mathf.Max(0, n - coming) : n;
        }

        /// <summary>열린 레시피가 받는 물건인가 (자리와 상관없이).</summary>
        public bool Takes(ItemDefinition item)
        {
            Build();
            foreach (var bin in bins) if (workshop.IsOpen(bin.Recipe) && bin.Input.Accepts(item)) return true;
            return false;
        }

        /// <summary>그 물건이 얼마나 넉넉한가 −1 ~ 1 (`WorkshopMath.Fullness`, 받지 않으면 1) — 짝이 기다리는 칸 → 빈 칸 순서로 채우게. coming = 알바가 이리로 들고 오는 수.</summary>
        public float FillOf(ItemDefinition item, int coming = 0)
        {
            Build();
            if (incoming.TryGetValue(item, out var belt)) coming += belt;
            var fill = 1f;
            foreach (var bin in bins)
            {
                if (!workshop.IsOpen(bin.Recipe) || !bin.Input.Accepts(item)) continue;
                var partner = -1;
                foreach (var other in bins)
                    if (other != bin && other.Recipe == bin.Recipe) partner = partner < 0 ? other.Pile.Count : Mathf.Min(partner, other.Pile.Count);
                fill = Mathf.Min(fill, Rules.WorkshopMath.Fullness(bin.Pile.Count + coming, partner, bin.Input.capacity));
            }
            return fill;
        }

        public bool Accepts(Cargo cargo, Interactor who)
            => cargo.State == CargoState.Normal && !cargo.Unsorted
               && (cargo.Origin == CargoOrigin.Material || (cargo.Origin == CargoOrigin.Shelf && !who.RestrictToTarget)) // 플레이어는 완성품을 선물 포장대에 바로
               && Free(cargo.Item) > 0;

        public void Put(Cargo cargo)
        {
            Build();
            Bin best = null;
            foreach (var bin in bins)
            {
                if (!workshop.IsOpen(bin.Recipe) || !bin.Input.Accepts(cargo.Item)) continue;
                if (best == null || bin.Pile.Count < best.Pile.Count) best = bin;
            }
            if (best == null) { cargo.Release(); return; }
            cargo.Origin = CargoOrigin.Material;
            best.Pile.Add(cargo);
        }

        /// <summary>벨트가 보내는 중인 수 (그만큼 빈자리를 잡아 둔다).</summary>
        internal void Expect(ItemDefinition item, int delta)
        {
            incoming.TryGetValue(item, out var n);
            incoming[item] = Mathf.Max(0, n + delta);
        }

        // ── 공급칸 (큰 냉장고 · 온장고) ─────────────────────────────

        // 재료가 없는 레시피의 출력칸 = 상자를 뜯어 나온 재료를 두는 칸 (`Ready`가 늘 0이라 스스로 만들지 않는다)
        Tray SupplyTray(ItemDefinition item)
        {
            Build();
            foreach (var tray in trays) if (tray.Recipe.inputs.Length == 0 && tray.Recipe.output == item) return tray;
            return null;
        }

        /// <summary>그 재료를 공급칸에 더 둘 수 있는 수.</summary>
        internal int SupplyRoom(ItemDefinition item) => SupplyTray(item) is { } tray ? tray.Recipe.outputCapacity - tray.Pile.Count : 0;

        /// <summary>재료 1개를 공급칸에 내놓는다.</summary>
        internal void Supply(ItemDefinition item)
        {
            if (SupplyTray(item) is not { } tray) return;
            var cargo = cargoPool.Spawn(item, CargoState.Normal, null, workPoint.position);
            cargo.Origin = CargoOrigin.Material;
            tray.Pile.Add(cargo);
        }

        /// <summary>칸에 놓인 것 전부.</summary>
        public int CargoCount
        {
            get
            {
                var n = 0;
                foreach (var bin in bins) n += bin.Pile.Count;
                foreach (var tray in trays) n += tray.Pile.Count;
                return n;
            }
        }

        /// <summary>칸을 모두 비운다 (배치에서 뺄 때).</summary>
        public void ClearCargo()
        {
            foreach (var bin in bins) bin.Pile.Clear();
            foreach (var tray in trays) tray.Pile.Clear();
        }

        // ── 출력칸 ─────────────────────────────

        public int TrayCount { get { Build(); return trays.Count; } }
        public ItemDefinition TrayItem(int index) => trays[index].Recipe.output;
        public int TrayStock(int index) => trays[index].Pile.Count;

        /// <summary>출력칸에서 1개. 없으면 null.</summary>
        public Cargo TakeFromTray(int index)
        {
            var pile = trays[index].Pile;
            if (pile.Count == 0) return null;
            var cargo = pile.RemoveAt(pile.Count - 1);
            cargo.TakenFrom = this;
            return cargo;
        }

        /// <summary>여기서 만든 완성품을 되돌려 놓는다 (넘침 허용 — 트럭이 떠난 뒤 손에 남은 것).</summary>
        public bool PutBack(Cargo cargo)
        {
            foreach (var tray in trays)
            {
                if (tray.Recipe.output != cargo.Item) continue;
                tray.Pile.Add(cargo);
                return true;
            }
            return false;
        }

        public bool Produces(ItemDefinition item)
        {
            Build();
            foreach (var tray in trays) if (tray.Recipe.output == item && workshop.IsOpen(tray.Recipe)) return true;
            return false;
        }

        /// <summary>입력칸 · 출력칸에 있는 그 물건 수.</summary>
        public int Stock(ItemDefinition item)
        {
            Build();
            var n = incoming.TryGetValue(item, out var coming) ? coming : 0;
            foreach (var bin in bins) n += CountIn(bin.Pile, item);
            foreach (var tray in trays) n += CountIn(tray.Pile, item);
            return n;
        }

        static int CountIn(CargoPile pile, ItemDefinition item)
        {
            var n = 0;
            for (var i = 0; i < pile.Count; i++) if (pile[i].Item == item) n++;
            return n;
        }

        // ── 작업 ─────────────────────────────

        /// <summary>지금 재료 · 출력 자리로 만들 수 있는 횟수 (모든 열린 레시피 합).</summary>
        public int ReadyCrafts
        {
            get
            {
                Build();
                var n = 0;
                foreach (var tray in trays) n += Ready(tray, out _);
                return n;
            }
        }

        // 그 레시피를 몇 번 만들 수 있나. full = 재료는 있는데 출력칸이 참
        int Ready(Tray tray, out bool full)
        {
            full = false;
            var recipe = tray.Recipe;
            if (!workshop.IsOpen(recipe)) return 0;
            var crafts = int.MaxValue;
            foreach (var bin in bins)
            {
                if (bin.Recipe != recipe) continue;
                var n = recipe.partialBatch ? (bin.Pile.Count + bin.Input.count - 1) / bin.Input.count : bin.Pile.Count / bin.Input.count;
                crafts = Mathf.Min(crafts, n);
            }
            if (crafts == int.MaxValue || crafts <= 0) return 0;
            var room = (recipe.outputCapacity - tray.Pile.Count) / recipe.outputCount;
            full = room <= 0;
            return Mathf.Min(crafts, Mathf.Max(0, room));
        }

        /// <summary>알바가 와서 일할 만한가 — 재료가 다 있고 출력 자리가 있다.</summary>
        internal bool WantsWorker => NeedsWorker && ReadyCrafts > 0;

        /// <summary>알바는 작업대마다 1명 (사장은 언제든 같이).</summary>
        internal bool HasRoom(Interactor who)
        {
            if (!who.RestrictToTarget) return true;
            foreach (var other in workers) if (other != who && other.RestrictToTarget) return false;
            return true;
        }

        void IUpdate.OnUpdate()
        {
            Build();
            if (!built) return;
            var dt = Time.deltaTime;
            CollectWorkers();
            var tray = Choose(out var full);
            var working = tray != null && (!NeedsWorker || workers.Count > 0);
            Missing = null;
            Block = working ? StationBlock.None
                : tray != null ? StationBlock.NoWorker
                : full ? StationBlock.OutputFull
                : StationBlock.NoMaterial;
            if (Block == StationBlock.NoMaterial) Missing = FindMissing();
            if (working)
            {
                var rate = workshop.StationSpeed;
                if (NeedsWorker)
                {
                    var hands = 0f;
                    foreach (var who in workers) hands += who.WorkSpeed;
                    rate *= hands;
                }
                progress += dt * rate / tray.Recipe.seconds;
                if (progress >= 1f) Craft(tray);
            }
            Pose(working && NeedsWorker, dt);
            var k = Mathf.Clamp01(dt / UsageSeconds);
            for (var i = 0; i < usage.Length; i++) usage[i] += ((i == (int)Block ? 1f : 0f) - usage[i]) * k;
            if (view != null) view.Refresh();
        }

        // 만드는 동안 상자 싸는 동작 + 작업대 보기 (수리와 같은 packing)
        void Pose(bool working, float dt)
        {
            for (var i = posing.Count - 1; i >= 0; i--)
            {
                var who = posing[i];
                if (working && who != null && workers.Contains(who)) continue;
                if (who != null && who.TryGetComponent<Characters.CharacterAnimator>(out var animator)) animator.UsePacking = false;
                posing.RemoveAt(i);
            }
            if (!working) return;
            foreach (var who in workers)
            {
                if (!posing.Contains(who))
                {
                    posing.Add(who);
                    if (who.TryGetComponent<Characters.CharacterAnimator>(out var animator)) animator.UsePacking = true;
                }
                var look = transform.position - who.transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) who.transform.rotation = Quaternion.RotateTowards(who.transform.rotation, Quaternion.LookRotation(look), 540f * dt);
            }
        }

        void CollectWorkers()
        {
            workers.Clear();
            if (!NeedsWorker || inputZone == null) return;
            var occupants = inputZone.Occupants;
            for (var i = 0; i < occupants.Count; i++)
            {
                var who = occupants[i];
                if (who.AllowScan && who.IsStill && who.StillTime >= database.Workshop.StartDelay
                    && (!who.RestrictToTarget || who.Target == inputZone) && !inputZone.StillDropping(who)) workers.Add(who);
            }
        }

        // 하던 레시피를 이어 하고, 못 하면 가장 많이 만들 수 있는 것
        Tray Choose(out bool full)
        {
            full = false;
            Tray best = null;
            var most = 0;
            foreach (var tray in trays)
            {
                var n = Ready(tray, out var trayFull);
                full |= trayFull;
                if (n <= 0) continue;
                if (tray.Recipe == current) { best = tray; break; }
                if (n <= most) continue;
                best = tray;
                most = n;
            }
            if (best == null) { if (!full) progress = 0f; current = null; return null; }
            if (best.Recipe != current)
            {
                current = best.Recipe;
                progress = 0f;
            }
            return best;
        }

        // 모자란 재료: 재료가 가장 많이 놓인 레시피에서 빈 칸
        RecipeInput FindMissing()
        {
            RecipeInput missing = null;
            var bestStock = -1;
            foreach (var tray in trays)
            {
                if (!workshop.IsOpen(tray.Recipe)) continue;
                var stock = 0;
                RecipeInput empty = null;
                foreach (var bin in bins)
                {
                    if (bin.Recipe != tray.Recipe) continue;
                    stock += bin.Pile.Count;
                    if (empty == null && bin.Pile.Count < (tray.Recipe.partialBatch ? 1 : bin.Input.count)) empty = bin.Input;
                }
                if (stock <= bestStock || empty == null) continue;
                bestStock = stock;
                missing = empty;
            }
            return missing;
        }

        void Craft(Tray tray)
        {
            var recipe = tray.Recipe;
            // 정확도가 낮은 알바는 가끔 실수한다 — 재료는 안 잃고 게이지만 조금 뒤로 (추가 아이디어: 효과가 없던 정확도에 쓰임)
            foreach (var who in workers)
            {
                if (!who.RestrictToTarget || who.Accuracy >= 100 || Random.value * 100f < who.Accuracy) continue;
                progress = database.Workshop.MistakeKeeps;
                if (view != null) view.Slip();
                return;
            }
            progress = 0f;
            var made = recipe.outputCount;
            var extra = 0; // 덤 장인 특성
            if (kind == StationKind.Pack) foreach (var who in workers) if (who.TryGetComponent<Staff.StaffWorker>(out var worker) && worker.Traits.RollExtra()) extra = 1;
            foreach (var bin in bins)
            {
                if (bin.Recipe != recipe) continue;
                var take = Mathf.Min(bin.Input.count, bin.Pile.Count);
                if (recipe.partialBatch) made = Mathf.Min(made, take);
                for (var i = 0; i < take; i++) Consume(bin.Pile.RemoveAt(bin.Pile.Count - 1));
            }
            made += extra;
            for (var i = 0; i < made; i++)
            {
                var cargo = cargoPool.Spawn(recipe.output, CargoState.Normal, null, workPoint.position);
                cargo.Origin = recipe.output.IsMaterial ? CargoOrigin.Material : CargoOrigin.Shelf;
                cargo.MadeAt = Time.time;
                tray.Pile.Add(cargo);
            }
            Made += made;
            foreach (var who in workers) who.NotifyWork(1);
            workshop.NotifyMade(this, recipe.output, made);
            if (shaker != null)
            {
                shaker.DOKill(true);
                shaker.DOPunchScale(new Vector3(0.06f, -0.08f, 0.06f), 0.3f, 6, 0.5f);
            }
        }

        // 재료는 작업 자리로 모여 사라진다
        void Consume(Cargo cargo)
        {
            var t = cargo.transform;
            t.DOKill();
            t.SetParent(null, true);
            t.DOJump(workPoint.position, 0.6f, 1, 0.22f).OnComplete(cargo.Release);
            t.DOScale(0.4f, 0.22f).SetEase(Ease.InQuad);
        }

        /// <summary>시연 · 테스트용: 입력칸에 바로 넣는다.</summary>
        public void DebugFill(ItemDefinition item, int count)
        {
            Build();
            for (var i = 0; i < count && Free(item) > 0; i++)
            {
                var cargo = cargoPool.Spawn(item, CargoState.Normal, null, workPoint.position);
                cargo.Origin = CargoOrigin.Material;
                Put(cargo);
            }
        }
    }
}
