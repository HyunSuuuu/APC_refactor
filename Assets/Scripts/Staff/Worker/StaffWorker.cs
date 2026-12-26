using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 알바 1명 (GDD 10). 부지 A* 격자(StaffNav)로 움직이고 (2026-11-26 NavMesh 삭제), 플레이어와 같은 Interactor + CarryStack으로 존과 상호작용한다.
    /// 작업 상태 머신 (GDD 10.4): 대기 → 대상 탐색 · 예약 → 집으러 이동 → 집기 → 운반 → 내려놓기 → 대기.
    /// - 집는 곳은 역할로 정한다: 하차 = 트럭 픽업 존, 분류 = 팔레트 둘레 존, 피킹 = 선반 둘레 존.
    /// - 내려놓는 곳은 **들고 있는 화물**로 정한다 (그 화물을 받는 존). 그래서 역할을 바꿔도 들고 있던 화물은 원래 목적지로 간다.
    /// - 2026-11-19 알바 상호작용 개편: 작업 자리(WorkSlot)는 **예약하지 않는다**. 존 사각형 안에 들어가 멈추면 일한다 (플레이어와 같음).
    ///   서는 위치 = 후보(WorkSlot) 중 사람 적은 곳 → 다 차면 존 안에서 비켜 서기. 존 고르기 = 거리 + 같은 직무 몰림 벌점.
    ///   화물 예약(트럭 · 선반 빈자리 · 주문 수요)은 그대로.
    /// - 할 일이 없으면 마지막 일한 존 밖으로 비켜 선 곳(일한 적 없으면 생성 지점 근처)에서 기다린다 (Parked, 아무 존도 막지 않음).
    /// - 작업 고정 · 전환 쿨타임 · 가이드 화살표는 플레이어 전용이라 쓰지 않는다 (GDD 5.4).
    /// R6-1 나눔: 이 클래스는 판단(Think) · 상태 전환 · 공용 부품만 든다. 상태별 동작 = <see cref="StaffState"/> 하위 클래스,
    /// 근무 칸 = <see cref="StaffDuty"/>, 스트레스 = <see cref="StaffStress"/>, 길 = <see cref="StaffMover"/>, 일감 · 예약 = <see cref="StaffJob"/>,
    /// 존 · 서는 위치 고르기 = <see cref="StaffTargeting"/>, 대기 위치 = <see cref="StaffWaitSpot"/>, 휴게 = <see cref="StaffRestVisit"/>.
    /// </summary>
    [RequireComponent(typeof(Interactor), typeof(CarryStack))]
    public sealed class StaffWorker : MonoBehaviour, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        [Inject] internal ForkliftYards forkliftYards; // R3-1
        [Inject] internal Toasts toasts; // R5-2: 옛 정적 UI.ToastQueue
        Registration<StaffWorker> registration; // 켜진 동안 Registry<StaffWorker>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(Registry<StaffWorker> registry) => registration.Bind(registry, this);
        [Inject] internal Registry<RestSeat> restSeats; // R3-1
        [Inject] internal Registry<RestArea> restAreas; // R3-1
        [Inject] internal Registry<InteractionZone> interactionZones; // R3-1
        [Inject] internal Registry<SharedStorage> sharedStorages; // R3-1
        [Inject] internal GameManager gameManager; // R2-5
        [Inject] internal GameDatabase database; // R2-5
        [Inject] internal Warehouse siteWarehouse; // R2-5
        [Inject] internal Orders.OrderService orderService; // R2-5
        [Inject] internal StaffService staffService; // R2-5
        [Inject] internal StaffThinkBudget thinkBudget; // R9-4: 옛 정적 StaffThinkBudget
        [Inject] internal Economy.PartService partService; // R2-5
        [Inject] internal Site.SiteGrid siteGrid; // R2-5
        [Inject] internal Site.IPlacementSpace space; // R4-3
        [Inject] internal BrokenStorages brokenStorages; // 옛 StorageRepair 정적 목록
        [Inject] internal Site.FullMap fullMap; // 전체 맵에만 (R14) — 스트레스 없음 · 창고 알바 작업 범위
        [Inject] internal Site.CapsuleMap capsuleMap; // 캡슐 맵에만 (R14) — 구 캡슐은 2개씩
        [Inject] internal Rail.RailTrack railTrack; // 전체 맵에만 (R14) — 레일 위에 서지 않음
        [Inject] internal Registry<LandmarkSorter> sorters; // R14: 원본 LandmarkSorter.Of
        [Inject] internal Site.CannonShow cannonShow; // 성 맵에만 (R15) — 대포로 처음 오기
        [Inject] internal Site.CastleWorks works; // 성 맵에만 (R15) — 휴식 공간 · 교육장 강화
        [Inject] internal Rail.RailNetwork network; // 전체 맵에만 (R15) — 기차에 태울 승강장
        [Inject] internal Rail.TrainService trains; // 전체 맵에만 (R15)
        [Inject] internal StaffZones zones; // 성 맵에만 (R15) — 보관 알바 구역 담당
        [Inject] internal Workshop.WorkshopService workshop; // 아이디어 시연 씬에만 (IdeaProposal A) — 신선 작업장
        [Inject] internal TraitService traitService; // 아이디어 시연 씬에만 (IdeaProposal B) — 특성 · 교육
        [Inject] internal GrowthPerks perks; // 아이디어 시연 씬에만 — 레벨업 카드
        [Inject] internal Fun.FunPack fun; // 성 맵에만 — 경력 · 팀워크 · 방침 · 황금 택배 효과 · 너구리 쫓기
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
        [SerializeField, Tooltip("지게차 모델 (Prop/Forklift + 포크 Plastic_Pallet, 꺼진 채). 지게차 직무일 때만 켠다 (M11-8)")] GameObject forklift;
        [SerializeField, Tooltip("지게차 포크 팔레트 위 — 상자가 격자로 쌓이는 바닥")] Transform forkliftAnchor;
        [SerializeField, Min(1), Tooltip("지게차 팔레트 한 층 상자 수 = 이 값 × 이 값 (2026-12-09 `임시`)")] int forkliftGrid = 2;
        [SerializeField, Min(0.1f), Tooltip("지게차 팔레트 위 상자 간격 (m, 분류 팔레트와 같은 0.6 `임시`)")] float forkliftSpacing = 0.6f;
        [SerializeField, Tooltip("퇴사할 때 깜빡이는 색")] Color angryColor = new(0.9f, 0.1f, 0.1f);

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

        internal StaffState state = StaffState.Idle;
        internal CargoZone pickZone; // 마지막으로 집은 존 — 나르는 동안에도 그 존의 담당으로 센다 (CountSameRoleAt, M50-7)
        internal bool leaving; // 출구로 가는 중 — Abort로도 꺼지지 않는다 (출근 SetOffDuty(false)에서만)
        internal float leaveStartedAt;
        internal bool riding; // 지게차를 타고 있다 (열쇠 HasKey와 따로, 2026-12-10)
        internal bool waitingAtYard; // 구역에 와서 빈 지게차를 기다리는 중 (YardTripState가 켬, 기다릴 일이 없어지면 끔)
        internal ForkliftWaitBubble waitBubble;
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

        /// <summary>파트별 직무 · 열쇠 · 일급 (R6-1, 옛 StaffWorker 필드).</summary>
        public StaffDuty Duty { get; } = new();

        /// <summary>스트레스 · 못 쉰 시간 (M50-7 · M50-10, R6-1 나눔).</summary>
        public StaffStress Stress { get; private set; }

        /// <summary>대포로 처음 오기 (성 맵, R15 나눔).</summary>
        public StaffCommute Commute { get; private set; }

        /// <summary>대포로 일터에 오는 맵 (성 맵).</summary>
        internal bool ByCannon => cannonShow != null && cannonShow.Running;

        /// <summary>맡은 작업장 (성 맵의 냉장고 · 온장고). 그 작업대 재료만 나르고 그 작업대에만 선다. 다른 직무 · 다른 맵은 null.</summary>
        public Workshop.StationWeb Web { get; internal set; }

        /// <summary>성 맵 보관 알바의 담당 구역 (`StaffZones`). 다른 직무 · 다른 맵은 None.</summary>
        public Site.WorkZone WorkZone { get; internal set; }

        /// <summary>타고난 성격 · 배운 특성 (IdeaProposal 4.4). 설정이 없는 씬은 효과 없음.</summary>
        public StaffTraits Traits { get; private set; }

        /// <summary>경력 등급 · 오늘 기록 (`FunPack`). 성 맵이 아니면 늘 1등급.</summary>
        public Fun.StaffCareer Career { get; private set; }

        internal TrainingSession training; // 교육장에 가 있다 (교육자 · 교육생)
        internal StaffWorker mentor; // 이 사수를 따라다니며 배우는 중
        internal float shadowTime;
        internal float shadowRepath;

        /// <summary>교육 · 따라다니기 중인가 (화면 표시).</summary>
        public bool Learning => training != null || mentor != null;
        public StaffWorker Mentor => mentor;
        public float ShadowProgress => mentor != null ? Mathf.Clamp01(shadowTime / database.Traits.ShadowSeconds) : 0f;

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

        /// <summary>지금 열쇠를 가졌다 (지금 직무가 보관 · 상차이고 지금 파트 열쇠).</summary>
        public bool HasKey => StaffDuty.CanHoldKey(Role) && Duty.HasKeyForPart(partService != null ? partService.Part.CurrentValue : 0);

        /// <summary>열쇠를 주거나 거둔 뒤: 하던 일을 풀고 다시 판단 (지게차 구역으로 타러 · 세우러).</summary>
        internal void KeyChanged()
        {
            pickZone = null;
            if (leaving || state == StaffState.Rest) return;
            Abort();
            thinkTimer = 0f;
        }

        /// <summary>퇴근 중 · 퇴근함 (M26-2): 들고 있던 화물을 배달한 뒤 생성 지점으로 걸어가 꺼진다. 명단에는 남는다.</summary>
        public bool OffDuty { get; private set; }

        /// <summary>퇴근 · 출근 (StaffService가 파트마다). 출근이면 꺼져 있던 알바를 켠다(위치는 StaffService가 생성 지점으로).</summary>
        internal void SetOffDuty(bool off)
        {
            if (Fired || off == OffDuty) return;
            OffDuty = off;
            strandedSince = -1f;
            if (off)
            {
                Stress.ClearBlocked(); // 파트가 끝나 퇴근하면 못 쉰 시간 0 (M50-10)
                if (!gameObject.activeSelf) return;
                if (!Delivering) Abort(); // 배달 중이면 끝내고 퇴근
                return;
            }
            leaving = false;
            Stress.ResetForShift(); // 출근하면 0 (M50-7 · M50-10)
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
                FacilityPop.Play(transform, database.Logistics.FacilityPopDuration);
            }
            Abort();
        }

        // 배달하러 가는 중 · 내려놓는 중 (해고 · 퇴근이 끝내게 둔다). Dropping은 ReleaseAll로 꺼지지 않는 옛 규칙 그대로
        bool Delivering => job.Dropping && State is Phase.Moving or Phase.Working;

        /// <summary>막 고용해 직무가 없는 알바: 걸어 나가지 않고 바로 화면에서 뺀다. 직무를 받으면 SetOffDuty(false)로 출근.</summary>
        internal void HideInReserve()
        {
            OffDuty = true; // 먼저 켜야 OnDisable이 명단에서 빼지 않는다
            gameObject.SetActive(false);
        }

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

        float ThinkInterval => rules.ThinkInterval * thinkBudget.ThinkScale;

        /// <summary>HUD 측정용: 할 일이 없어 대기 위치로 가는 중.</summary>
        internal bool Parking => state == StaffState.ParkTrip;

        internal int CrowdId => mover.CrowdId;

        /// <summary>목적지로 가는 중 (기차가 막으면 돌아갈 곳). 없으면 null.</summary>
        internal Vector3? Heading => State == Phase.Moving && state != StaffState.YardTrip && !mover.PathFailed && mover.OnNav ? mover.Destination : null;

        internal bool GoingAround => mover.GoingAround;

        /// <summary>아직 레일을 건너기 전이다 — 기차 옆을 따라 걷는 중.</summary>
        internal bool BesideTrain => mover.BesideTrain;

        /// <summary>전체 맵: 서 있는 기차를 기다리지 않고 끝으로 돌아간다. near = 이쪽 길목, far = 건너편 길목.</summary>
        internal void GoAround(Vector3 near, Vector3 far) => mover.GoAround(near, far);

        /// <summary>순간 이동 (벨트 설치에 밀려남, BeltPlacer). 가던 중이면 새 자리에서 같은 목적지로 다시 길을 찾는다.</summary>
        public void Warp(Vector3 position)
        {
            if (mover.Warp(position) && State == Phase.Moving) mover.SetPath(mover.Destination);
        }

        bool waitingForTrain;

        /// <summary>전체 맵: 기차가 지나갈 때까지 레일 앞에서 멈춘다 (`TrainService.KeepClear`, 원본 R14).</summary>
        internal void WaitForTrain(bool wait)
        {
            if (waitingForTrain == wait) return;
            waitingForTrain = wait;
            mover.Pause(wait);
        }

        /// <summary>그 점이 레일 위인가 (전체 맵만, 알바가 서지 않는다).</summary>
        internal bool OnTrack(Vector3 point) => railTrack != null && railTrack.OnTrack(point);

        /// <summary>재배치로 갇혀 밖으로 꺼냄 (StaffNav.RescueTrapped): 옮긴 뒤 지금 할 일(작업 · 대기 · 주차)로 다시 길을 찾는다.</summary>
        internal void Rescue(Vector3 position)
        {
            Warp(position);
            repathPending = true;
        }

        /// <summary>A* 격자를 다시 구운 뒤 (StaffNav): 같은 목적지로 길을 다시 찾는다.</summary>
        internal void RefreshPath()
        {
            if (State == Phase.Moving) mover.SetPath(mover.Destination);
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
            Traits = new StaffTraits(this);
            Career = new Fun.StaffCareer(this);
            interactor.RestrictToTarget = true; // 목표 존에서만 상호작용
            interactor.OwnReservation = (at, item) => at != null && at == job.Zone ? job.Reservation.Own(item) : 0; // 존이 내줄 때 더해 볼 자기 예약
            interactor.AllowScan = false; // 하차 알바가 스캔하러 갔을 때만 켠다 (GDD 7.3)
            interactor.Worked += boxes => Stress.OnSorted(boxes); // 분류 스트레스 (M50-7)
            interactor.Worked += Career.Worked;
            StressGauge.Attach(this);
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

        /// <summary>
        /// 탈주 (M26-5, 알바비를 못 받음 · 파산): 해고처럼 명단에서 빠지고, 몸통이 빨갛게 깜빡이며 제자리에서 두 번 뛴 뒤
        /// 들고 있던 화물을 배달하고 생성 지점으로 걸어 나가 사라진다.
        /// </summary>
        public void Quit()
        {
            if (Fired) return;
            Fire();
            if (!gameObject.activeSelf) return; // 퇴근해 꺼져 있던 알바는 Fire가 바로 지움
            mover.Pause(true);
            var roleColor = rules.GetRoleColor(Role);
            var bodyTransform = models != null && models.Length > 0 ? models[0].transform.parent : body.transform; // 모델이면 모델째 뛴다
            DOTween.Sequence()
                .Append(DOVirtual.Float(0f, 1f, 0.9f, t => SetColor(Color.Lerp(roleColor, angryColor, Mathf.PingPong(t * 6f, 1f)))))
                .Join(bodyTransform.DOLocalJump(bodyTransform.localPosition, 0.5f, 2, 0.9f))
                .OnComplete(() =>
                {
                    SetColor(roleColor);
                    mover.Pause(false);
                })
                .SetLink(gameObject);
        }

        /// <param name="costume">true면 models[1..] 중 무작위 코스튬, 아니면 models[0] 물류 유니폼 (GDD 10.1).</param>
        public void Setup(StaffRole role, StaffStats stats, bool costume)
        {
            if (models != null && models.Length > 0) Wear(costume && models.Length > 1 ? Random.Range(1, models.Length) : 0);
            rules = database.Staff;
            Stats = stats;
            Traits.SetPersonality(stats.personalities);
            ApplyTraits();
            thinkTimer = Random.value * ThinkInterval; // 같은 프레임에 고용한 알바가 매번 같은 프레임에 판단하지 않게 (100명 = 90ms 끊김, 2026-11-25)
            for (var p = 1; p <= StaffDuty.Parts; p++) Duty.SetRoleForPart(p, role); // 대기(Idle)면 셋 다 비어 보관함 (M37)
            SetRole(role);
        }

        void Wear(int pick)
        {
            for (var i = 0; i < models.Length; i++) models[i].SetActive(i == pick);
            Costume = pick > 0;
            Visuals.SkinnedCombine.Combine(models[pick]); // 스킨 메시 6개 → 재질별 하나 (드로 절반, 2026-11-27)
        }

        float WalkSpeed => rules.GetMoveSpeed(Stats.moveSpeed, Traits.MoveSteps) * Traits.WalkScale * (perks != null ? perks.WalkScale : 1f) * (works != null ? works.WalkScale : 1f) * Commute.SpeedScale
            * (fun != null ? fun.WalkScale(this) * (Chasing ? fun.Config.Sprint : 1f) : 1f);

        /// <summary>성격 · 특성 · 성장 카드가 바뀜: 이동 속도 · 드는 수 · 정확도 · 작업대 속도를 다시.</summary>
        internal void ApplyTraits()
        {
            if (rules == null) return; // Setup 전
            interactor.Accuracy = Mathf.Clamp(rules.GetAccuracy(Stats.accuracy) + Traits.AccuracyBonus, 50, 100); // 단계 1 ~ 5 → 80 ~ 100% (M46-9)
            interactor.WorkSpeed = Traits.StationSpeed * (fun != null ? fun.StationScale(this) : 1f);
            interactor.TheftChance = Traits.TheftChance;
            interactor.Configure(rules.PickInterval / (Traits.HandScale * (fun != null ? fun.HandScale(this) : 1f)), rules.InteractionDelay);
            mover.Speed = WalkSpeed;
            ApplyCarry();
        }

        /// <summary>경력 · 팀워크 · 방침 · 황금 택배 · 왕관이 바뀜 (`FunPack`): 걷는 중이어도 바로 빨라지거나 느려진다.</summary>
        internal void ApplyFun()
        {
            if (rules == null) return; // Setup 전
            ApplyTraits();
            mover.ApplySpeed();
        }

        /// <summary>능력치 하나를 영구히 +1 (오늘의 알바왕). 이미 최고면 false.</summary>
        internal bool Grow(StaffStat stat)
        {
            var stats = Stats;
            ref var value = ref stats.moveSpeed;
            if (stat == StaffStat.Strength) value = ref stats.carry;
            else if (stat == StaffStat.Accuracy) value = ref stats.accuracy;
            if (value >= rules.StatMax) return false;
            value++;
            Stats = stats;
            ApplyFun();
            return true;
        }

        // ── 너구리 쫓기 (`Fun.ParcelThief`) ─────────────────────────────

        internal bool Chasing => state == StaffState.Chase;

        /// <summary>쫓을 때 걷는 속도 (m/s) — 먼저 닿을 알바를 고를 때.</summary>
        internal float Pace => Mathf.Max(0.5f, mover.Speed);

        /// <summary>손이 비어 바로 뛰어갈 수 있다.</summary>
        internal bool CanChase => isActiveAndEnabled && !Carrying && !Fired && !OffDuty && !leaving && !Dragged && !Learning && !Chasing && !Commute.Flying && Role != StaffRole.Idle && mover.OnNav;

        internal void BeginChase()
        {
            ChaseState.Begin(this);
            ApplyFun();
        }

        internal void EndChase()
        {
            if (Chasing) Abort();
            ApplyFun();
        }

        /// <summary>휴식 공간 · 교육장을 강화했거나(성 맵 `CastleWorks`) 성장 카드를 골랐다: 이동 속도와 드는 수를 다시.</summary>
        internal void ApplyZoneBoost()
        {
            if (rules == null) return; // Setup 전
            mover.Speed = WalkSpeed;
            ApplyRide();
        }

        /// <summary>맵에서 사라진다: 해고면 지우고, 퇴근이면 다음 근무까지 꺼 둔다 (M26-2).</summary>
        internal void Vanish()
        {
            leaving = false;
            Enter(StaffState.Idle);
            if (Fired)
            {
                Destroy(gameObject);
                return;
            }
            gameObject.SetActive(false);
        }

        /// <summary>직무를 정한다 (고용 때 · 끌어다 놓기로 다시 배치 — M24-5, 엑셀 '배치').</summary>
        void SetRole(StaffRole role)
        {
            Role = role;
            SetColor(rules.GetRoleColor(role));
            interactor.Materials = role == StaffRole.Fresh; // 하차 팔레트 · 작업대의 재료는 신선 작업장 알바만 나른다
            ApplyRide();
            ApplyTraits(); // 기계치 = 분류 · 지게차 정확도
        }

        /// <summary>지게차를 타고 있다 (ForkliftYard가 서 있는 지게차 수를 셀 때).</summary>
        public bool Riding => riding;

        /// <summary>지금 지게차를 탄 알바 수.</summary>
        public static int CountRiding(Registry<StaffWorker> all) // R3-1: 목록을 인자로
        {
            var n = 0;
            foreach (var worker in all ?? None) if (worker.riding) n++;
            return n;
        }

        /// <summary>탄 모습 · 적재량 · 상자 자리 · 그림자를 riding에 맞춘다.</summary>
        internal void ApplyRide()
        {
            ApplyCarry();
            interactor.Forklift = riding;
            if (forklift != null) forklift.SetActive(riding);
            if (riding && forkliftAnchor != null) stack.UseAnchor(forkliftAnchor, forkliftGrid, forkliftSpacing);
            else stack.UseAnchor(null); // 지게차에서 내리면 머리 위로
            if (TryGetComponent<Characters.CharacterAnimator>(out var animator)) animator.UseRiding = riding; // riding 애니
            Visuals.BlobShadow.Attach(gameObject, riding ? ForkliftYard.ShadowSize : 1.1f); // 메인 라이트 그림자 대신 (2026-11-26)
        }

        void ApplyCarry()
        {
            var carry = rules.GetCarry(riding ? StaffRole.Forklift : StaffRole.Idle, Stats.carry); // 지게차 = 힘 적재량 × 4 (2026-12-09 `임시`) — 열쇠만 있고 안 탔으면 맨손
            if (!riding && fullMap != null)
            {
                var most = works != null ? works.StaffCarry : fullMap.Config.StaffCarryAt(0); // 전체 맵은 최대 5개 (2026-12-22 사용자), 성 맵은 교육장 단계만큼
                carry = Role == StaffRole.Fresh ? most + Mathf.Max(0, Stats.carry - 1) // 작업장 알바는 힘 1단계마다 하나 더 — 상한만 두면 힘 1도 상한에 닿아 모두 같은 수를 든다 (2026-12-26 `임시`)
                    : fun != null && fun.Config.Variety ? Mathf.Max(Mathf.Min(2, most), most + Stats.carry - 3) // 나머지 직무도 힘이 보통(3)보다 세면 더, 약하면 덜 (2026-12-27 `임시`)
                    : Mathf.Min(carry, most);
            }
            if (!riding && Role is StaffRole.Unload or StaffRole.Scan && capsuleMap != null) carry = Mathf.Min(carry, capsuleMap.StaffCapsuleCarry); // 캡슐 맵: 구 모양 캡슐은 2개씩
            if (!riding) carry += Traits.CarryBonus + (perks != null ? perks.CarryBonus : 0) + (fun != null ? fun.CarryBonus(this) : 0); // 근육맨은 맨손만 — 지게차 배수에 안 곱한다 (IdeaProposal 문제 4)
            stack.SetCapacity(Mathf.Max(1, carry));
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
            if (!gameObject.activeSelf) // 퇴근해 꺼진 알바 (M26-2)
            {
                Destroy(gameObject);
                return;
            }
            if (!Delivering) Abort();
        }

        void Start()
        {
            if (siteGrid != null) siteGrid.OnMoved.Subscribe(_ => Repath()).AddTo(this);
            if (perks != null) perks.Changed.Subscribe(_ => ApplyZoneBoost()).AddTo(this); // 성장 카드(이동 · 드는 수)는 이미 일하는 알바에게도 바로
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
            if (state == StaffState.YardTrip)
            {
                YardTripState.Begin(this); // 지게차 구역이 옮겨졌을 수 있다
                return;
            }
            if (state == StaffState.Parked || state == StaffState.ParkTrip)
            {
                ParkTripState.Begin(this);
                return;
            }
            if (job.Target == null || !job.HasStand) return;
            var stand = job.Stand;
            if (State == Phase.Moving)
            {
                if ((mover.Destination - stand).sqrMagnitude > 1f) mover.SetPath(stand);
            }
            else if (state == StaffState.Work && (transform.position - stand).sqrMagnitude > 1f)
            {
                interactor.Target = null;
                Enter(StaffState.WorkTrip);
                mover.SetPath(stand);
            }
        }

        void OnDisable()
        {
            riding = false; // 꺼지면 지게차는 구역으로 (모습은 다시 켜진 뒤 Update에서 맞춘다 — 꺼지는 중엔 자식을 못 건드림)
            mover.Release();
            ReleaseAll();
            registration.Disable(this);
            tick.Stop(this);
            thinkQueued = thinkTurn = false;
            if (staffService != null && !OffDuty) staffService.Remove(this); // 퇴근해 꺼진 알바는 명단에 남는다 (M26-2)
        }

        /// <summary>
        /// 세이브 불러오기 (M31-9, 2026-12-15 칸 하나로): 파트 칸(1 ~ 3, 0 = 대기 명단) · 직무 · 열쇠 · 오늘 일함 · 스트레스를 넣는다. 지금 파트 출근 · 퇴근은 StaffService.ApplyPart가.
        /// </summary>
        internal void RestoreState(int part, StaffRole role, bool key, bool workedToday, float savedStress, int unpaidWage, int unpaidDays)
        {
            Duty.Restore(part, role, key, workedToday, unpaidWage, unpaidDays);
            Stress.Restore(savedStress);
        }

        /// <summary>오브젝트 배치를 [적용]한 뒤 (M31-5): 하던 일(예약 · 목표 존)을 풀고 바로 다시 판단한다. 쉬는 중 · 퇴근 중이면 그대로.</summary>
        public void Replan()
        {
            if (leaving || Dragged || state == StaffState.Rest) return;
            Abort();
            thinkTimer = 0f;
        }

        /// <summary>
        /// 명부에서 직무를 바꾼다 (M35-1, StaffService.Assign — 옛 끌어서 배치 M24-5 삭제). 하던 일(예약 · 목표)을 풀고 바로 다시 판단한다.
        /// 손에 든 화물은 그대로 — 배달부터 끝낸다. 쉬는 중 · 퇴근 중이면 직무만 바꾸고 돌아와서 따른다.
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

        /// <summary>끌기 시작: 하던 일을 멈춘다 (예약 풀기). 손에 든 화물은 그대로.</summary>
        public void BeginDrag()
        {
            if (leaving || Commute.Flying) return;
            Abort();
            interactor.AllowDrop = interactor.AllowPick = false;
            Dragged = true;
            // handling 애니 (모든 알바 모델 공용 컨트롤러). 지게차를 탄 채면 안 함 — 지게차째 들리므로 riding 그대로 (2026-12-10 사용자)
            if (TryGetComponent<Characters.CharacterAnimator>(out var animator)) animator.UseHandling = !animator.UseRiding;
        }

        /// <summary>끄는 동안 바닥 위치로 옮긴다.</summary>
        public void DragTo(Vector3 ground) => Warp(ground);

        /// <summary>놓기: 바로 다시 판단한다 (직무는 StaffDragger가 StaffService.Assign으로 바꾼다).</summary>
        public void EndDrag()
        {
            Dragged = false;
            if (TryGetComponent<Characters.CharacterAnimator>(out var animator)) animator.UseHandling = false;
            thinkTimer = 0f;
        }

        void APC.Core.IUpdate.OnUpdate()
        {
            if (!riding && forklift != null && forklift.activeSelf && rules != null) ApplyRide(); // 탄 채 꺼졌다 켜짐 → 내린 모습으로
            YardTripState.UpdateWaitBubble(this);
            var deltaTime = Time.deltaTime;
            if (rules == null || deltaTime <= 0f || Dragged || Commute.Flying) return;
            Traits.Tick(deltaTime);
            Career.Walk();

            thinkTimer -= deltaTime;
            var think = thinkTimer <= 0f && !leaving; // 퇴근 중엔 길만 따라간다 — 판단 예산을 일하는 알바 몫으로 (최적화 2차 4.5)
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
            thinkBudget.CountThink();
            if (YardTripState.NeedsYard(this)) // 지게차 타러 · 세우러 (열쇠, 2026-12-10)
            {
                YardTripState.Begin(this);
                return;
            }
            var carrying = stack.Count.CurrentValue;
            if (training != null && carrying == 0 && !Fired) // 교육장으로 — 파트가 바뀌어도 끝까지 (IdeaProposal 4.4)
            {
                TrainingTripState.Begin(this);
                return;
            }
            if ((Fired || OffDuty) && carrying == 0)
            {
                LeaveTripState.Begin(this);
                return;
            }
            if (!Stress.Full) Stress.ClearBlocked(); // 못 쉰 시간은 쉬어야 할 때만 (M50-10)
            if (Stress.Full && carrying == 0) // 배달을 끝낸 뒤 휴게실로 (M27-2)
            {
                RestTripState.Begin(this);
                return;
            }
            if (mentor != null && carrying == 0)
            {
                ShadowState.Begin(this);
                return;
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
                else if ((Fired || OffDuty) && !ByCannon && Stranded()) // 성 맵은 상자를 버리지 않는다 — 자리가 날 때까지 기다린다
                {
                    // 퇴근 · 해고인데 받아 줄 곳이 없으면 버리고 간다 — 기다리기만 해서 퇴근을 못 했다 (2026-12-02)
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

            if (WorkTripState.TryRepair(this)) return; // 고장 난 보관함은 아무 직무나 한 명이 고친다 (2026-12-10)
            if (Role == StaffRole.Scan && WorkTripState.TryScan(this)) return; // 분류할 것이 있으면 분류부터, 없으면 아래에서 하차 팔레트 → 작업대로 나른다 (M58)

            if (Role == StaffRole.Fresh && WorkTripState.TryStation(this, workshop != null ? workshop.Config.StaffMinBatch : 1)) return; // 완성에 가까운 일부터: 조합 → 개봉 → 재료 가져오기 (IdeaProposal 3.5)

            if (targeting.Find(drop: false, out var pickTarget))
            {
                WorkTripState.Go(this, pickTarget, drop: false);
                return;
            }
            if (Role == StaffRole.Fresh && WorkTripState.TryStation(this, 1)) return; // 가져올 것이 없으면 재료가 1개분이라도
            if (state == StaffState.Parked || state == StaffState.ParkTrip)
            {
                IdleBackoff(); // 이미 기다리는 중 — 일이 없으니 판단을 늦춘다
                return;
            }
            ParkTripState.Begin(this);
        }

        /// <summary>배달할 곳을 못 찾은 지 `StrandedGiveUp`초가 지났나 (퇴근 · 해고 알바만 씀).</summary>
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
                EditorWarning($"[StaffWorker] {name}: '{(leaving ? "출구" : target != null ? target.name : "대기 위치")}'까지 길이 없습니다. {transform.position} → {mover.Destination}", this);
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
