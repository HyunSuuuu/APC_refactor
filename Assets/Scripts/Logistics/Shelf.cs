using APC.Data;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 선반 오브젝트 하나의 보관함 (GDD 7.4 · 19b, M31-2 2026-11-30: 랙 1개 = 선반 오브젝트 1개 — 옛 M20-2는 구역 하나에 랙 4개 통합).
    /// 선반 모델(`ShelfModel`, 바로 아래 자식)에 상자가 실제로 올라가고 수량(3/6)을 표시한다. 앞 작업 줄의 ShelfZone으로 넣고 꺼낸다.
    /// 모델이 여럿이면 칸 순서 = 모델을 돌아가며 하나씩.
    /// 화면에는 제자리 칸 수(선반 1개 12 · 노랑 8)까지만 상자를 그린다 — 넘는 상자는 더미 뒤쪽에 데이터로만(`VisibleMax`) 두었다가
    /// 앞 칸이 비면 당겨져 보인다 (2026-12-10, R9-1: 모든 상자가 데이터 — 옛 `packed` 목록을 더미 하나로 합침).
    /// </summary>
    public sealed class Shelf : MonoBehaviour, IOverflowStorage, APC.Core.ILateUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        APC.Core.Registration<Shelf> registration; // 켜진 동안 Registry<Shelf>에 (옛 Find — 남김 다시 고치기)
        [Inject] void BindRegistry(APC.Core.Registry<Shelf> registry) => registration.Bind(registry, this);

        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        [Inject] Visuals.LabelSpread labelSpread; // 옛 Billboard 정적 목록 (남김 다시 고치기)
        [Inject] APC.Logistics.Warehouse warehouse; // R2-5
        [Inject] CargoPool cargoPool; // R2-5
        [Inject] APC.Site.FullMap fullMap; // 전체 맵 프로토타입 씬에만 (R14)
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // 4단계 선반(12.55m)이 앞에 있어도 1단계 선반의 글자(4.6m)가 그 위로 나오는 거리: (12.55 − 4.6) × √2 = 11.3m (카메라 45°) + 여유 (2026-12-13 사용자)
        internal const float LabelPull = 14f;

        [SerializeField, Tooltip("상자 부모 (Shelf 로컬 원점 · 회전 · 크기 그대로인 자식)")] Transform boxRoot;
        [SerializeField] TMP_Text countLabel;
        [SerializeField, Range(0.3f, 1f), Tooltip("선반에 올라간 상자 크기 배율 (선반 칸 밖으로 안 튀어나오게, 2026-12-02)")] float boxScale = 0.8f;

        [Header("단계 모델 (M47-4, Prop_2 선반)")]
        [SerializeField, Tooltip("1 ~ 4단계 모델 — 지금 단계만 켠다. 비우면 모양 그대로")] GameObject[] stageModels;
        [SerializeField, Tooltip("단계별 상자 단 수 (그 모델의 판 수) — 선반 모델마다 Levels로 넣는다")] int[] stageLevels;
        [SerializeField, Tooltip("단계별 수량 글자 높이 (모델 꼭대기 위)")] float[] labelHeights;
        [SerializeField, Tooltip("넘침 흔들림 · 고장 기울임 대상. 비우면 선반 모델(ShelfModel)마다")] Transform shakeRoot;

        readonly ReactiveProperty<int> count = new(0);
        CargoPile pile;
        ShelfModel[] models;
        readonly System.Collections.Generic.List<Renderer> modelRenderers = new(); // 단계 모델 전부 (꺼진 것도) — 컷아웃
        bool cutout;
        int capacity;
        int savedCapacity; // 고장 난 동안 (용량 0) 원래 용량
        bool broken;
        int naturalSlots;
        int stage = 1;

        public ItemDefinition Item { get; private set; }
        public int Capacity => capacity;
        public ReadOnlyReactiveProperty<int> Count => count;
        public bool HasSpace => Stored < Limit;
        public int FreeSpace => Mathf.Max(0, Limit - Stored);

        /// <summary>실제로 넣을 수 있는 최대 = 정량 × `ShelfOverfillRatio`(1.5, 2026-12-12 사용자). 정량을 넘으면 StorageOverflow가 확률로 터뜨림.</summary>
        public int Limit => Mathf.FloorToInt(capacity * database.Logistics.ShelfOverfillRatio);

        /// <summary>선반 모델 수 (A~C 4 · D 랙 4).</summary>
        public int ModelCount => models.Length;

        /// <summary>수량 글자 (떠오르는 알림 글자의 원본으로도 쓴다).</summary>
        public TMP_Text CountLabel => countLabel;

        void Awake()
        {
            models = GetComponentsInChildren<ShelfModel>(true);
            if (models.Length == 0) GameLog.Warn($"[Shelf] {name} 아래에 선반 모델이 없습니다.", this);
            GetComponentsInChildren(true, modelRenderers); // 아직 상자가 없는 때 — 모델(Model/Level*)과 글자뿐
            if (countLabel != null) modelRenderers.Remove(countLabel.GetComponent<Renderer>());
            pile = new CargoPile(boxRoot, SlotPosition, () => database.Carry, () => cargoPool) { Scale = boxScale };
            ApplyStageLook();
            if (shakeRoot != null) ShakeTargets = new[] { shakeRoot };
            else
            {
                ShakeTargets = new Transform[models.Length];
                for (var i = 0; i < models.Length; i++) ShakeTargets[i] = models[i].transform;
            }
            Repair = StorageOverflow.Attach(gameObject, this, boxRoot, isShelf: true).Repair; // 90% 떨림 · 가득 5초 뒤 연기 내며 터짐 → 고장 (2026-12-09 · 10)
        }

        // 플레이어를 가리는 동안만 모델 · 상자에 구멍을 뚫는다 (2026-12-13). 날아오는 상자는 착지한 뒤부터 — 손에서 떠나자마자 사라져 보이지 않게
        void APC.Core.ILateUpdate.OnLateUpdate()
        {
            var covers = false;
            foreach (var r in modelRenderers)
                if (r.gameObject.activeInHierarchy && Visuals.WallCutout.Covers(r.bounds)) { covers = true; break; }
            if (covers == cutout) return;
            cutout = covers;
            foreach (var r in modelRenderers) Visuals.WallCutout.CutShelf(r, covers);
            pile.Cut = covers; // 쌓인 상자 (날아오는 상자는 GameObject라 안 뚫림 — 착지한 뒤부터)
        }

        /// <summary>넘침 흔들림 · 고장 기울임 대상 (StorageOverflow, M47-4).</summary>
        public Transform[] ShakeTargets { get; private set; }

        /// <summary>넘쳐서 고장 났을 때 수리 (2026-12-10).</summary>
        public StorageRepair Repair { get; private set; }

        public int Stored => pile.Count;

        /// <summary>쌓인 상자 데이터 (읽기만 — 넘침 · 그림).</summary>
        public CargoPile Pile => pile;

        /// <summary>넘침으로 올라간 상자를 모두 뺀다 — 화면에 있는 것만 넘김(흩뿌린 뒤 Release), 칸 밖 상자는 지운다.</summary>
        public void DumpAll(System.Collections.Generic.List<Cargo> into)
        {
            pile.DropFrom(naturalSlots);
            for (var i = pile.Count - 1; i >= 0; i--) into.Add(pile.RemoveAt(i));
            count.Value = 0;
        }

        /// <summary>고장 (터진 뒤 수리 전, 2026-12-10): 용량 0 = 넣기 · 빈자리 계산이 모두 막힌다.</summary>
        public void SetBroken(bool value)
        {
            if (broken == value) return;
            broken = value;
            if (value) savedCapacity = capacity;
            capacity = value ? 0 : savedCapacity;
            if (!value) countLabel.SetText("{0}/{1}", count.Value, capacity);
        }

        void OnDestroy()
        {
            pile.Forget();
            count.Dispose();
            if (warehouse != null) warehouse.Unregister(this);
        }

        /// <summary>1단계 용량 (랙 1개 = 선반 6 · 팔레트 랙 4, M31-2). 단계 용량은 `CapacityAt`.</summary>
        public int BaseCapacity { get; private set; }

        /// <summary>이 선반의 강화 단계 (M31-2: 선반마다 따로, 1부터). 보관함에 들어가도 유지 (M31-3).</summary>
        public int Stage
        {
            get => stage;
            set
            {
                stage = Mathf.Max(1, value);
                ApplyStageLook();
            }
        }

        // 단계 모델만 켜고 제자리 칸 · 글자 높이를 맞춘다. 칸이 늘면 기억만 하던 상자로 채운다 (아래 단 칸 자리는 단계마다 같음)
        void ApplyStageLook()
        {
            var i = stage - 1;
            if (stageModels != null && stageModels.Length > 0)
            {
                i = Mathf.Min(i, stageModels.Length - 1);
                for (var k = 0; k < stageModels.Length; k++)
                    if (stageModels[k] != null) stageModels[k].SetActive(k == i);
            }
            if (stageLevels != null && stageLevels.Length > 0)
                foreach (var model in models) model.Levels = stageLevels[Mathf.Min(i, stageLevels.Length - 1)];
            if (labelHeights != null && labelHeights.Length > 0 && countLabel != null)
            {
                var height = labelHeights[Mathf.Min(i, labelHeights.Length - 1)];
                if (countLabel.TryGetComponent<Visuals.Billboard>(out var billboard)) billboard.SetHeight(height);
            }
            naturalSlots = 0;
            foreach (var model in models) naturalSlots += model.NaturalSlots;
            pile.VisibleMax = naturalSlots; // 칸이 늘면 기억만 하던 상자가 그 칸에 보인다
            pile.Scale = PlacedScale; // 상자 크기 배율 (원본 PlacedScale — Awake엔 설정이 아직 없을 수 있어 여기서)
            pile.Relayout();
        }

        /// <summary>단계 용량 (GDD 7.4): 단계마다 모델 1개당 `shelfStageStepPerModel`(2)칸씩 → 랙 1개 6 · 8 · 10.</summary>
        public int CapacityAt(int stage)
        {
            var config = database.Logistics;
            return BaseCapacity == config.ShelfCapacity ? config.GetShelfStageCapacity(stage) // 선반 30 · 45 · 60 · 90 (M46-8)
                : BaseCapacity + config.ShelfStageStepPerModel * ModelCount * (stage - 1);
        }

        /// <summary>선반 단계 (GDD 7.4): 용량만 바뀌고 모양 · 상자는 그대로.</summary>
        public void SetCapacity(int value)
        {
            if (broken)
            {
                savedCapacity = value; // 고친 뒤 이 용량
                return;
            }
            capacity = value;
            countLabel.SetText("{0}/{1}", count.Value, capacity);
        }

        public void Setup(ItemDefinition item, int shelfCapacity)
        {
            Item = item;
            BaseCapacity = shelfCapacity;
            capacity = Stage > 1 ? CapacityAt(Stage) : shelfCapacity; // 단계를 먼저 올렸으면 그 용량 (M56-14: [최종 형태]에서 Setup이 늦게 돌아 30으로 돌아감)

            if (cutout) // 구멍 뚫린 재질 사본을 칠하면 끌 때 색이 사라진다 → 원래 재질로 되돌려 칠하고 LateUpdate가 다시 뚫는다
            {
                foreach (var r in modelRenderers) Visuals.WallCutout.CutShelf(r, false);
                cutout = false;
            }
            foreach (var model in models)
                if (model.IconRenderer != null) Visuals.TintedMaterials.Apply(model.IconRenderer, item.TapeColor);

            count.Subscribe(n => countLabel.SetText("{0}/{1}", n, capacity)).AddTo(this);
            var full = fullMap != null; // 전체 맵: 글자 대신 게이지 (StorageOverflow)
            if (!full && cameraRig != null) cameraRig.HideWhenZoomedOut(countLabel, this); // 줌아웃하면 용량 글자 숨김 (2026-11-30)
            if (!countLabel.TryGetComponent<Visuals.Billboard>(out var billboard)) return;
            billboard.PullToCamera = LabelPull;
            if (full) return;
            billboard.KeepApart(countLabel, labelSpread);
        }

        /// <summary>상자 크기 배율이 바뀜 (CargoPool).</summary>
        internal void Relayout()
        {
            pile.Scale = PlacedScale;
            pile.Relayout();
        }

        public void Store(Cargo cargo)
        {
            var fly = database.Carry.FlyDuration;
            if (pile.Count < naturalSlots)
            {
                pile.Add(cargo);
                cargo.transform.DOScale(PlacedScale, fly);
            }
            else
            {
                // 칸이 다 참: 선반 안으로 날아 들어가 사라지고 데이터만 남는다 (옛 packed — 색 · 창고 거침만 기억, 꺼내면 선반 출처)
                pile.Add(new CargoInfo { Item = cargo.Item, Origin = CargoOrigin.Shelf, Premium = cargo.Premium });
                var t = cargo.transform;
                t.DOKill();
                t.SetParent(null, true);
                t.DOJump(boxRoot.TransformPoint(SlotPosition(naturalSlots - 1)), 1f, 1, fly);
                t.DOScale(0f, fly).SetEase(Ease.InQuad).OnComplete(cargo.Release);
            }
            count.Value = Stored;
        }

        // 꺼낸 상자는 원래 크기로. 칸이 비면 뒤쪽(칸 밖) 상자가 당겨져 보인다
        Cargo Remove(int index)
        {
            var cargo = pile.RemoveAt(index);
            cargo.transform.localScale = Vector3.one;
            cargo.TakenFrom = this;
            count.Value = Stored;
            return cargo;
        }

        /// <summary>디버그 [최종 형태]: 오래 굴린 창고처럼 상자를 이만큼까지 채워 둔다 (데이터만 — 날아오는 연출 없음).</summary>
        public void DebugStock(int to)
        {
            while (Stored < to) pile.Add(new CargoInfo { Item = Item, Origin = CargoOrigin.Shelf });
            count.Value = Stored;
        }

        /// <summary>올라간 상자를 모두 없앤다 (배치에서 빼고 [적용], M31-5 — 남은 상자는 삭제).</summary>
        public void ClearCargo()
        {
            pile.Clear();
            count.Value = 0;
        }

        /// <summary>맨 마지막에 넣은 상자를 꺼낸다 (M4 수거 존).</summary>
        public Cargo TakeOne() => TakeLast(null);

        /// <summary>이 색 상자 수 = 상차로 내보낼 수 있는 수 (검수 없앰, M45-2 — 옛 M25-2). 알바 판단마다 불린다.</summary>
        public int CountReady
        {
            get
            {
                var n = 0;
                for (var i = 0; i < pile.Count; i++)
                {
                    if (pile[i].Item == Item) n++;
                }
                return n;
            }
        }

        /// <summary>이 색 상자를 뒤에서부터 꺼낸다 (상차용).</summary>
        public Cargo TakeReady() => TakeLast(Item);

        // 최근에 넣은 것부터 = 더미 뒤에서부터 (칸 밖 상자가 먼저 — 옛 packed 먼저와 같은 순서)
        /// <param name="only">그 색만 (null = 아무거나).</param>
        Cargo TakeLast(ItemDefinition only)
        {
            for (var i = pile.Count - 1; i >= 0; i--)
            {
                if (only != null && pile[i].Item != only) continue;
                var hidden = i >= naturalSlots;
                var cargo = Remove(i);
                if (hidden) cargo.transform.SetParent(null, true); // 칸 밖 상자는 맨 위 칸 자리에서 나와 바로 손으로 (옛 Unpack)
                return cargo;
            }
            return null;
        }

        /// <summary>선반 위에서 쓰는 상자 크기 배율 — 판 간격이 고정이라 1보다 커지지 않는다 (배율 1에서 이미 칸이 거의 꽉 참). R14: 설정을 인자로 (옛 정적 BoxSize).</summary>
        internal static float BoxSizeOf(APC.Data.GameDatabase db) => Mathf.Min(1f, Cargo.ScaleOf(db));

        /// <summary>선반에 놓인 상자 루트 크기 (겉모습이 받은 전체 배율에서 제한한 만큼 줄임).</summary>
        float PlacedScale => boxScale * BoxSizeOf(database) / Cargo.ScaleOf(database);

        // 모델을 돌아가며 한 칸씩 (빈 선반에 하나씩). boxRoot는 Shelf 로컬 원점이라 모델 로컬 TRS로 바로 계산한다.
        // 칸 밖 상자(제자리 칸 수 이상)는 맨 위 칸 자리 — 앞 칸이 비면 거기서 당겨진다 (옛: 맨 위 칸에서 다시 만들어 날림)
        Vector3 SlotPosition(int index)
        {
            if (models.Length == 0) return Vector3.zero;
            if (naturalSlots > 0 && index >= naturalSlots) index = naturalSlots - 1;
            return models[index % models.Length].SlotInParent(index / models.Length);
        }

        void OnEnable()
        {
            registration.Enable(this);
            tick.Start(this);
            pile.Shown = true;
        }

        void OnDisable()
        {
            registration.Disable(this);
            tick.Stop(this);
            pile.Shown = false; // 보관함에 들어간 선반 — 상자는 데이터로 남고 안 그림 (M31-3)
        }
    }
}
