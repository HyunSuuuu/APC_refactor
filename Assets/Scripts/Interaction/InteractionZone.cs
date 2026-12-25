using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace APC.Interaction
{
    /// <summary>
    /// 바닥 마킹이 있는 상호작용 존의 기반 (GDD 5.3). 영역은 루트 기준 XZ 사각형이며 루트 크기는 1로 둔다.
    /// 존끼리는 겹치지 않게 배치한다 (겹치면 먼저 등록된 존이 우선).
    /// </summary>
    public abstract class InteractionZone : MonoBehaviour, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록 — 사람이 있는 동안만 (또는 AlwaysUpdates)
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        APC.Core.Registration<InteractionZone> registration; // 켜진 동안 Registry<InteractionZone>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<InteractionZone> registry) => registration.Bind(registry, this);
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] Vector2 size = new(2.5f, 2.5f);

        [Header("바닥 표시")]
        [SerializeField] Renderer floor;
        [SerializeField] Color idleColor = new(1f, 1f, 1f, 1f);
        [SerializeField, Tooltip("상호작용 중 색. 대기(0.5초) 동안 idle → active로 밝아진다")] Color activeColor = new(1f, 1f, 1f, 1f);

        readonly List<Interactor> occupants = new();
        MaterialPropertyBlock block;
        WorkSlot[] slots;

        public Vector2 Size => size;

        /// <summary>실행 중에 만드는 존(벨트 스캔 구역)의 크기.</summary>
        protected void SetSize(Vector2 value) => size = value;
        public IReadOnlyList<Interactor> Occupants => occupants;


        /// <summary>알바 작업 지점 (자식 WorkSlot). 없으면 알바는 이 존을 쓰지 않는다. 읽기만 한다 (배열 = foreach 할당 없음).</summary>
        public WorkSlot[] Slots => slots ??= GetComponentsInChildren<WorkSlot>(true);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            rectsFrame = -1;
            rectsOf = null;
        }

        // 존 바닥 사각형을 프레임마다 한 번만 계산 — 사람마다 존마다 InverseTransformPoint면 알바 100명 × 존 193개 = 프레임당 5ms (2026-11-25)
        static readonly List<Rect> Rects = new();
        static int rectsFrame = -1;
        static Core.Registry<InteractionZone> rectsOf; // 사각형을 잰 목록 (씬을 다시 열면 새 목록)
        static readonly Core.Registry<InteractionZone> None = new(); // 컨테이너 없는 씬 = 빈 목록

        /// <summary>존이 켜지거나 꺼질 때마다 +1 (목록을 미리 나눠 두는 쪽이 다시 나눌 때를 안다, 2026-11-27).</summary>
        public static int ListVersion { get; private set; }

        public static InteractionZone FindAt(Core.Registry<InteractionZone> all, Vector3 worldPosition) // R3-1: 목록을 인자로
        {
            all ??= None;
            if (rectsFrame != Time.frameCount || rectsOf != all)
            {
                rectsFrame = Time.frameCount;
                rectsOf = all;
                Rects.Clear();
                foreach (var zone in all) Rects.Add(zone.WorldRect); // = Contains (비스듬히 놓인 존은 둘러싼 사각형)
            }
            var point = new Vector2(worldPosition.x, worldPosition.z);
            for (var i = 0; i < all.Count; i++)
            {
                if (Rects[i].Contains(point) && (!all[i].Tilted || all[i].Contains(worldPosition))) return all[i];
            }
            return null;
        }

        /// <summary>90° 단위가 아니게 돌아가 있는가 (거미줄 작업장의 대각선 갈래).</summary>
        bool Tilted
        {
            get
            {
                var forward = transform.forward;
                return Mathf.Abs(forward.x * forward.z) > 0.01f;
            }
        }

        /// <summary>바닥에서 차지하는 사각형 (x = 월드 x, y = 월드 z).</summary>
        public Rect WorldRect => FootprintRect(transform, size * 0.5f);

        /// <summary>어떤 존과든 겹치는가 (패드처럼 나중에 놓는 존의 자리 찾기용).</summary>
        public static bool AnyOverlap(Core.Registry<InteractionZone> all, Rect worldRect) // R3-1: 목록을 인자로
        {
            foreach (var zone in all ?? None)
            {
                if (zone.WorldRect.Overlaps(worldRect)) return true;
            }
            return false;
        }

        /// <summary>로컬 XZ 사각형(중심 0, 반 크기 half)을 월드 사각형으로. 비스듬히 돌아가 있으면 그것을 둘러싼 사각형.</summary>
        public static Rect FootprintRect(Transform t, Vector2 half)
        {
            var m = t.localToWorldMatrix;
            float x = Mathf.Abs(m.m00) * half.x + Mathf.Abs(m.m02) * half.y, z = Mathf.Abs(m.m20) * half.x + Mathf.Abs(m.m22) * half.y;
            return Rect.MinMaxRect(m.m03 - x, m.m23 - z, m.m03 + x, m.m23 + z);
        }

        public bool Contains(Vector3 worldPosition)
        {
            var local = transform.InverseTransformPoint(worldPosition);
            return Mathf.Abs(local.x) <= size.x * 0.5f && Mathf.Abs(local.z) <= size.y * 0.5f;
        }

        /// <summary>
        /// true면 멈춘 뒤 대기 시간(0.5초)이 지나야 Tick이 불린다 (운반 존).
        /// false면 멈춰 있는 동안 바로 Tick이 불린다 — 게이지 존은 게이지 자체가 대기 역할을 한다.
        /// </summary>
        public virtual bool WaitsForReadyDelay => true;

        /// <summary>true면 멈추지 않아도 존 안에 있는 동안 Tick이 불린다 (쓰레기장, 옛 GDD 7.9).</summary>
        public virtual bool TicksWhileMoving => false;

        /// <summary>상호작용 가능한 interactor마다 매 프레임 호출된다.</summary>
        public abstract void Tick(Interactor who, float deltaTime);

        /// <summary>바닥 색 진행도 0~1 (idle → active).</summary>
        protected virtual float FloorProgress(Interactor who) => who.ReadyProgress;

        protected virtual void OnEnable()
        {
            registration.Enable(this);
            ListVersion++;
            rectsFrame = -1; // 목록이 바뀜 → FindAt 사각형 다시
            SetFloorColor(idleColor);
            RefreshTick();
        }

        protected virtual void OnDisable()
        {
            registration.Disable(this);
            tick.Stop(this);
            ListVersion++;
            rectsFrame = -1;
            rectsOf = null;
            occupants.Clear();
        }

        protected virtual void OnEnter(Interactor who) { }
        protected virtual void OnExit(Interactor who) { }

        /// <summary>사람이 없어도 매 프레임 돌아야 하는 존 (스캔 팔레트 · 금 쏟기). 값이 바뀌면 `RefreshTick`.</summary>
        protected virtual bool AlwaysUpdates => false;

        /// <summary>돌아야 하면 Ticker에 넣고 아니면 뺀다 (켜짐 · 사람 수 · AlwaysUpdates).</summary>
        protected void RefreshTick()
        {
            if (isActiveAndEnabled && (occupants.Count > 0 || AlwaysUpdates)) tick.Start(this);
            else tick.Stop(this);
        }

        void APC.Core.IUpdate.OnUpdate() => OnUpdate();

        protected virtual void OnUpdate()
        {
            if (occupants.Count == 0) return;
            var ready = 0f;
            foreach (var who in occupants) ready = Mathf.Max(ready, FloorProgress(who));
            SetFloorColor(Color.Lerp(idleColor, activeColor, ready));
        }

        internal void Enter(Interactor who)
        {
            if (!occupants.Contains(who)) occupants.Add(who);
            RefreshTick();
            OnEnter(who);
        }

        internal void Exit(Interactor who)
        {
            occupants.Remove(who);
            if (occupants.Count == 0) SetFloorColor(idleColor);
            RefreshTick();
            OnExit(who);
        }

        void SetFloorColor(Color color)
        {
            if (floor == null) return;
            block ??= new MaterialPropertyBlock();
            floor.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            floor.SetPropertyBlock(block);
        }

        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(new Vector3(0f, 0.05f, 0f), new Vector3(size.x, 0.1f, size.y));
        }
    }
}
