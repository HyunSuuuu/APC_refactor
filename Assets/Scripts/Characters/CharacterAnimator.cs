using APC.Logistics;
using UnityEngine;

namespace APC.Characters
{
    /// <summary>
    /// 캐릭터 모델 애니 (플레이어 · 알바 공용). 실제 이동 속도와 운반 스택으로 상태를 고른다:
    /// 빈손 = idle / walk, 맨손으로 들기 = carry_idle / carry_move, 구루마 = push_wagon_idle / push_wagon, 롤테이너 = push_rolltainer_idle / push_rolltainer (GDD 5.4, 2026-11-18), 지게차 = riding, 잡혀 끌리는 알바 = handling.
    /// 켜진 모델의 구운 애니(`BoneSkin` — 알바 · 역원 · 조 대원)를 쓰고, 없으면(플레이어) 그 모델의 Animator를 쓴다. 상태 이름은 컨트롤러의 상태 이름과 같다.
    /// </summary>
    public sealed class CharacterAnimator : MonoBehaviour, APC.Core.ILateUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [VContainer.Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        static readonly int Idle = Animator.StringToHash("idle");
        static readonly int Walk = Animator.StringToHash("walk");
        static readonly int CarryIdle = Animator.StringToHash("carry_idle");
        static readonly int CarryMove = Animator.StringToHash("carry_move");
        static readonly int WagonIdle = Animator.StringToHash("push_wagon_idle");
        static readonly int Wagon = Animator.StringToHash("push_wagon");
        static readonly int RolltainerIdle = Animator.StringToHash("push_rolltainer_idle");
        static readonly int Rolltainer = Animator.StringToHash("push_rolltainer");
        static readonly int Riding = Animator.StringToHash("riding");
        static readonly int Handling = Animator.StringToHash("handling");
        static readonly int Packing = Animator.StringToHash("packing");

        [SerializeField] CarryStack stack;
        [SerializeField, Min(0f), Tooltip("이 속도(m/s)보다 빠르면 걷는 중")] float moveThreshold = 0.15f;
        [SerializeField, Min(0f)] float crossFade = 0.12f;

        Animator animator;
        Visuals.BoneSkin baked;
        Interaction.Interactor interactor;
        Vector3 lastPosition;
        int current;

        /// <summary>미는 도구 (플레이어 적재 도구 단계): 0 = 없음(맨손), 1 = 구루마, 2 = 롤테이너.</summary>
        public int PushTool { get; set; }

        /// <summary>지게차를 탄 알바 (M11-8): 늘 riding.</summary>
        public bool UseRiding { get; set; }

        /// <summary>의자에 앉음 (`TeamCrew`): riding 자세만 — 지게차 지붕 자르기는 없다.</summary>
        public bool UseSitting { get; set; }

        /// <summary>상자를 든 모습만 (`TeamCrew`): `CarryStack`이 비어 있어도 carry 자세.</summary>
        public bool UseCarrying { get; set; }

        /// <summary>플레이어가 잡아 끄는 알바 (StaffDragger, 2026-12-04): 늘 handling. 다른 상태보다 먼저.</summary>
        public bool UseHandling { get; set; }

        /// <summary>보관함을 직접 수리하는 동안 (StorageRepair, 2026-12-12 사용자): packing 반복. 끌려가기(handling) 다음 순서.</summary>
        public bool UsePacking { get; set; }

        /// <summary>클립을 몇 초 지점부터 틀지 — 알바마다 달라 여럿이 같이 걸어도 발이 맞지 않는다 (2026-12-29). 플레이어는 0.</summary>
        public float Stride { get; set; }

        void OnDisable() => tick.Stop(this);

        void OnEnable()
        {
            tick.Start(this);
            lastPosition = transform.position;
            current = 0;
        }

        static readonly int ClipY = Shader.PropertyToID("_ClipY");
        const float RoofClipHeight = 1.66f; // 지게차 지붕 안쪽 높이 (발에서, m) `임시` — 지붕 모델 꼭대기 1.77

        MaterialPropertyBlock clipBlock;
        Renderer[] clipRenderers;
        float clipShown = float.NaN;

        /// <summary>
        /// 지게차 탄 동안 지붕 위로 솟는 머리 · 코스튬을 지붕 높이로 눌러 숨긴다 (APC/Toon `_ClipY`, 2026-12-10 사용자 — 코스튬마다 키가 달라 크기 줄이기 대신).
        /// 끌려 들려도(StaffDragger) 따라가게 매 프레임 발 높이에서 잰다.
        /// </summary>
        void UpdateRoofClip()
        {
            var clip = UseRiding ? transform.position.y + RoofClipHeight : 100000f;
            if (clip == clipShown) return;
            if (float.IsNaN(clipShown) && clip >= 100000f) // 한 번도 안 탐
            {
                clipShown = clip;
                return;
            }
            if (clipRenderers == null || UseRiding && clipShown >= 100000f) clipRenderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(true), r => r is SkinnedMeshRenderer || r.name == Visuals.BoneSkin.ChildName); // 탈 때마다 (합친 스킨 · 코스튬)
            clipShown = clip;
            clipBlock ??= new MaterialPropertyBlock();
            foreach (var r in clipRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(clipBlock);
                clipBlock.SetFloat(ClipY, clip);
                r.SetPropertyBlock(clipBlock);
            }
        }

        void APC.Core.ILateUpdate.OnLateUpdate()
        {
            UpdateRoofClip();
            if (baked != null ? !baked.isActiveAndEnabled : animator == null || !animator.isActiveAndEnabled) // 모델을 갈아입었다
            {
                baked = GetComponentInChildren<Visuals.BoneSkin>();
                animator = baked == null ? GetComponentInChildren<Animator>() : null;
                current = 0;
                if (baked == null && animator == null) return;
            }

            var deltaTime = Time.deltaTime;
            if (deltaTime <= 0f) return; // 팝업으로 멈춘 동안은 그대로

            var delta = transform.position - lastPosition;
            delta.y = 0f;
            lastPosition = transform.position;
            var moving = delta.magnitude / deltaTime > moveThreshold;

            var holding = UseCarrying || stack != null && stack.Count.CurrentValue > 0;
            var state = UseHandling ? Handling
                : UsePacking ? Packing
                : UseRiding || UseSitting ? Riding
                : PushTool == 1 ? (moving ? Wagon : WagonIdle)
                : PushTool >= 2 ? (moving ? Rolltainer : RolltainerIdle)
                : holding ? (moving ? CarryMove : CarryIdle)
                : moving ? Walk : Idle;
            if (state != current)
            {
                current = state;
                if (baked != null) baked.Play(state, Stride);
                else animator.CrossFadeInFixedTime(state, crossFade, 0, Stride);
            }
            if (baked != null) baked.MoveHead();
        }
    }
}
