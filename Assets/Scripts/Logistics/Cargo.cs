using System.Collections.Generic;
using APC.Data;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    public enum CargoState
    {
        Normal,

        // 1 · 2 = 옛 찌그러진 상자 · 포장 쓰레기 (M23-1 반품 · 쓰레기장 삭제, 2026-11-28) — 번호는 비워 둠

        /// <summary>금덩이 (황금 트럭, GDD 6.4). 하차 칸 공간 칸을 차지하고, 근처를 지나는 사람이 흡수 → 저금통. 옮기지 않는다. 숫자 고정 — 끝에만 더한다.</summary>
        Gold = 3,
    }

    /// <summary>화물을 마지막으로 꺼낸 곳. 존이 받을 수 있는지 판단할 때 쓴다 (예: 트럭 → 선반 직행 금지, GDD 7.2).</summary>
    public enum CargoOrigin
    {
        None,

        /// <summary>입고 트럭에서 꺼냄 → 공용 보관소에만 놓을 수 있다.</summary>
        Truck,

        /// <summary>공용 보관소에서 꺼냄 → 분류 선반에 넣을 수 있다.</summary>
        Storage,

        /// <summary>분류 선반에 있거나 거기서 꺼냄 → 출고 트럭 상차 존만 받는다.</summary>
        Shelf,

        // 4 · 5 = 옛 반품 팔레트 · 쓰레기 출처 (M23-1 삭제) — 번호는 비워 둠

        /// <summary>하차 칸 공간에서 꺼낸 미분류 상자 → 스캔 모듈 팔레트만 받는다 (2026-11-24, 스캔은 스캔 모듈에서만).</summary>
        Unscanned = 6,

        /// <summary>옛 상차 구역 중간 공간에서 꺼냄 (M24-3) — 2026-12-11 삭제, 번호만 남김.</summary>
        Loading = 7,
    }

    /// <summary>
    /// 화물 1개 (GDD 6.1). 크기는 모두 같다 (운반 슬롯 1칸). 오브젝트 풀에서만 만들고 돌려준다.
    /// 루트는 위치 이동(DOTween), 자식 Visual은 흔들림 오프셋·펀치 연출을 받는다.
    /// </summary>
    public sealed class Cargo : MonoBehaviour
    {
        [Inject] APC.Data.GameDatabase database; // R2-5
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField, Tooltip("상자 + 테이프. 흔들림·펀치는 여기에만 적용")] Transform visual;
        [SerializeField] Renderer tapeRenderer;
        [SerializeField, Tooltip("상자 몸통 (모델이 없을 때)")] Renderer boxRenderer;
        [SerializeField, Tooltip("금덩이 모델 (Prop/Gold, 꺼진 채). 금이면 상자 · 테이프 대신 켠다 (GDD 6.4)")] GameObject goldModel;
        [SerializeField, Tooltip("갈아 끼운 모델에 입힐 재질 (M_Prop)")] Material modelMaterial;

        MaterialPropertyBlock block;
        readonly Dictionary<GameObject, (GameObject instance, float height)> models = new(); // 모델 프리팹 → 이 화물에 만든 것 (풀에서 다시 씀)
        GameObject activeModel;
        Tween revealTween;
        float activeHeight;

        public ItemDefinition Item { get; private set; }
        public CargoState State { get; private set; }

        public CargoOrigin Origin { get; set; }

        /// <summary>벨트에 올라가는 점프가 끝나는 Time.time — 그 전엔 첫 칸에서 기다림 (`ConveyorBelt`, 최적화 3차 C1: 상자마다 DOTween.IsTweening 대신).</summary>
        internal float BeltLandTime;

        /// <summary>분류 전 상자 (일반 트럭, GDD 7.2a). 색(Item)은 하차 때 이미 정해져 있다 (M45-2) — 분류 테이블에서 분류하면 Reveal로 풀린다.</summary>
        public bool Unsorted { get; private set; }

        /// <summary>트럭에서 꺼낸 화물이 가야 할 하차 칸 공간 (하차 칸마다 따로, GDD 7.2). 그 밖에는 null.</summary>
        public SharedStorage Home { get; set; }

        /// <summary>더미 · 선반에 착지하는 게임 시각 (CargoPile.Add). 벨트는 착지 후 잠깐 지난 상자만 가져간다 (GDD 7.10).</summary>
        public float LandedAt { get; set; }

        /// <summary>마지막으로 꺼낸 더미 · 선반 (SharedStorage · Shelf). 플레이어가 같은 곳에 되돌려 놓을 수 있다 (2026-12-02).</summary>
        public UnityEngine.Object TakenFrom { get; set; }

        public Transform Visual => visual;

        /// <summary>
        /// 통 튀기 (스캔 · 검수 · 쌓일 때). 원래 크기로 되돌린 뒤 시작 — 펀치는 시작 크기로 돌아가서, 다른 펀치 도중에 시작하면
        /// 부푼 크기(1.17 등)에 멈췄다 (2026-12-08 버그 '스캔 뒤 상자 크기 들쭉날쭉').
        /// </summary>
        public void Punch(float amount, float duration)
        {
            visual.DOKill();
            visual.localScale = activeModel != null || State == CargoState.Gold ? Vector3.one : new Vector3(1f, HeightScale, 1f); // ApplyLook과 같은 기본 크기
            visual.DOPunchScale(Vector3.one * amount, duration, 6, 0.5f);
        }

        /// <summary>
        /// 상자 한 칸 높이(CarryConfig.BoxHeight) 대비 이 화물 높이 — 운반 스택에 쌓을 때 간격.
        /// 모델이 있으면 모델 높이(기본 크기), 없으면 1.
        /// </summary>
        public float HeightScale
        {
            get
            {
                if (activeModel != null) return activeHeight / Mathf.Max(0.01f, database.Carry.BoxHeight);
                return 1f;
            }
        }

        internal CargoPool Pool { get; set; }

        public void Setup(ItemDefinition item, CargoState state)
        {
            Item = item;
            State = state;
            ApplyLook();
        }

        public void SetState(CargoState state)
        {
            State = state;
            ApplyLook();
        }

        /// <summary>분류 전 상자로 만든다 (일반 트럭에서 꺼낼 때, GDD 7.2a). 색은 하차 때 정한다 (M45-2).</summary>
        public void MarkUnsorted(ItemDefinition item)
        {
            if (item != null) Item = item;
            Unsorted = true;
            ApplyLook();
        }

        /// <summary>분류 결과 (GDD 7.2a): 색 · 상태는 바로 정하고, 겉모습은 delay초 뒤 팝 연출과 함께 바꾼다.</summary>
        public void Reveal(ItemDefinition item, CargoState state, float delay)
        {
            Item = item;
            State = state;
            Unsorted = false;
            revealTween?.Kill();
            revealTween = DOVirtual.DelayedCall(delay, () =>
            {
                revealTween = null;
                ApplyLook();
                Punch(0.35f, 0.25f);
            }).SetLink(gameObject);
        }

        /// <summary>선반이 숫자로만 기억하던 상자를 되살린다 (Shelf — 칸 밖 상자는 풀에 돌려 둠, 2026-12-10).</summary>
        internal void Restore(ItemDefinition item)
        {
            Item = item;
            State = CargoState.Normal;
            Origin = CargoOrigin.Shelf;
            ApplyLook();
        }

        bool cut;
        static readonly List<Renderer> cutRenderers = new();

        /// <summary>선반에 올라간 동안 플레이어를 가리면 선반과 같이 구멍을 뚫는다 (Shelf가 켜고, 더미에서 빠질 때 CargoPile이 끈다 — 손에 든 상자는 안 뚫림, 2026-12-13).</summary>
        internal void SetCut(bool on)
        {
            if (cut == on) return;
            cut = on;
            GetComponentsInChildren(true, cutRenderers); // 꺼진 모델도 — 켠 뒤 모델이 바뀌어도 끌 때 빠짐없이
            foreach (var r in cutRenderers) Visuals.WallCutout.CutShelf(r, on);
        }

        /// <summary>풀로 돌려준다. 진행 중인 트윈은 모두 멈춘다 (TechStack 5.2).</summary>
        public void Release()
        {
            if (Pool != null) Pool.Release(this);
            else Destroy(gameObject);
        }

        internal void ResetForPool()
        {
            transform.DOKill();
            visual.DOKill();
            transform.localScale = Vector3.one;
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one;
            visual.gameObject.SetActive(true); // CargoPile.VisibleMax로 숨긴 채 풀로 온 상자
            Item = null;
            State = CargoState.Normal;
            Origin = CargoOrigin.None;
            Home = null;
            LandedAt = 0f;
            TakenFrom = null;
            Unsorted = false;
            revealTween?.Kill();
            revealTween = null;
            ApplyLook();
        }

        /// <summary>
        /// 모델(M15-2): 일반 · 분류 전 = 품목 `BoxModel` (M45-2 — 옛: 미분류 `UnsortedBoxModel` + '?'), 금 = `goldModel`. 모델 기본 크기 그대로.
        /// 모델이 없으면 옛 모양: 테이프 = 품목 색, 상자 = 기본 재질.
        /// </summary>
        void ApplyLook()
        {
            block ??= new MaterialPropertyBlock();
            var isGold = State == CargoState.Gold;
            if (goldModel != null) goldModel.SetActive(isGold);

            var prefab = isGold || Item == null ? null : Item.BoxModel;
            ShowModel(prefab, Item != null ? Item.ModelScale : 1f);
            if (activeModel != null || isGold)
            {
                if (boxRenderer != null) boxRenderer.enabled = false;
                tapeRenderer.enabled = false;
                visual.localScale = Vector3.one;
                return;
            }

            if (boxRenderer != null) boxRenderer.enabled = true;
            tapeRenderer.enabled = true;
            tapeRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, Item != null ? Item.TapeColor : Color.white);
            tapeRenderer.SetPropertyBlock(block);
            visual.localScale = new Vector3(1f, HeightScale, 1f);
            if (boxRenderer != null) boxRenderer.SetPropertyBlock(null);
        }

        /// <summary>그 모델만 켠다 (처음이면 Visual 아래에 만들고 크기 × scale, 바닥 중앙을 원점에 맞춤). null이면 모두 끔.</summary>
        void ShowModel(GameObject prefab, float scale)
        {
            if (activeModel != null) activeModel.SetActive(false);
            activeModel = null;
            if (prefab == null) return;
            if (!models.TryGetValue(prefab, out var entry))
            {
                var model = Core.Spawn.Instantiate(prefab, visual);
                var t = model.transform;
                t.localRotation = prefab.transform.localRotation;
                t.localScale = prefab.transform.localScale * scale;
                t.localPosition = Vector3.zero;
                foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    Visuals.PropPalette.Apply(r, modelMaterial, database.Logistics.LegacyPropMaterial); // 옛 모델(반품 · 미분류 상자)은 옛 팔레트 (M22)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 상자가 많다
                }
                // Visual 기준 경계 — 메시 꼭짓점 8개를 Visual 로컬로 (화물이 날아가는 중 · 회전된 곳이어도 같음)
                var bounds = new Bounds();
                var first = true;
                var toVisual = visual.worldToLocalMatrix;
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue;
                    var mb = mf.sharedMesh.bounds;
                    var m = toVisual * mf.transform.localToWorldMatrix;
                    for (var i = 0; i < 8; i++)
                    {
                        var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        var p = m.MultiplyPoint3x4(corner);
                        if (first) { bounds = new Bounds(p, Vector3.zero); first = false; }
                        else bounds.Encapsulate(p);
                    }
                }
                t.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
                entry = (model, bounds.size.y);
                models[prefab] = entry;
            }
            activeModel = entry.instance;
            activeHeight = entry.height;
            activeModel.SetActive(true);
        }
    }
}
