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

        /// <summary>금덩이 (황금 트럭, GDD 7.9). 하차 팔레트 칸을 차지하고, 근처를 지나는 사람이 흡수 → 저금통. 옮기지 않는다. 숫자 고정 — 끝에만 더한다.</summary>
        Gold = 3,

        /// <summary>래핑 박스 (N5, GDD 7.7): 같은 색 상자 4개를 묶은 것. 손에서 2칸, 상차 트럭만 받는다.</summary>
        Wrapped = 4,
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

        /// <summary>하차 팔레트에서 집은 분류 전 상자 → 분류 작업대 보관함, 플레이어는 선반 · 상차 트럭에도 (분류 건너뛰기, Wiki 3.2).</summary>
        Unscanned = 6,

        /// <summary>옛 상차 구역 중간 공간에서 꺼냄 (M24-3) — 2026-12-11 삭제, 번호만 남김.</summary>
        Loading = 7,

        /// <summary>메인 분류기를 거친 냉동 · 온실 상자 (전체 맵, 아직 분류 전) → 그 창고 분류기 입구와 역만 받는다.</summary>
        Cold = 8,
        Green = 9,

        /// <summary>랩핑 알바가 선반에서 꺼낸 상자 → 랩핑 건물 (N5). 받을 건물이 없어지면 선반에 되돌린다.</summary>
        ToWrap = 10,
    }

    /// <summary>
    /// 화물 1개 (GDD 6.1). 크기는 모두 같다 (운반 슬롯 1칸). 오브젝트 풀에서만 만들고 돌려준다.
    /// 루트는 위치 이동(DOTween), 자식 Visual은 흔들림 오프셋·펀치 연출을 받는다.
    /// </summary>
    public sealed class Cargo : MonoBehaviour
    {
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.FullMap fullMap; // 전체 맵 프로토타입 씬에만 — 창고 갈래 캡슐 모델 (R14)
        [SerializeField, Tooltip("상자 + 테이프. 흔들림·펀치는 여기에만 적용")] Transform visual;
        [SerializeField] Renderer tapeRenderer;
        [SerializeField, Tooltip("상자 몸통 (모델이 없을 때)")] Renderer boxRenderer;
        [SerializeField, Tooltip("금덩이 모델 (Prop/Gold, 꺼진 채). 금이면 상자 · 테이프 대신 켠다 (GDD 7.9)")] GameObject goldModel;
        [SerializeField, Tooltip("갈아 끼운 모델에 입힐 재질 (M_Prop)")] Material modelMaterial;

        readonly Dictionary<GameObject, (GameObject instance, float height)> models = new(); // 모델 프리팹 → 이 화물에 만든 것 (풀에서 다시 씀)
        GameObject activeModel;
        Tween revealTween;
        float activeHeight;

        CargoInfo info; // R9-1: 쌓이면 이 값만 더미에 남는다

        /// <summary>이 상자의 데이터 (더미에 쌓을 때 그대로 넘긴다).</summary>
        public ref readonly CargoInfo Info => ref info;

        public ItemDefinition Item => info.Item;
        public CargoState State => info.State;

        public CargoOrigin Origin { get => info.Origin; set => info.Origin = value; }

        /// <summary>분류 전 상자 (일반 트럭, GDD 7.3). 색(Item)은 하차 때 이미 정해져 있다 (M45-2) — 분류 테이블에서 분류하면 Reveal로 풀린다.</summary>
        public bool Unsorted => info.Unsorted;

        /// <summary>트럭에서 꺼낸 화물이 가야 할 하차 팔레트 (하차 칸마다 따로, GDD 7.2). 그 밖에는 null.</summary>
        public SharedStorage Home { get => info.Home; set => info.Home = value; }

        /// <summary>어느 분류기에서 나뉘나 (전체 맵).</summary>
        public CargoBranch Branch => info.Branch;

        /// <summary>냉동 · 온실 창고를 거쳤다 — 상차 때 값을 더 받는다 (`FullMapConfig.AnnexBonus`).</summary>
        public bool Premium { get => info.Premium; set => info.Premium = value; }

        /// <summary>방금 기차에서 내린 상자 — 다음 자리에 놓일 때까지 다시 태우지 않는다 (전체 맵).</summary>
        public bool RodeTrain { get => info.RodeTrain; set => info.RodeTrain = value; }

        /// <summary>기차에 실을 때 정한 내릴 구역 (`RailStation.District`, 0 = 없음). 놓이면 지운다.</summary>
        public int District { get => info.District; set => info.District = value; }

        /// <summary>더미 · 선반에 착지하는 게임 시각 (CargoPile.Add). 벨트는 착지 후 잠깐 지난 상자만 가져간다 (GDD 7.7).</summary>
        public float LandedAt { get => info.LandedAt; set => info.LandedAt = value; }

        /// <summary>마지막으로 꺼낸 더미 · 선반 (SharedStorage · Shelf). 플레이어가 같은 곳에 되돌려 놓을 수 있다 (2026-12-02).</summary>
        public UnityEngine.Object TakenFrom { get => info.TakenFrom; set => info.TakenFrom = value; }

        public Transform Visual => visual;

        /// <summary>안에 든 상자 수 · 손에서 차지하는 칸 (래핑 박스 = 4 · 2, GDD 7.7).</summary>
        public int Boxes => State == CargoState.Wrapped ? database.Center.WrapBoxes : 1;
        public int HandSlots => State == CargoState.Wrapped ? database.Center.WrapHandSlots : 1;

        /// <summary>
        /// 통 튀기 (분류 · 쌓일 때). 원래 크기로 되돌린 뒤 시작 — 펀치는 시작 크기로 돌아가서, 다른 펀치 도중에 시작하면
        /// 부푼 크기(1.17 등)에 멈췄다 (2026-12-08 버그 '스캔 뒤 상자 크기 들쭉날쭉').
        /// </summary>
        public void Punch(float amount, float duration)
        {
            ResetVisualScale();
            visual.DOPunchScale(Vector3.one * amount, duration, 6, 0.5f);
        }

        /// <summary>상자 크기 배율 (CarryConfig.BoxScale). 에디터 기즈모처럼 설정이 없으면 1 (R14: 옛 GameManager.Instance — 설정을 인자로).</summary>
        internal static float ScaleOf(APC.Data.GameDatabase db) => db != null ? db.Carry.BoxScale : 1f;
        internal float SizeScale => ScaleOf(database);

        /// <summary>겉모습을 기본 크기로 (펀치 중이면 멈춤). 금덩이는 상자 배율을 안 받는다.</summary>
        internal void ResetVisualScale()
        {
            visual.DOKill();
            visual.localScale = Vector3.one * (State == CargoState.Gold ? 1f : SizeScale);
        }

        /// <summary>
        /// 상자 한 칸 높이(CarryConfig.BoxHeight) 대비 이 화물 높이 — 운반 스택에 쌓을 때 간격.
        /// 모델이 있으면 모델 높이(기본 크기), 없으면 1.
        /// </summary>
        public float HeightScale
        {
            get
            {
                if (activeModel != null) return activeHeight * SizeScale / Mathf.Max(0.01f, database.Carry.BoxHeight);
                return 1f;
            }
        }

        internal CargoPool Pool { get; set; }

        public void Setup(ItemDefinition item, CargoState state)
        {
            info.Item = item;
            info.State = state;
            ApplyLook();
        }

        /// <summary>더미에 데이터로만 있던 상자를 이 오브젝트로 되살린다 (CargoPile — 꺼낼 때, R9-1).</summary>
        internal void Become(in CargoInfo value)
        {
            info = value;
            ApplyLook();
        }

        public void SetState(CargoState state)
        {
            info.State = state;
            ApplyLook();
        }

        /// <summary>분류 전 상자로 만든다 (일반 트럭에서 꺼낼 때, GDD 7.3). 색은 하차 때 정한다 (M45-2).</summary>
        public void MarkUnsorted(ItemDefinition item, CargoBranch branch = CargoBranch.Main)
        {
            info.Branch = branch;
            if (item != null) info.Item = item;
            info.Unsorted = true;
            ApplyLook();
        }

        /// <summary>분류 결과 (GDD 7.3): 색 · 상태는 바로 정하고, 겉모습은 delay초 뒤 팝 연출과 함께 바꾼다.</summary>
        public void Reveal(ItemDefinition item, CargoState state, float delay)
        {
            info.Item = item;
            info.State = state;
            info.Unsorted = false;
            revealTween?.Kill();
            revealTween = DOVirtual.DelayedCall(delay, () =>
            {
                revealTween = null;
                ApplyLook();
                Punch(0.35f, 0.25f);
            }).SetLink(gameObject);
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
            info = default; // Branch = Main · Premium · RodeTrain = false · District = 0 포함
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
            var isGold = State == CargoState.Gold;
            if (goldModel != null) goldModel.SetActive(isGold);

            var config = database.Logistics;
            var capsule = Unsorted && !isGold ? Branch != CargoBranch.Main ? fullMap.Config.BoxModel(Branch) : config.UnsortedBoxModel : null; // 분류 전 = 캡슐 (M57-8, 까면 품목 상자)
            var wrapped = State == CargoState.Wrapped;
            var prefab = isGold || Item == null ? null : wrapped ? database.Center.WrapBoxModel : capsule != null ? capsule : Item.BoxModel;
            ShowModel(prefab, wrapped ? 1f : capsule != null ? config.UnsortedBoxScale : Item != null ? Item.ModelScale : 1f, wrapped || capsule != null);
            if ((wrapped || capsule != null) && activeModel != null) TintCapsule();
            if (activeModel != null || isGold)
            {
                if (boxRenderer != null) boxRenderer.enabled = false;
                tapeRenderer.enabled = false;
                ResetVisualScale();
                return;
            }

            if (boxRenderer != null) boxRenderer.enabled = true;
            tapeRenderer.enabled = true;
            Visuals.TintedMaterials.Apply(tapeRenderer, Item != null ? Item.TapeColor : Color.white);
            ResetVisualScale();
        }

        /// <summary>캡슐 아래쪽 · 래핑 박스 안 상자(이름에 "bottom")를 안의 상자 색으로 — 윗 뚜껑은 투명이라 색을 안 넣는다 (2026-12-18, 옛: "top" M57-8).</summary>
        void TintCapsule()
        {
            foreach (var r in activeModel.GetComponentsInChildren<Renderer>())
                if (r.name.IndexOf("bottom", System.StringComparison.OrdinalIgnoreCase) >= 0) Visuals.TintedMaterials.Apply(r, Item.TapeColor);
        }

        /// <summary>그 모델만 켠다 (처음이면 Visual 아래에 만들고 크기 × scale, 바닥 중앙을 원점에 맞춤). null이면 모두 끔.</summary>
        void ShowModel(GameObject prefab, float scale, bool asIs)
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
                    if (asIs) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; continue; } // 캡슐은 에셋 재질 그대로 (M57-8)
                    Visuals.PropPalette.Apply(r, modelMaterial, database.Logistics.LegacyPropMaterial); // 옛 모델(미분류 상자)은 옛 팔레트 (M22)
                    // shortcut: 모델 캐시가 프리팹 키라, 한 프리팹을 두 품목이 다른 재질로 쓰면 먼저 만든 재질로 보임 — 그런 품목이 생기면 키에 재질도 넣기
                    if (Item != null && Item.BoxMaterial != null) r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, _ => Item.BoxMaterial); // 노랑 = 보라 모델 + 노랑 팔레트 (M50-1)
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
