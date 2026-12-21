using APC.Data;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 선반 오브젝트 하나의 보관함 (GDD 7.3 · 19b, M31-2 2026-11-30: 랙 1개 = 선반 오브젝트 1개 — 옛 M20-2는 구역 하나에 랙 4개 통합).
    /// 선반 모델(`ShelfModel`, 바로 아래 자식)에 상자가 실제로 올라가고 수량(3/6)을 표시한다. 앞 작업 줄의 ShelfZone으로 넣고 꺼낸다.
    /// 모델이 여럿이면 칸 순서 = 모델을 돌아가며 하나씩.
    /// 화면에는 제자리 칸 수(선반 1개 12 · 보라 8)까지만 상자를 둔다 — 넘는 상자는 풀로 돌려보내고 색 · 검수만 기억했다가(`packed`)
    /// 칸이 비거나 꺼낼 때 다시 만든다 (2026-12-10, 선반 상자가 배치를 늘림).
    /// </summary>
    public sealed class Shelf : MonoBehaviour, IOverflowStorage
    {
        APC.Core.Registration<Shelf> registration; // 켜진 동안 Registry<Shelf>에 (옛 Find — 남김 다시 고치기)
        [Inject] void BindRegistry(APC.Core.Registry<Shelf> registry) => registration.Bind(registry, this);

        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        [Inject] Visuals.LabelSpread labelSpread; // 옛 Billboard 정적 목록 (남김 다시 고치기)
        [Inject] APC.Logistics.Warehouse warehouse; // R2-5
        [Inject] CargoPool cargoPool; // R2-5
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

        /// <summary>화면에서 뺀 상자 (넣은 순서).</summary>
        struct Packed
        {
            public ItemDefinition item;
        }

        readonly ReactiveProperty<int> count = new(0);
        readonly System.Collections.Generic.List<Packed> packed = new();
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
            if (models.Length == 0) Debug.LogWarning($"[Shelf] {name} 아래에 선반 모델이 없습니다.", this);
            GetComponentsInChildren(true, modelRenderers); // 아직 상자가 없는 때 — 모델(Model/Level*)과 글자뿐
            if (countLabel != null) modelRenderers.Remove(countLabel.GetComponent<Renderer>());
            pile = new CargoPile(boxRoot, SlotPosition, () => database.Carry);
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
        void LateUpdate()
        {
            var covers = false;
            foreach (var r in modelRenderers)
                if (r.gameObject.activeInHierarchy && Visuals.WallCutout.Covers(r.bounds)) { covers = true; break; }
            if (covers != cutout)
            {
                cutout = covers;
                foreach (var r in modelRenderers) Visuals.WallCutout.CutShelf(r, covers);
                if (!covers) foreach (var cargo in pile.Items) cargo.SetCut(false);
            }
            if (!cutout) return;
            foreach (var cargo in pile.Items)
                if (Time.time >= cargo.LandedAt) cargo.SetCut(true);
        }

        /// <summary>넘침 흔들림 · 고장 기울임 대상 (StorageOverflow, M47-4).</summary>
        public Transform[] ShakeTargets { get; private set; }

        /// <summary>넘쳐서 고장 났을 때 수리 (2026-12-10).</summary>
        public StorageRepair Repair { get; private set; }

        public int Stored => pile.Count + packed.Count;
        public System.Collections.Generic.List<Cargo> Items => pile.Items; // 읽기만 (화면에 있는 상자)

        /// <summary>넘침으로 올라간 상자를 모두 뺀다 — 화면에 있는 것만 넘김(흩뿌린 뒤 Release), 기억만 하던 것은 지운다.</summary>
        public void DumpAll(System.Collections.Generic.List<Cargo> into)
        {
            for (var i = pile.Count - 1; i >= 0; i--) into.Add(pile.RemoveAt(i));
            packed.Clear();
            count.Value = 0;
        }

        /// <summary>고장 (터진 뒤 수리 전, 2026-12-10): 용량 0 = 넣기 · 빈자리 계산이 모두 막힌다.</summary>
        public void SetBroken(bool value)
        {
            if (broken == value) return;
            broken = value;
            if (value) savedCapacity = capacity;
            capacity = value ? 0 : savedCapacity;
            if (!value) countLabel.text = $"{count.Value}/{capacity}";
        }

        void OnDestroy()
        {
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
            while (pile.Count < naturalSlots && packed.Count > 0)
            {
                var refill = Unpack(0);
                refill.transform.localScale = Vector3.one * boxScale;
                pile.Add(refill);
            }
        }

        /// <summary>단계 용량 (GDD 7.3): 단계마다 모델 1개당 `shelfStageStepPerModel`(2)칸씩 → 랙 1개 6 · 8 · 10.</summary>
        public int CapacityAt(int stage)
        {
            var config = database.Logistics;
            return BaseCapacity == config.ShelfCapacity ? config.GetShelfStageCapacity(stage) // 선반 30 · 45 · 60 · 90 (M46-8)
                : BaseCapacity + config.ShelfStageStepPerModel * ModelCount * (stage - 1);
        }

        /// <summary>선반 단계 (GDD 7.3): 용량만 바뀌고 모양 · 상자는 그대로.</summary>
        public void SetCapacity(int value)
        {
            if (broken)
            {
                savedCapacity = value; // 고친 뒤 이 용량
                return;
            }
            capacity = value;
            countLabel.text = $"{count.Value}/{capacity}";
        }

        public void Setup(ItemDefinition item, int shelfCapacity)
        {
            Item = item;
            BaseCapacity = shelfCapacity;
            capacity = Stage > 1 ? CapacityAt(Stage) : shelfCapacity; // 단계를 먼저 올렸으면 그 용량 (M56-14: [최종 형태]에서 Setup이 늦게 돌아 30으로 돌아감)

            var block = new MaterialPropertyBlock();
            foreach (var model in models)
            {
                if (model.IconRenderer == null) continue;
                model.IconRenderer.GetPropertyBlock(block);
                block.SetColor(BaseColorId, item.TapeColor);
                model.IconRenderer.SetPropertyBlock(block);
            }

            count.Subscribe(n => countLabel.text = $"{n}/{capacity}").AddTo(this);
            if (cameraRig != null) cameraRig.HideWhenZoomedOut(countLabel, this); // 줌아웃하면 용량 글자 숨김 (2026-11-30)
            if (!countLabel.TryGetComponent<Visuals.Billboard>(out var billboard)) return;
            billboard.PullToCamera = LabelPull;
            billboard.KeepApart(countLabel, labelSpread);
        }

        public void Store(Cargo cargo)
        {
            var fly = database.Carry.FlyDuration;
            if (pile.Count < naturalSlots)
            {
                pile.Add(cargo);
                cargo.transform.DOScale(boxScale, fly);
            }
            else
            {
                // 칸이 다 참: 선반 안으로 날아 들어가 사라지고 숫자만 남는다
                packed.Add(new Packed { item = cargo.Item });
                var t = cargo.transform;
                t.DOKill();
                t.SetParent(null, true);
                t.DOJump(boxRoot.TransformPoint(SlotPosition(naturalSlots - 1)), 1f, 1, fly);
                t.DOScale(0f, fly).SetEase(Ease.InQuad).OnComplete(cargo.Release);
            }
            count.Value = Stored;
        }

        // 꺼낸 상자는 원래 크기로, 남은 상자는 당겨지며 크기 트윈이 끊겼으니 선반 크기로 맞춘다. 칸이 비면 기억만 하던 상자로 채운다
        Cargo Remove(int index)
        {
            var cargo = pile.RemoveAt(index);
            cargo.transform.localScale = Vector3.one;
            cargo.TakenFrom = this;
            foreach (var rest in pile.Items) rest.transform.localScale = Vector3.one * boxScale;
            if (packed.Count > 0)
            {
                var refill = Unpack(0);
                refill.transform.localScale = Vector3.one * boxScale;
                pile.Add(refill);
            }
            count.Value = Stored;
            return cargo;
        }

        /// <summary>기억만 하던 상자를 풀에서 다시 만든다 (맨 위 칸 자리, 선반 출처).</summary>
        Cargo Unpack(int index)
        {
            var p = packed[index];
            packed.RemoveAt(index);
            var cargo = cargoPool.Spawn(p.item, CargoState.Normal, boxRoot, SlotPosition(naturalSlots - 1));
            cargo.Restore(p.item);
            cargo.TakenFrom = this;
            return cargo;
        }

        /// <summary>올라간 상자를 모두 없앤다 (배치에서 빼고 [적용], M31-5 — 남은 상자는 삭제).</summary>
        public void ClearCargo()
        {
            packed.Clear();
            Cargo cargo;
            while ((cargo = TakeOne()) != null) cargo.Release();
        }

        /// <summary>맨 마지막에 넣은 상자를 꺼낸다 (M4 수거 존).</summary>
        public Cargo TakeOne() => TakeLast(null);

        /// <summary>이 색 상자 수 = 상차로 내보낼 수 있는 수 (검수 없앰, M45-2 — 옛 M25-2). 알바 판단마다 불린다.</summary>
        public int CountReady
        {
            get
            {
                var n = 0;
                foreach (var cargo in pile.Items)
                {
                    if (cargo.Item == Item) n++;
                }
                foreach (var p in packed)
                {
                    if (p.item == Item) n++;
                }
                return n;
            }
        }

        /// <summary>이 색 상자를 뒤에서부터 꺼낸다 (상차용).</summary>
        public Cargo TakeReady() => TakeLast(Item);

        // 최근에 넣은 것부터 = 기억만 하던 상자 뒤에서부터, 그다음 화면 상자 뒤에서부터
        /// <param name="only">그 색만 (null = 아무거나).</param>
        Cargo TakeLast(ItemDefinition only)
        {
            for (var i = packed.Count - 1; i >= 0; i--)
            {
                if (only != null && packed[i].item != only) continue;
                var cargo = Unpack(i);
                cargo.transform.SetParent(null, true);
                count.Value = Stored;
                return cargo;
            }
            for (var i = pile.Count - 1; i >= 0; i--)
            {
                if (only != null && pile.Items[i].Item != only) continue;
                return Remove(i);
            }
            return null;
        }

        // 모델을 돌아가며 한 칸씩 (빈 선반에 하나씩). boxRoot는 Shelf 로컬 원점이라 모델 로컬 TRS로 바로 계산한다
        Vector3 SlotPosition(int index)
        {
            if (models.Length == 0) return Vector3.zero;
            return models[index % models.Length].SlotInParent(index / models.Length);
        }

        void OnEnable() => registration.Enable(this);
        void OnDisable() => registration.Disable(this);
    }
}
