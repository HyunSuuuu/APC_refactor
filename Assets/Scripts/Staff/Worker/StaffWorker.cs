using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 알바 1명 (GDD 10). 부지 A* 격자(StaffNav)로 움직이고 (2026-11-26 NavMesh 삭제), 플레이어와 같은 Interactor + CarryStack으로 존과 상호작용한다.
    /// 작업 상태 머신 (GDD 10.4): 대기 → 대상 탐색 · 예약 → 집으러 이동 → 집기 → 운반 → 내려놓기 → 대기.
    /// - 집는 곳은 직무로 정한다: 하차 = 트럭 픽업 존, 분류 = 팔레트 둘레 존, 상차 = 선반 둘레 존.
    /// - 내려놓는 곳은 **들고 있는 화물**로 정한다 (그 화물을 받는 존). 그래서 역할을 바꿔도 들고 있던 화물은 원래 목적지로 간다.
    /// - 2026-11-19 알바 상호작용 개편: 작업 자리(WorkSlot)는 **예약하지 않는다**. 존 사각형 안에 들어가 멈추면 일한다 (플레이어와 같음).
    ///   서는 위치 = 후보(WorkSlot) 중 사람 적은 곳 → 다 차면 존 안에서 비켜 서기. 존 고르기 = 거리 + 같은 직무 몰림 벌점.
    ///   화물 예약(트럭 · 선반 빈자리 · 주문 수요)은 그대로.
    /// - 할 일이 없으면 마지막 일한 존 밖으로 비켜 선 곳(일한 적 없으면 생성 지점 근처)에서 기다린다 (Parked, 아무 존도 막지 않음).
    /// - 작업 고정 · 전환 쿨타임 · 가이드 화살표는 플레이어 전용이라 쓰지 않는다 (GDD 5.4).
    /// R6-1 나눔: 이 클래스는 판단(Think) · 상태 전환 · 공용 부품만 든다. 상태별 동작 = <see cref="StaffState"/> 하위 클래스,
    /// 스트레스 = <see cref="StaffStress"/>, 길 = <see cref="StaffMover"/>, 일감 · 예약 = <see cref="StaffJob"/>,
    /// 존 · 서는 위치 고르기 = <see cref="StaffTargeting"/>, 대기 위치 = <see cref="StaffWaitSpot"/>, 휴게 = <see cref="StaffRestVisit"/>.
    /// </summary>
    [RequireComponent(typeof(Interactor), typeof(CarryStack))]
    public sealed class StaffWorker : MonoBehaviour, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        [Inject] internal Toasts toasts; // R5-2: 옛 정적 UI.ToastQueue
        Registration<StaffWorker> registration; // 켜진 동안 Registry<StaffWorker>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(Registry<StaffWorker> registry) => registration.Bind(registry, this);
        [Inject] internal Registry<RestArea> restAreas; // R3-1
        [Inject] internal Registry<PlacedObject> placedObjects; // 카페 · 놀이터가 있나 (GDD 10.5)
        [Inject] internal Registry<InteractionZone> interactionZones; // R3-1
        [Inject] internal Registry<SharedStorage> sharedStorages; // R3-1
        [Inject] internal GameDatabase database; // R2-5
        [Inject] internal Warehouse siteWarehouse; // R2-5
        [Inject] internal Orders.OrderService orderService; // R2-5
        [Inject] internal StaffService staffService; // R2-5
        [Inject] internal StaffThinkBudget thinkBudget; // R9-4: 옛 정적 StaffThinkBudget
        [Inject] internal Site.SiteGrid siteGrid; // R2-5
        [Inject] internal Site.IPlacementSpace space; // R4-3
        [Inject] internal BrokenStorages brokenStorages; // 옛 StorageRepair 정적 목록
        [Inject] internal Rail.RailTrack railTrack; // 레일 위에 서지 않음
        [Inject] internal Site.CannonShow cannonShow; // 대포로 온다
        [Inject] internal Rail.RailNetwork network; // 기차에 태울 승강장
        [Inject] internal Rail.TrainService trains;
        [Inject] internal StaffZones zones; // 보관 알바 구역 담당
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Registry<StaffWorker> None = new(); // 컨테이너 없는 씬 = 빈 목록
        internal Registry<StaffWorker> Workers => registration.Registry ?? None; // 켜진 알바 전부 (R3-1, 옛 정적 Workers)

        internal const float ArriveDistance = 0.2f;
        // 도착했는데 이만큼(초) 동안 상호작용이 시작되지 않으면 포기한다 (서는 위치가 존 밖에 있는 등 배치 오류 대비)
        internal const float StuckTimeout = 3f;
        internal const float OnFootFill = 0.8f; // 나오는 자리가 이만큼 차면 기차를 기다리지 않고 걸어서 나른다 `임시` (원본 R15)

        public enum Phase { Idle, Moving, Working, Parked, Waiting, Resting }

        [SerializeField, Tooltip("역할 색을 칠할 것 (모델이 있으면 발밑 원판)")] Renderer body;
        [SerializeField, Tooltip("외형 후보. [0] = 물류 유니폼, [1..] = 코스튬 (Setup에서 하나만 켠다, GDD 10.1). 비우면 그대로")] GameObject[] models;

        // 부품 (Awake에서 만든다)
        internal Interactor interactor;
        internal CarryStack stack;
        internal StaffRules rules;
        internal StaffMover mover;
        internal StaffTargeting targeting;
        internal StaffWaitSpot wait;
        internal readonly StaffJob job = new();
        internal readonly StaffRestVisit rest = new();
        MaterialPropertyBlock block;
        Visuals.DecalBatch.Decal ring;
        Transform modelRoot; // 입은 모델의 부모
        GameObject wardrobe; // 안 입은 모델을 두는 곳 — 알바 밖이라 걸을 때 같이 옮기지 않는다

        internal StaffState state = StaffState.Idle;
        internal CargoZone pickZone; // 마지막으로 집은 존 — 나르는 동안에도 그 존의 담당으로 센다 (CountSameRoleAt, M50-7)
        internal bool leaving; // 출구로 가는 중 — Abort로도 꺼지지 않는다
        internal float leaveStartedAt;
        internal bool thinkQueued; // 판단 차례 큐에 서 있음 (StaffThinkBudget)
        internal bool thinkTurn; // 이번 프레임 차례를 받음
        bool repathPending; // 모듈 재배치 알림을 받았고 팝 연출이 끝나기를 기다리는 중
        internal bool RepathPending => repathPending;
        float thinkTimer;
        float strandedSince = -1f;
        const float StrandedGiveUp = 5f; // `임시`

        public StaffRole Role { get; private set; }
        public bool Costume { get; private set; }

        /// <summary>켜진 외형 모델 (유니폼 · 코스튬) — 명찰 사진용 (원본 R14). 없으면 null.</summary>
        public GameObject Model => models == null ? null : System.Array.Find(models, m => m != null && m.activeSelf);
        public StaffStats Stats { get; private set; }
        public Phase State => state.Phase;
        public CarryStack Stack => stack;

        /// <summary>밀린 일급: 하루 끝에 못 받은 `밀린 + 오늘` 전부. 다음 정산에서 먼저 낸다 (GDD 8.2).</summary>
        public int UnpaidWage { get; internal set; }

        /// <summary>일급을 못 받은 날 수 (연속, 다 받으면 0).</summary>
        public int UnpaidDays { get; internal set; }

        /// <summary>이 알바를 놓은 건물 (GDD 10.3). 자리만 차지한다 — 같은 직무 일은 어디서나. `StaffService`만 바꾼다.</summary>
        public Site.PlacedObject Post { get; internal set; }

        /// <summary>스트레스 (GDD 10.5, R6-1 나눔).</summary>
        public StaffStress Stress { get; private set; }

        /// <summary>대포로 오기 (R15 나눔).</summary>
        public StaffCommute Commute { get; private set; }

        /// <summary>보관 알바의 담당 구역 (`StaffZones`). 다른 직무는 None.</summary>
        public Site.WorkZone WorkZone { get; internal set; }

        /// <summary>고용했지만 아직 건물에 놓지 않았다.</summary>
        internal bool Unplaced => Role == StaffRole.Idle;

        /// <summary>제 건물 옆에서 기다리는 직무 (일하는 존이 그 건물에 없다).</summary>
        internal bool WaitsAtPost => Role is StaffRole.Repair or StaffRole.Wrap or StaffRole.Train && Post != null;

        internal bool Carrying => stack.Count.CurrentValue > 0;

        /// <summary>기차를 기다리다 말았다 — 손에 든 것을 다 내려놓을 때까지 걸어서 나른다 (원본 R15).</summary>
        internal bool onFoot;

        /// <summary>지금 가고 있거나 일하는 존 (재포장 테이블 포함). 없으면 null.</summary>
        public InteractionZone TargetZone => job.Target;

        /// <summary>고용 순서 번호 (배치 탭 이름 `알바 N`).</summary>
        public int Number { get; internal set; }
        public string DisplayName => $"알바 {Number}";

        /// <summary>해고됨: 명단에서 빠졌고, 들고 있던 화물을 배달한 뒤 생성 지점으로 걸어가 사라진다.</summary>
        public bool Fired { get; private set; }

        /// <summary>고용했지만 아직 맵에 없다 — 대포가 쏠 때까지. 명단에는 있다.</summary>
        public bool OffDuty { get; private set; }

        /// <summary>맵에서 빼 둔다 (막 고용한 알바 · 임시 알바).</summary>
        internal void Hide()
        {
            OffDuty = true; // 먼저 켜야 OnDisable이 명단에서 빼지 않는다
            gameObject.SetActive(false);
        }

        /// <summary>맵에 나온다 (`StaffCommute.Launch`).</summary>
        internal void Appear()
        {
            if (Fired || !OffDuty) return;
            OffDuty = false;
            gameObject.SetActive(true);
            FacilityPop.Play(transform, database.Logistics.FacilityPopDuration);
            Abort();
        }

        // 배달하러 가는 중 · 내려놓는 중 (해고해도 끝내게 둔다). Dropping은 ReleaseAll로 꺼지지 않는 옛 규칙 그대로
        bool Delivering => job.Dropping && State is Phase.Moving or Phase.Working;

        /// <summary>
        /// 이 알바가 차지하는(차지할) 바닥 위치: 가는 중 · 일하는 중이면 서는 위치, 대기하러 가는 중 · 대기 중이면 대기 위치, 아니면 지금 위치.
        /// 다른 알바가 서는 · 대기 위치를 고를 때 겹치지 않게 쓴다 (예약 아님).
        /// </summary>
        internal Vector3 OccupiedPosition
        {
            get
            {
                if (job.HasStand && job.Target != null) return job.Stand;
                if (wait.Has && (state == StaffState.Parked || state == StaffState.ParkTrip)) return wait.Point;
                return transform.position;
            }
        }

        /// <summary>일하러 갈 때 따라갈 Flow의 구역 (비교용, 기본은 없음 = A*).</summary>
        internal Component WorkFlow => StaffNav.Mode == StaffNav.MoveMode.ManagerFlow ? job.Target : null;

        float ThinkInterval => rules.ThinkInterval * thinkBudget.ThinkScale;

        /// <summary>측정 전용: 하던 일을 놓고 targets 사이를 쉬지 않고 걷는다. 되돌리지 않는다.</summary>
        /// <param name="zones">targets와 짝인 구역 — ManagerFlow일 때 그 구역의 Flow를 따라간다.</param>
        public void DebugRoam(List<Vector3> targets, List<Component> zones = null)
        {
            RoamState.Targets = targets;
            RoamState.Zones = zones;
            if (state == StaffState.Roam) return;
            DebugShow();
            Abort();
            Enter(StaffState.Roam);
        }

        /// <summary>측정 전용: 대포가 쏘기 전 숨은 알바를 바로 내보낸다.</summary>
        public void DebugShow()
        {
            if (!gameObject.activeSelf) Appear();
        }

        /// <summary>HUD 측정용: 할 일이 없어 대기 위치로 가는 중.</summary>
        public bool Parking => state == StaffState.ParkTrip;

        internal int CrowdId => mover.CrowdId;

        /// <summary>목적지로 가는 중 (기차가 막으면 돌아갈 곳). 없으면 null.</summary>
        internal Vector3? Heading => State == Phase.Moving && !mover.PathFailed && mover.OnNav ? mover.Destination : null;

        internal bool GoingAround => mover.GoingAround;

        /// <summary>아직 레일을 건너기 전이다 — 기차 옆을 따라 걷는 중.</summary>
        internal bool BesideTrain => mover.BesideTrain;

        /// <summary>서 있는 기차를 기다리지 않고 끝으로 돌아간다. near = 이쪽 길목, far = 건너편 길목.</summary>
        internal void GoAround(Vector3 near, Vector3 far) => mover.GoAround(near, far);

        /// <summary>순간 이동 (끌어 옮기기 · 갇힌 알바 꺼내기). 가던 중이면 새 자리에서 같은 목적지로 다시 길을 찾는다.</summary>
        void Warp(Vector3 position)
        {
            if (mover.Warp(position) && State == Phase.Moving) mover.Repath();
        }

        bool waitingForTrain;

        /// <summary>기차를 피해 비켜선 레일 거리 — 그 기차가 떠날 때까지 서 있는다 (`TrainService.KeepClear`).</summary>
        internal float? AsideAt;
        internal float AsideTime; // 기차를 돌아가며 옆으로 밀린 시간 (초)

        /// <summary>기차가 지나갈 때까지 레일 앞에서 멈춘다 (`TrainService.KeepClear`, 원본 R14).</summary>
        internal void WaitForTrain(bool wait)
        {
            if (waitingForTrain == wait) return;
            waitingForTrain = wait;
            mover.Pause(wait);
        }

        /// <summary>그 점이 레일 위인가 (알바가 서지 않는다).</summary>
        internal bool OnTrack(Vector3 point) => railTrack.OnTrack(point);

        /// <summary>재배치로 갇혀 밖으로 꺼냄 (StaffNav.RescueTrapped): 옮긴 뒤 지금 할 일(작업 · 대기 · 주차)로 다시 길을 찾는다.</summary>
        internal void Rescue(Vector3 position)
        {
            Warp(position);
            repathPending = true;
        }

        /// <summary>A* 격자를 다시 구운 뒤 (StaffNav): 같은 목적지로 길을 다시 찾는다.</summary>
        internal void RefreshPath()
        {
            if (State == Phase.Moving) mover.Repath();
        }

        void Awake()
        {
            interactor = GetComponent<Interactor>();
            stack = GetComponent<CarryStack>();
            mover = new StaffMover(this);
            targeting = new StaffTargeting(this);
            wait = new StaffWaitSpot(this);
            Stress = new StaffStress(this);
            Commute = new StaffCommute(this);
            if (TryGetComponent<Characters.CharacterAnimator>(out var look)) look.Stride = Random.value; // 걷는 박자
            interactor.RestrictToTarget = true; // 목표 존에서만 상호작용
            interactor.OwnReservation = (at, item) => at != null && at == job.Zone ? job.Reservation.Own(item) : 0; // 존이 내줄 때 더해 볼 자기 예약
            interactor.AllowScan = false; // 하차 알바가 스캔하러 갔을 때만 켠다 (GDD 7.3)
            interactor.Worked += boxes => Stress.OnSorted(boxes); // 분류 스트레스 (M50-7)
            // 역할 원판은 DecalBatch가 모든 알바 것을 메시 하나로 그린다 (최적화 2차 D3) — 원판 렌더러는 자리 표시로만
            ring = body != null ? Visuals.DecalBatch.AddRing(body.transform) : null;
            if (ring != null) body.enabled = false;
        }

        void OnEnable()
        {
            registration.Enable(this);
            tick.Start(this);
            if (Commute.Flying) return; // 내릴 때 등록 (`StaffCommute.Land`)
            mover.Register(); // 첫 알바가 부지 A* 격자를 굽는다
        }

        /// <param name="costume">true면 models[1..] 중 무작위 코스튬, 아니면 models[0] 물류 유니폼 (GDD 10.1).</param>
        /// <param name="look">정해 둔 코스튬 모델 번호 (고용 카드에 보인 얼굴). 0 = 무작위.</param>
        public void Setup(StaffRole role, StaffStats stats, bool costume, int look = 0)
        {
            if (models != null && models.Length > 0) Wear(look > 0 ? look : costume ? RollCostumeLook() : 0);
            rules = database.Staff;
            Stats = stats;
            interactor.Accuracy = rules.GetAccuracy(stats.accuracy); // 스캔 오분류 (M25-1). 단계 1 ~ 5 → 80 ~ 100% (M46-9)
            ApplyPace();
            ApplyCarry();
            Visuals.BlobShadow.Attach(gameObject, 1.1f); // 메인 라이트 그림자 대신 (2026-11-26)
            thinkTimer = Random.value * ThinkInterval; // 같은 프레임에 고용한 알바가 매번 같은 프레임에 판단하지 않게 (100명 = 90ms 끊김, 2026-11-25)
            SetRole(role);
        }

        internal int RollCostumeLook() => models != null && models.Length > 1 ? Random.Range(1, models.Length) : 0;
        internal GameObject ModelAt(int look) => models != null && look < models.Length ? models[look] : null;

        void Wear(int pick)
        {
            if (wardrobe == null)
            {
                modelRoot = models[0].transform.parent;
                Visuals.SizedModel.Attach(gameObject, database, sizes => sizes.Staff, modelRoot, null, stack.Anchor);
                wardrobe = new GameObject($"{name} Wardrobe");
                wardrobe.SetActive(false);
                wardrobe.transform.SetParent(transform.parent, false);
            }
            for (var i = 0; i < models.Length; i++)
            {
                models[i].SetActive(i == pick);
                models[i].transform.SetParent(i == pick ? modelRoot : wardrobe.transform, false);
            }
            Costume = pick > 0;
            Visuals.SkinnedCombine.Combine(models[pick], database.BoneSkins); // 스킨 메시 6개 → 재질별 하나 + 구운 애니
        }

        /// <summary>외형을 골라 입는다 (측정 · 비교).</summary>
        public void DebugWear(int pick) => Wear(pick % models.Length);

        /// <summary>지금 `BoneSkin.Enabled`대로 다시 입는다 (Animator와 비교할 때만).</summary>
        public void DebugRewear()
        {
            Visuals.SkinnedCombine.Undo(Model);
            Visuals.SkinnedCombine.Combine(Model, database.BoneSkins);
        }

        /// <summary>교육을 마쳐 능력치가 올랐다 (GDD 10.6).</summary>
        internal void Train(StaffStats stats)
        {
            Stats = stats;
            ApplyPace();
            ApplyCarry();
        }

        /// <summary>스트레스가 가득인데 쉴 자리가 없어 느리게 일하는 중 (GDD 10.5).</summary>
        public bool Tired { get; private set; }

        [SerializeField, Tooltip("머리 위 스트레스 표시 (UI 문서 15)")] StressTag stressTag;
        public StressTag StressTag => stressTag;

        void SetTired(bool on)
        {
            if (Tired == on) return;
            Tired = on;
            ApplyPace();
            if (on) toasts.Show(APC.Core.ToastKind.Tired, database.AlbaMessage("msg_tired", $"{Number}번"), transform.position, $"{Number}번");
        }

        /// <summary>걷기 · 일 속도. 지치면 `CenterConfig.TiredPace`배.</summary>
        void ApplyPace()
        {
            var pace = Tired ? database.Center.TiredPace : 1f;
            mover.Speed = rules.GetMoveSpeed(Stats.moveSpeed) * Commute.SpeedScale * pace;
            interactor.Configure(rules.PickInterval / pace, rules.InteractionDelay / pace);
            interactor.Pace = pace;
        }

        /// <summary>한 번에 드는 상자 수를 힘에 맞춘다.</summary>
        void ApplyCarry() => stack.SetCapacity(rules.GetCarryCapacity(Stats.carry));

        /// <summary>맵에서 사라진다 (해고 · 떠나는 임시 알바).</summary>
        internal void Vanish() => Destroy(gameObject);

        /// <summary>직무를 정한다 (고용 때 · 끌어다 놓기로 다시 배치 — M24-5, 엑셀 '배치').</summary>
        void SetRole(StaffRole role)
        {
            Role = role;
            SetColor(rules.GetRoleColor(role));
            interactor.Wraps = role == StaffRole.Wrap;
        }

        /// <summary>
        /// 해고 (GDD 10.3). 바로 명단에서 빠진다 (빈자리는 다시 고용 가능).
        /// 배달하러 가는 중 · 내려놓는 중이면 끝내고, 아니면 지금 일을 멈춘다. 손에 화물이 남아 있으면 배달부터 한다.
        /// </summary>
        public void Fire()
        {
            if (Fired) return;
            Fired = true;
            if (staffService != null) staffService.Remove(this);
            if (!gameObject.activeSelf) // 아직 안 온 알바
            {
                Destroy(gameObject);
                return;
            }
            if (!Delivering) Abort();
        }

        void Start()
        {
            if (siteGrid != null) siteGrid.OnMoved.Subscribe(_ => Repath()).AddTo(this);
        }

        /// <summary>모듈 재배치 알림 (GDD 4.3). 옮긴 모듈은 팝 연출(크기 0 → 1) 중이라 바로 계산하지 않고, 연출이 끝난 뒤 판단 때 <see cref="ApplyRepath"/>.</summary>
        void Repath()
        {
            if (rules == null || leaving) return;
            repathPending = true;
        }

        /// <summary>
        /// 모듈 재배치 (GDD 4.3): 서는 위치는 대상 존 로컬로 들고 있어 존과 같이 옮겨진다 — 1m 넘게 옮겨갔으면 새 자리로 다시 간다.
        /// 대기 중이면 대기 위치를 다시 고른다 (옮겨진 모듈이 대기 자리를 덮었을 수 있음).
        /// </summary>
        void ApplyRepath()
        {
            var reference = job.Target != null ? job.Target : wait.Zone;
            if (reference != null && reference.isActiveAndEnabled && !StaffTargeting.IsSettled(reference)) return; // 팝 연출이 끝난 뒤에
            repathPending = false;
            if (leaving || !mover.OnNav) return;
            if (state == StaffState.Parked || state == StaffState.ParkTrip)
            {
                ParkTripState.Begin(this);
                return;
            }
            if (job.Target == null || !job.HasStand) return;
            var stand = job.Stand;
            if (State == Phase.Moving)
            {
                if ((mover.Destination - stand).sqrMagnitude > 1f) mover.SetPath(stand, WorkFlow);
            }
            else if (state == StaffState.Work && (transform.position - stand).sqrMagnitude > 1f)
            {
                interactor.Target = null;
                Enter(StaffState.WorkTrip);
                mover.SetPath(stand, WorkFlow);
            }
        }

        void OnDestroy()
        {
            if (wardrobe != null) Destroy(wardrobe);
        }

        void OnDisable()
        {
            mover.Release();
            ReleaseAll();
            registration.Disable(this);
            tick.Stop(this);
            thinkQueued = thinkTurn = false;
            if (staffService != null && !OffDuty) staffService.Remove(this); // 아직 안 온 알바는 명단에 남는다
        }

        /// <summary>오브젝트 배치를 [적용]한 뒤 (M31-5): 하던 일(예약 · 목표 존)을 풀고 바로 다시 판단한다. 쉬는 중 · 나가는 중이면 그대로.</summary>
        public void Replan()
        {
            if (leaving || Dragged || state == StaffState.Rest) return;
            Abort();
            thinkTimer = 0f;
        }

        /// <summary>
        /// 직무를 바꾼다 (`StaffService.Assign`). 하던 일(예약 · 목표)을 풀고 바로 다시 판단한다.
        /// 손에 든 화물은 그대로 — 배달부터 끝낸다. 쉬는 중 · 나가는 중이면 직무만 바꾸고 돌아와서 따른다.
        /// </summary>
        public void Assign(StaffRole role)
        {
            SetRole(role);
            pickZone = null; // 옛 직무 때 집던 존의 담당으로 세지 않게
            if (leaving || state == StaffState.Rest) return;
            Abort();
            thinkTimer = 0f;
        }

        /// <summary>플레이어가 끌고 있는 중 (M24-5, StaffDragger — 2026-12-02 되살림). 판단 · 이동을 멈춘다.</summary>
        public bool Dragged { get; private set; }

        const float DragScale = 1.1f; // 들린 느낌 (UI 문서 11)
        Vector3 groundScale;

        /// <summary>끌기 시작: 하던 일을 멈춘다 (예약 풀기). 손에 든 화물은 그대로.</summary>
        public void BeginDrag()
        {
            if (leaving || Commute.Flying) return;
            Abort();
            interactor.AllowDrop = interactor.AllowPick = false;
            Dragged = true;
            groundScale = transform.localScale;
            transform.localScale = groundScale * DragScale;
            if (TryGetComponent<Characters.CharacterAnimator>(out var animator)) animator.UseHandling = true;
        }

        /// <summary>끄는 동안 바닥 위치로 옮긴다.</summary>
        public void DragTo(Vector3 ground) => Warp(ground);

        /// <summary>놓기: 바로 다시 판단한다 (직무는 StaffDragger가 StaffService.Assign으로 바꾼다).</summary>
        public void EndDrag()
        {
            if (Dragged) transform.localScale = groundScale;
            Dragged = false;
            if (TryGetComponent<Characters.CharacterAnimator>(out var animator)) animator.UseHandling = false;
            thinkTimer = 0f;
        }

        void APC.Core.IUpdate.OnUpdate()
        {
            var deltaTime = Time.deltaTime;
            if (rules == null || deltaTime <= 0f || Dragged || Commute.Flying) return;

            thinkTimer -= deltaTime;
            var think = thinkTimer <= 0f && !leaving; // 나가는 중엔 길만 따라간다 — 판단 예산을 일하는 알바 몫으로 (최적화 2차 4.5)
            // 위상 유지: 긴 프레임(0.25초+) 한 번에 전원이 0 아래로 → '= 간격'이면 모두 같은 프레임에 판단하게 굳는다 (100명 = 80ms 끊김, 2026-11-25)
            if (think) thinkTimer = ThinkInterval - Mathf.Repeat(-thinkTimer, ThinkInterval);
            if (think && !thinkBudget.Take(this, rules.MaxThinksPerFrame))
            {
                thinkTimer = 0f; // 다음 프레임에 다시 (차례 큐에서 기다림)
                think = false;
            }
            if (think && repathPending) ApplyRepath();
            state.Tick(this, deltaTime, think);
        }

        /// <summary>할 일 고르기 (GDD 10.4). 고른 일의 상태로 들어간다.</summary>
        internal void Think()
        {
            using var _ = StaffMarkers.Think.Auto();
            thinkBudget.CountThink();
            var carrying = stack.Count.CurrentValue;
            if (Fired && carrying == 0)
            {
                LeaveTripState.Begin(this);
                return;
            }
            if (!Stress.Full) SetTired(false);
            else if (carrying == 0) // 배달을 끝낸 뒤 휴게실로 (M27-2)
            {
                var tired = !RestTripState.HasSpot(this); // 쉴 자리가 없으면 느리게 계속 일한다 (GDD 10.5)
                SetTired(tired);
                if (!tired)
                {
                    RestTripState.Begin(this);
                    return;
                }
            }
            if (carrying == 0) onFoot = interactor.PutsBack = false;
            if (carrying > 0)
            {
                // 배달할 곳이 없으면 그 자리에서 기다린다
                if (targeting.Find(drop: true, out var dropZone))
                {
                    strandedSince = -1f;
                    WorkTripState.Go(this, dropZone, drop: true);
                }
                else if (Fired && !Commute.Temp && Stranded()) // 임시 알바는 상자를 버리지 않는다 — 자리가 날 때까지 기다린다
                {
                    // 해고인데 받아 줄 곳이 없으면 버리고 간다 — 기다리기만 해서 나가지 못했다 (2026-12-02)
                    Cargo cargo;
                    while ((cargo = stack.TakeTopMatching(_ => true)) != null) cargo.Release();
                    LeaveTripState.Begin(this);
                }
                else
                {
                    Hold();
                    IdleBackoff();
                }
                return;
            }

            if (Unplaced) // 아직 배치 안 함 — 일을 찾지 않고 센터 확장 건물 옆에서 기다린다 (GDD 10.3)
            {
                if (state == StaffState.Parked || state == StaffState.ParkTrip) IdleBackoff();
                else ParkTripState.Begin(this);
                return;
            }

            if (Role == StaffRole.Repair && WorkTripState.TryRepair(this)) return; // 고장 난 보관함은 수리소 알바만 고친다 (GDD 7.6)
            if (Role is StaffRole.Scan or StaffRole.Wrap && WorkTripState.TryScan(this)) return; // 분류할 것이 있으면 분류부터, 없으면 아래에서 하차 팔레트 → 작업대로 나른다 (M58)

            if (targeting.Find(drop: false, out var pickTarget))
            {
                WorkTripState.Go(this, pickTarget, drop: false);
                return;
            }
            if (state == StaffState.ParkTrip || state == StaffState.Parked && !wait.VisitOver)
            {
                IdleBackoff(); // 이미 기다리는 중 — 일이 없으니 판단을 늦춘다
                return;
            }
            ParkTripState.Begin(this);
        }

        /// <summary>배달할 곳을 못 찾은 지 `StrandedGiveUp`초가 지났나 (해고된 알바만 씀).</summary>
        bool Stranded()
        {
            if (strandedSince < 0f) strandedSince = Time.time;
            return Time.time - strandedSince >= StrandedGiveUp;
        }

        internal void Enter(StaffState next) => state = next;

        /// <summary>할 일이 없을 때 다음 판단을 `idleThinkMultiplier`배 뒤로 (2026-11-26). 대기 알바가 0.25초마다 존 전체를 훑던 것.</summary>
        internal void IdleBackoff() => thinkTimer = ThinkInterval * rules.IdleThinkMultiplier * (0.75f + 0.5f * Random.value); // 흩어서 위상이 묶이지 않게

        /// <summary>
        /// 다음 판단을 곧(0 ~ 간격의 절반 뒤) 하게 한다 (2026-11-26). 0으로 두면 같은 프레임에 일을 끝낸 알바들(트럭이 빔 등)이
        /// 다음 프레임에 함께 판단하고 그 뒤로도 위상이 묶여 한 프레임에 판단이 몰렸다.
        /// </summary>
        internal void ScatterNextThink() => thinkTimer = Random.value * ThinkInterval * 0.5f;

        /// <summary>도착했나. 길이 없으면 경고하고 그 자리에서 기다린다(Hold).</summary>
        internal bool Arrived()
        {
            if (!mover.OnNav) return false;
            if (mover.PathFailed)
            {
                var target = job.Target;
                StaffMover.CountNoPath();
                EditorWarning($"[StaffWorker] {name}: '{(leaving ? "출구" : target != null ? target.name : "대기 위치")}'까지 길이 없습니다.", this);
                Hold();
                return false;
            }
            return mover.Reached(ArriveDistance);
        }

        /// <summary>그 자리에서 멈춰 기다린다 (배달할 곳 없음 / 대기 위치 없음). 아무 존도 막지 않는다.</summary>
        internal void Hold()
        {
            ReleaseAll();
            mover.Stop();
            Enter(StaffState.Waiting);
        }

        internal void Abort()
        {
            ReleaseAll();
            mover.Stop();
            Enter(StaffState.Idle);
            ScatterNextThink();
        }

        /// <summary>화물 예약 · 서는 / 대기 위치 · 대상 존 · 휴게 자리를 모두 푼다. 목적이 사라진 이동 상태는 그냥 '이동'으로 (옛: 플래그만 끔).</summary>
        internal void ReleaseAll()
        {
            rest.Release(this);
            job.Reservation.Release(siteWarehouse, orderService);
            job.Clear();
            wait.Has = false;
            wait.EndVisit();
            if (state.Released != null) state = state.Released;
            if (interactor != null)
            {
                interactor.Target = null;
                interactor.AllowScan = false;
            }
        }

        /// <summary>
        /// 에디터에서만 경고 (2026-11-26). 빌드에서는 호출이 통째로 빠져 문자열도 만들지 않는다 —
        /// 기기에서 같은 상황이 반복되면 판단마다 문자열 할당 + 스택트레이스 수집(Stack Trace = ScriptOnly) + logcat 쓰기가 들었다.
        /// </summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal static void EditorWarning(string message, Object context) => GameLog.Warn(message, context);

        void SetColor(Color color)
        {
            if (ring != null)
            {
                ring.Color = color;
                return;
            }
            if (body == null) return;
            block ??= new MaterialPropertyBlock();
            body.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            body.SetPropertyBlock(block);
        }
    }
}
