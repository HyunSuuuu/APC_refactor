using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Economy;
using APC.Interaction;
using APC.Logistics;
using APC.Orders;
using APC.Site;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 알바 1명 (GDD 11). 부지 A* 격자(StaffNav)로 움직이고 (2026-11-26 NavMesh 삭제), 플레이어와 같은 Interactor + CarryStack으로 존과 상호작용한다.
    /// 작업 상태 머신 (GDD 11.4): 대기 → 대상 탐색 · 예약 → 집으러 이동 → 집기 → 운반 → 내려놓기 → 대기.
    /// - 집는 곳은 역할로 정한다: 하차 = 트럭 픽업 존, 분류 = 팔레트 둘레 존, 피킹 = 선반 둘레 존.
    /// - 내려놓는 곳은 **들고 있는 화물**로 정한다 (그 화물을 받는 존). 그래서 역할을 바꿔도 들고 있던 화물은 원래 목적지로 간다.
    /// - 2026-11-19 알바 상호작용 개편: 작업 자리(WorkSlot)는 **예약하지 않는다**. 존 사각형 안에 들어가 멈추면 일한다 (플레이어와 같음).
    ///   서는 위치 = 후보(WorkSlot) 중 사람 적은 곳 → 다 차면 존 안에서 비켜 서기. 존 고르기 = 거리 + 같은 직무 몰림 벌점.
    ///   화물 예약(트럭 · 선반 빈자리 · 주문 수요)은 그대로.
    /// - 할 일이 없으면 마지막 일한 존 밖으로 비켜 선 곳(일한 적 없으면 생성 지점 근처)에서 기다린다 (Parked, 아무 존도 막지 않음).
    /// - 작업 고정 · 전환 쿨타임 · 가이드 화살표는 플레이어 전용이라 쓰지 않는다 (GDD 5.3).
    /// </summary>
    [RequireComponent(typeof(Interactor), typeof(CarryStack))]
    public sealed class StaffWorker : MonoBehaviour
    {
        [Inject] APC.Staff.ForkliftYards forkliftYards; // R3-1
        [Inject] APC.Core.Toasts toasts; // R5-2: 옛 정적 UI.ToastQueue
        APC.Core.Registration<StaffWorker> registration; // 켜진 동안 Registry<StaffWorker>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<StaffWorker> registry) => registration.Bind(registry, this);
        [Inject] APC.Core.Registry<APC.Staff.RestSeat> restSeats; // R3-1
        [Inject] APC.Core.Registry<APC.Staff.RestArea> restAreas; // R3-1
        [Inject] APC.Core.Registry<APC.Interaction.InteractionZone> interactionZones; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.SharedStorage> sharedStorages; // R3-1
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Logistics.Warehouse siteWarehouse; // R2-5
        [Inject] APC.Orders.OrderService orderService; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] APC.Site.IPlacementSpace space; // R4-3
        [Inject] APC.Logistics.BrokenStorages brokenStorages; // 옛 StorageRepair 정적 목록
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        // 대기 위치 후보 · 정렬 기준 재사용 (Park마다 List · 클로저 할당 → 알바 100명 GC, 2026-11-25). 메인 스레드 · 재진입 없음
        static readonly List<Vector3> WaitCandidates = new();
        static readonly Core.Registry<StaffWorker> None = new(); // 컨테이너 없는 씬 = 빈 목록
        Core.Registry<StaffWorker> Workers => registration.Registry ?? None; // 켜진 알바 전부 (R3-1, 옛 정적 Workers)
        static Vector3 sortOrigin;
        static readonly System.Comparison<Vector3> ByOriginDistance = (a, b) => FlatDistance(a, sortOrigin).CompareTo(FlatDistance(b, sortOrigin));
        const float ParkRetryDelay = 1f;

        const float ArriveDistance = 0.2f;
        // 도착했는데 이만큼(초) 동안 상호작용이 시작되지 않으면 포기한다 (서는 위치가 존 밖에 있는 등 배치 오류 대비)
        const float StuckTimeout = 3f;
        // 대기 위치는 어떤 존 사각형에서도 이만큼(m) 떨어진다 (몸이 존에 걸쳐 바닥 색이 켜지지 않게, 알바 반경 0.3 근처)
        const float WaitZoneClearance = 0.2f;

        public enum Phase { Idle, Moving, Working, Parked, Waiting, Resting }

        /// <summary>반품 알바가 지금 찾는 일 (GDD 11.3 '막히는 곳부터').</summary>
        [SerializeField, Tooltip("역할 색을 칠할 것 (모델이 있으면 발밑 원판)")] Renderer body;
        [SerializeField, Tooltip("외형 후보. [0] = 물류 유니폼, [1..] = 코스튬 (Setup에서 하나만 켠다, GDD 11.1). 비우면 그대로")] GameObject[] models;
        [SerializeField, Tooltip("지게차 모델 (Prop/Forklift + 포크 Plastic_Pallet, 꺼진 채). 지게차 직무일 때만 켠다 (M11-8)")] GameObject forklift;
        [SerializeField, Tooltip("지게차 포크 팔레트 위 — 상자가 격자로 쌓이는 바닥")] Transform forkliftAnchor;
        [SerializeField, Min(1), Tooltip("지게차 팔레트 한 층 상자 수 = 이 값 × 이 값 (2026-12-09 `임시`)")] int forkliftGrid = 2;
        [SerializeField, Min(0.1f), Tooltip("지게차 팔레트 위 상자 간격 (m, 분류 팔레트와 같은 0.6 `임시`)")] float forkliftSpacing = 0.6f;
        [SerializeField, Tooltip("퇴사할 때 깜빡이는 색")] Color angryColor = new(0.9f, 0.1f, 0.1f);

        float speed;        // 이동 속도 (m/s, 스탯)
        int crowdId = -1;   // A* 이동 번호 (StaffNav). −1 = 아직 격자 없음
        bool pathFailed;    // A*: 마지막 길찾기 실패
        Vector3 destination; // 마지막으로 가라고 한 곳 (두 방식 공용)
        Interactor interactor;
        CarryStack stack;
        StaffRules rules;
        MaterialPropertyBlock block;

        CargoZone zone;
        InteractionZone scanStation; // 하차 알바가 서서 스캔하는 자리 (IScanStation — 스캔 팔레트 · 벨트 스캔 구역, zone 대신)
        bool hasStand;
        Vector3 standLocal; // 서는 위치 (대상 존 로컬 — 모듈이 옮겨져도 같이 따라간다)
        CargoZone pickZone; // 마지막으로 집은 존 — 나르는 동안에도 그 존의 담당으로 센다 (CountSameRoleAt, M50-7)
        CargoZone waitZone; // 옆에서 기다리는 작업 구역 (hasWait일 때만 유효, M50-8)
        CargoZone unreachableWait; // 길이 없던 대기 구역 — 다음 고르기에서 뺀다
        bool hasWait;
        Vector3 waitPoint; // 대기 위치 (월드)
        bool dropping;
        bool scanning; // 하차 알바가 하차 칸 공간을 스캔하러 감 · 스캔 중 (GDD 7.2a)
        bool repairing; // 터진 파레트 · 선반 고치러 감 · 고치는 중 (zone = 그 둘레 존, 2026-12-10)
        int pickBudget = -1; // 보관 알바: 이번에 집을 최대 수 = 출발할 때 스캔돼 있던 상자 (GDD 7.2a). -1 = 제한 없음
        bool parking;
        bool leaving;
        bool repathPending; // 모듈 재배치 알림을 받았고 팝 연출이 끝나기를 기다리는 중
        // 지금 잡고 있는 예약 (2026-11-26: 람다 대신 필드 — StillValid가 판단마다 풀고 다시 잡아 클로저 · Dictionary가 쌓였다)
        enum Reservation { None, Truck, ShelfSpace, Demand }
        Reservation reserved;
        InboundTruck reservedTruck;
        SharedStorage reservedStorage; // 분류: 상자를 예약한 더미 (reservedPlan = 선반 빈자리 = 그 더미 상자, 품목별)
        ItemDefinition reservedItem;
        int reservedCount;
        readonly Dictionary<ItemDefinition, int> reservedPlan = new(); // 선반 빈자리 예약 (품목별)
        static readonly Dictionary<ItemDefinition, int> ScratchPlan = new(); // PickBudget 계산용 (메인 스레드 · 재진입 없음)
        float thinkTimer;
        float parkRetryAt; // 대기 위치 찾기 실패 뒤 다시 찾는 시각 (Park)
        float workTime;
        float idleTime;
        int lastCount;

        public StaffRole Role { get; private set; }
        public bool Costume { get; private set; }
        public StaffStats Stats { get; private set; }
        public Phase State { get; private set; }
        public CarryStack Stack => stack;

        /// <summary>지금 가고 있거나 일하는 존 (재포장 테이블 포함). 없으면 null.</summary>
        public InteractionZone TargetZone => scanStation != null ? scanStation : zone;

        /// <summary>고용 순서 번호 (배치 탭 이름 `알바 N`).</summary>
        public int Number { get; internal set; }
        public string DisplayName => $"알바 {Number}";

        /// <summary>해고됨: 명단에서 빠졌고, 들고 있던 화물을 배달한 뒤 생성 지점으로 걸어가 사라진다.</summary>
        public bool Fired { get; private set; }

        /// <summary>이번 파트에 낼 시급 비율. 고용한 파트는 고용 때 남은 시간 비율, 파트가 끝나면 1.</summary>
        public float PartShare { get; internal set; } = 1f;

        /// <summary>오늘 일했으면 1, 아니면 0 (M50-3 — 알바 1명 = 파트 1개, 일급 하루 1번. 옛: 근무한 파트 수). 알바비 = 일급 × 이 값, 영수증 뒤 0.</summary>
        public float DayShare { get; internal set; }

        /// <summary>오늘 이미 일했다 (출근한 적 있음).</summary>
        public bool WorkedToday => DayShare > 0f;

        /// <summary>오늘 이미 일한 뒤 남은 파트 칸에 놓임 → 내일부터 출근 (M50-3). 영수증 뒤 꺼짐.</summary>
        public bool StartsTomorrow { get; internal set; }

        // 스트레스 · 휴게 (M27)
        float stress;
        float blockedSince = -1f; // 쓰레기 가득으로 못 쉬기 시작한 시각 (M50-10, −1 = 아님)
        Transform snackPoint; // 들를 간식 자리 (없으면 간식 없이 쉼, M44-4)
        float snackRelief;  // 꺼낸 간식을 먹으면 바로 줄어드는 양 (M50-8)
        RestArea restArea;
        Transform restSeat; // 잡은 휴게실 자리 (M31-2: 자리 = 오브젝트의 점). 빈 의자가 없어 서서 쉬면 null
        RestSeat restSofa;  // 그 자리의 소파 (단계 배율, M50-8)
        bool hasSeat;       // 의자를 잡았다 (의자가 치워지면 다시 찾음)
        Vector3 restSpot;   // 쉬는 자리 = 의자 점 또는 방 안 바닥 (2026-12-11 사용자)
        bool goingToRest; // 자리로 가는 중
        bool queueing;    // 자리가 없어 휴게실 앞에서 기다리는 중

        /// <summary>스트레스 (M50-7). 한 번 옮기기 · 분류 n개 · 지게차 한 번마다 오르고(휴게실이 있을 때만), 휴게실에서 준다. 출근하면 0.</summary>
        public float Stress => stress;

        /// <summary>스트레스 최대치 = 스탯 (옛 저장 0이면 100).</summary>
        public float StressMax => database.Staff.GetStressMax(Stats.stressMax); // 단계 1 ~ 5 → 60 ~ 100 (M46-9)

        /// <summary>가득 차서 쉬어야 한다.</summary>
        public bool NeedsRest => stress >= StressMax;

        int sortedBoxes; // 분류한 상자 수 (n개마다 +1, M50-7)

        /// <summary>스트레스를 올린다 (M50-7: 옮기기 · 분류 · 지게차 일에서만 — 기다리기 · 걷기 0). 휴게실이 없으면 오르지 않는다.</summary>
        void AddStress(float amount)
        {
            if (Fired || rules == null || amount <= 0f || !RestArea.AnyOpen(restAreas, restSeats)) return;
            stress = Mathf.Min(StressMax, stress + amount);
        }

        /// <summary>분류(스캔) 자리가 상자를 끝냈다 (`Interactor.Worked`). 분류 중일 때만 센다.</summary>
        void OnWorked(int boxes)
        {
            if (!scanning || rules == null) return;
            sortedBoxes += boxes;
            var per = Mathf.Max(1, rules.SortsPerStress);
            AddStress(sortedBoxes / per * rules.StressPerSort);
            sortedBoxes %= per;
        }

        /// <summary>밀린 일급 (M50-11): 정산 때 못 받은 `밀린 + 오늘` 전부. 다음 정산에서 먼저 낸다. 옛 미납 스트레스(M44-2)는 삭제.</summary>
        public int UnpaidWage { get; internal set; }

        /// <summary>일급을 못 받은 날 수 (연속, 다 받으면 0). 출근 때 1일 = 확률, `UnpaidRunawayDays`일 = 도망.</summary>
        public int UnpaidDays { get; internal set; }

        /// <summary>출근할 때 밀린 일급으로 도망가는가 (M50-11). 부르는 쪽이 `Quit`.</summary>
        internal bool RollUnpaidRunaway()
            => UnpaidDays > 0 && rules != null && (UnpaidDays >= rules.UnpaidRunawayDays || Random.value < rules.UnpaidRunawayChance);

        /// <summary>
        /// 파트별 직무 (M37, 사용자 2026-12-03): [0] 오전 · [1] 오후 · [2] 새벽. null = 그 파트엔 일 안 함(퇴근).
        /// 셋 다 null = 보관함(대기실, 인사실 근처에서 대기). 지금 직무(`Role`)는 StaffService가 파트가 바뀔 때 이 칸에서 정한다.
        /// </summary>
        readonly StaffRole?[] partRoles = { null, null, null };

        /// <summary>그 파트(1~3)의 직무. 파트 0(사무실 전)이면 첫 칸의 직무.</summary>
        public StaffRole? GetRoleForPart(int part)
        {
            if (part >= 1 && part <= partRoles.Length) return partRoles[part - 1];
            foreach (var r in partRoles) if (r != null) return r;
            return null;
        }

        internal void SetRoleForPart(int part, StaffRole? role)
        {
            if (part < 1 || part > partRoles.Length) return;
            partRoles[part - 1] = role == StaffRole.Idle ? null : role;
            if (!CanHoldKey(partRoles[part - 1])) SetKeyForPart(part, false); // 하차 · 분류 · 대기로 옮기면 열쇠 반납 (M50-1)
        }

        // ── 지게차 열쇠 (M50-1, 알바 기획서 v1.7 4.4): 보관 · 상차 알바에게만, 직무는 그대로. 비트 0 오전 · 1 오후 · 2 새벽 ──
        int keyParts;

        /// <summary>열쇠를 받을 수 있는 직무 = 보관(Sort) · 상차(Pick).</summary>
        public static bool CanHoldKey(StaffRole? role) => role is StaffRole.Sort or StaffRole.Pick;

        /// <summary>그 파트(1~3)에 열쇠를 가졌는가. 파트 0(사무실 전)은 어느 파트든.</summary>
        public bool HasKeyForPart(int part) => part >= 1 && part <= partRoles.Length ? (keyParts & (1 << (part - 1))) != 0 : keyParts != 0;

        internal void SetKeyForPart(int part, bool on)
        {
            if (part < 1 || part > partRoles.Length) return;
            if (on && !CanHoldKey(partRoles[part - 1])) return;
            var bit = 1 << (part - 1);
            keyParts = on ? keyParts | bit : keyParts & ~bit;
        }

        /// <summary>지금 열쇠를 가졌다 (지금 직무가 보관 · 상차이고 지금 파트 열쇠).</summary>
        public bool HasKey => CanHoldKey(Role) && HasKeyForPart(partService != null ? partService.Part.CurrentValue : 0);

        /// <summary>세이브용 열쇠 비트.</summary>
        internal int KeyParts => keyParts;

        /// <summary>열쇠를 주거나 거둔 뒤: 하던 일을 풀고 다시 판단 (지게차 구역으로 타러 · 세우러).</summary>
        internal void KeyChanged()
        {
            pickZone = null;
            if (leaving || State == Phase.Resting) return;
            Abort();
            thinkTimer = 0f;
        }

        /// <summary>어느 파트에도 직무가 없다 = 보관함(대기실).</summary>
        public bool InReserve => partRoles[0] == null && partRoles[1] == null && partRoles[2] == null;

        /// <summary>그 파트에 근무하는가. 파트 0(사무실 전)은 모두 근무.</summary>
        public bool WorksPart(int part) => part <= 0 || GetRoleForPart(part) != null;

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
                blockedSince = -1f; // 파트가 끝나 퇴근하면 못 쉰 시간 0 (M50-10)
                if (!gameObject.activeSelf) return;
                if (!dropping || State is not (Phase.Moving or Phase.Working)) Abort(); // 배달 중이면 끝내고 퇴근
                return;
            }
            leaving = false;
            stress = 0f; // 출근하면 0 (M50-7)
            blockedSince = -1f; // 못 쉰 시간도 0 (M50-10)
            sortedBoxes = 0;
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
                FacilityPop.Play(transform, database.Logistics.FacilityPopDuration);
            }
            Abort();
        }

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
        Vector3 OccupiedPosition
        {
            get
            {
                var target = TargetZone;
                if (hasStand && target != null) return target.transform.TransformPoint(standLocal);
                if (hasWait && (State == Phase.Parked || parking)) return waitPoint;
                return transform.position;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            PathRequests = NoPathCount = 0;
            thinkFrame = budgetFrame = -1;
            budgetUsed = 0;
            ThinkQueue.Clear();
            thinksThisFrame = maxThinksPerFrame = 0;
            ThinkScale = 1f;
            zoneListVersion = -1;
        }

        // 성능 측정용 (PerformanceHUD가 읽는다): 길 요청 수 · 길 없음 수 — A* 전환 비교 기준 (2026-11-23)
        public static int PathRequests { get; private set; }
        public static int NoPathCount { get; private set; }

        // 성능 측정용 (PerformanceHUD, 2026-11-26): 한 프레임에 Think가 몇 번 몰렸나 — HUD가 읽고 0으로 되돌린다
        static int thinkFrame = -1;
        static int budgetFrame = -1;
        static int budgetUsed;
        static int thinksThisFrame;
        static int maxThinksPerFrame;

        /// <summary>HUD 측정 구간 동안 한 프레임 Think 최대 수를 돌려주고 0으로 되돌린다.</summary>
        public static int TakeMaxThinksPerFrame()
        {
            var max = maxThinksPerFrame;
            maxThinksPerFrame = 0;
            return max;
        }

        /// <summary>판단 간격 배수 (DEBUG `Think x4`, 2026-11-26 성능 A/B). 1 = 설정 그대로.</summary>
        public static float ThinkScale { get; set; } = 1f;

        float ThinkInterval => rules.ThinkInterval * ThinkScale;

        /// <summary>HUD 측정용: 할 일이 없어 대기 위치로 가는 중.</summary>
        internal bool Parking => parking;

        internal int CrowdId => crowdId;
        bool OnNav => crowdId >= 0;

        bool SetPath(Vector3 point)
        {
            PathRequests++;
            destination = point;
            if (!OnNav && StaffNav.Ensure(siteGrid) is { } nav) crowdId = nav.Register(transform, speed); // 켜질 때 격자가 아직 없었으면 (열린 칸 없음) 지금 등록
            if (!OnNav) return pathFailed = false; // 격자가 아직 없음 — 다음 판단 때 다시
            pathFailed = !StaffNav.Shared.SetPath(crowdId, point, speed);
            return !pathFailed;
        }

        void StopPath()
        {
            if (OnNav) StaffNav.Shared.Stop(crowdId);
        }

        void PauseMove(bool paused)
        {
            if (OnNav) StaffNav.Shared.Pause(crowdId, paused);
        }

        /// <summary>순간 이동 (벨트 설치에 밀려남, BeltPlacer). 가던 중이면 새 자리에서 같은 목적지로 다시 길을 찾는다.</summary>
        public void Warp(Vector3 position)
        {
            if (!OnNav)
            {
                transform.position = position;
                return;
            }
            StaffNav.Shared.Warp(crowdId, position);
            if (State == Phase.Moving) SetPath(destination);
        }

        /// <summary>재배치로 갇혀 밖으로 꺼냄 (StaffNav.RescueTrapped): 옮긴 뒤 지금 할 일(작업 · 대기 · 주차)로 다시 길을 찾는다.</summary>
        internal void Rescue(Vector3 position)
        {
            Warp(position);
            repathPending = true;
        }

        /// <summary>A* 격자를 다시 구운 뒤 (StaffNav): 같은 목적지로 길을 다시 찾는다.</summary>
        internal void RefreshPath()
        {
            if (State == Phase.Moving) SetPath(destination);
        }

        void Awake()
        {
            interactor = GetComponent<Interactor>();
            stack = GetComponent<CarryStack>();
            interactor.RestrictToTarget = true; // 목표 존에서만 상호작용
            interactor.OwnReservation = OwnReserved;
            interactor.AllowScan = false; // 하차 알바가 스캔하러 갔을 때만 켠다 (GDD 7.2a)
            interactor.Worked += OnWorked; // 분류 스트레스 (M50-7)
            StressGauge.Attach(this);
            // 역할 원판은 DecalBatch가 모든 알바 것을 메시 하나로 그린다 (최적화 2차 D3) — 원판 렌더러는 자리 표시로만
            ring = body != null ? Visuals.DecalBatch.AddRing(body.transform) : null;
            if (ring != null) body.enabled = false;
        }

        Visuals.DecalBatch.Decal ring;

        void OnEnable()
        {
            registration.Enable(this);
            var nav = StaffNav.Ensure(siteGrid); // 첫 알바가 부지 A* 격자를 굽는다
            if (nav != null) crowdId = nav.Register(transform, speed);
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
            PauseMove(true);
            var roleColor = rules.GetRoleColor(Role);
            var bodyTransform = models != null && models.Length > 0 ? models[0].transform.parent : body.transform; // 모델이면 모델째 뛴다
            DOTween.Sequence()
                .Append(DOVirtual.Float(0f, 1f, 0.9f, t => SetColor(Color.Lerp(roleColor, angryColor, Mathf.PingPong(t * 6f, 1f)))))
                .Join(bodyTransform.DOLocalJump(bodyTransform.localPosition, 0.5f, 2, 0.9f))
                .OnComplete(() =>
                {
                    SetColor(roleColor);
                    PauseMove(false);
                })
                .SetLink(gameObject);
        }

        /// <param name="costume">true면 models[1..] 중 무작위 코스튬, 아니면 models[0] 물류 유니폼 (GDD 11.1).</param>
        public void Setup(StaffRole role, StaffStats stats, bool costume)
        {
            if (models != null && models.Length > 0)
            {
                var pick = costume && models.Length > 1 ? Random.Range(1, models.Length) : 0;
                for (var i = 0; i < models.Length; i++) models[i].SetActive(i == pick);
                Costume = pick > 0;
                Visuals.SkinnedCombine.Combine(models[pick]); // 스킨 메시 6개 → 재질별 하나 (드로 절반, 2026-11-27)
            }
            rules = database.Staff;
            Stats = stats;
            interactor.Accuracy = rules.GetAccuracy(stats.accuracy); // 스캔 오분류 (M25-1). 단계 1 ~ 5 → 80 ~ 100% (M46-9)
            speed = rules.GetMoveSpeed(stats.moveSpeed);
            interactor.Configure(rules.PickInterval, rules.InteractionDelay);
            thinkTimer = Random.value * ThinkInterval; // 같은 프레임에 고용한 알바가 매번 같은 프레임에 판단하지 않게 (100명 = 90ms 끊김, 2026-11-25)
            for (var p = 1; p <= partRoles.Length; p++) SetRoleForPart(p, role); // 대기(Idle)면 셋 다 비어 보관함 (M37)
            SetRole(role);
        }

        /// <summary>직무를 정한다 (고용 때 · 끌어다 놓기로 다시 배치 — M24-5, 엑셀 '배치').</summary>
        void SetRole(StaffRole role)
        {
            Role = role;
            SetColor(rules.GetRoleColor(role));
            ApplyRide();
        }

        // ── 지게차 열쇠 (2026-12-10 사용자, 기획 `알바 규칙 1210` · GDD 18장 98) ──
        // 열쇠(HasKey, M50-1 — 옛 지게차 직무) = 그 파트 열쇠. 타고 있는지(riding)는 따로: 열쇠를 받으면 지게차 구역까지 걸어가 타고,
        // 열쇠를 잃거나(다른 직무 · 빼기) 쉬러 · 퇴근 · 해고면 든 상자를 배달한 뒤 구역에 세우고 내린다.
        bool riding;
        bool toYard; // 지게차 구역으로 가는 중 (타러 · 세우러)

        /// <summary>지게차를 타고 있다 (ForkliftYard가 서 있는 지게차 수를 셀 때).</summary>
        public bool Riding => riding;

        /// <summary>지금 지게차를 탄 알바 수.</summary>
        public static int CountRiding(Core.Registry<StaffWorker> all) // R3-1: 목록을 인자로
        {
            var n = 0;
            foreach (var worker in all ?? None) if (worker.riding) n++;
            return n;
        }

        /// <summary>탄 모습 · 적재량 · 상자 자리 · 그림자를 riding에 맞춘다.</summary>
        void ApplyRide()
        {
            stack.SetCapacity(rules.GetCarry(riding ? StaffRole.Forklift : StaffRole.Idle, Stats.carry)); // 지게차 = 힘 적재량 × 4 (2026-12-09 `임시`) — 열쇠만 있고 안 탔으면 맨손
            interactor.Forklift = riding;
            if (forklift != null) forklift.SetActive(riding);
            if (riding && forkliftAnchor != null) stack.UseAnchor(forkliftAnchor, forkliftGrid, forkliftSpacing);
            else stack.UseAnchor(null); // 지게차에서 내리면 머리 위로
            if (TryGetComponent<Characters.CharacterAnimator>(out var animator)) animator.UseRiding = riding; // riding 애니
            Visuals.BlobShadow.Attach(gameObject, riding ? ForkliftYard.ShadowSize : 1.1f); // 메인 라이트 그림자 대신 (2026-11-26)
        }

        /// <summary>지게차 구역으로 간다: 타고 있으면 빈 주차 자리에 세우러, 아니면 서 있는 지게차를 타러. 구역이 없으면 그 자리에서 바로.</summary>
        void GoYard()
        {
            ReleaseAll();
            if (!forkliftYards.TryGetSpot(!riding, transform.position, out var spot) || !SetPath(spot.position))
            {
                ArriveYard();
                return;
            }
            toYard = true;
            State = Phase.Moving;
        }

        void ArriveYard()
        {
            toYard = false;
            StopPath();
            State = Phase.Idle;
            ScatterNextThink();
            if (riding)
            {
                riding = false; // 세움 — 구역에 지게차가 하나 더 선다
                ApplyRide();
                return;
            }
            if (forkliftYards.FreeCount <= 0) // 옛 운전자가 아직 세우러 오는 중 — 구역 앞에서 기다린다 (Q12)
            {
                waitingAtYard = true; // 말풍선은 구역 앞에 선 뒤부터 (2026-12-10 사용자)
                Hold();
                IdleBackoff();
                return;
            }
            var spot = forkliftYards.ClaimForBoard(transform.position); // 가장 가까이 서 있는 지게차 (2026-12-10 사용자 — 옛: 늘 마지막 자리)
            if (spot != null)
            {
                Warp(spot.position);
                transform.rotation = spot.rotation;
            }
            riding = true;
            ApplyRide();
        }

        ForkliftWaitBubble waitBubble;
        bool waitingAtYard; // 구역에 와서 빈 지게차를 기다리는 중 (ArriveYard가 켬, 기다릴 일이 없어지면 끔)

        /// <summary>지게차 대기 말풍선 (Q12): 열쇠가 있고 안 탔는데 구역에 서 있는 지게차가 없어 구역 앞에서 기다릴 때 (쉬러 · 퇴근 · 끌기 중은 빼고).</summary>
        void UpdateWaitBubble()
        {
            var wait = !riding && !Dragged && HasKey && !Fired && !OffDuty && !WantsRest && State != Phase.Resting
                       && forkliftYards.Open && forkliftYards.FreeCount <= 0;
            if (!wait) waitingAtYard = false;
            wait &= waitingAtYard;
            if (wait && waitBubble == null && gameManager != null) waitBubble = ForkliftWaitBubble.Create(transform, database.Logistics);
            if (waitBubble != null) waitBubble.Show(wait);
        }

        /// <summary>지게차에 대해 할 일: 열쇠가 있는데 안 탔으면 타러, 탔는데 열쇠가 없거나 쉬러 · 퇴근 · 해고면 세우러 (빈손일 때만).</summary>
        bool NeedsYard() => stack.Count.CurrentValue == 0
            && (riding ? !HasKey || Fired || OffDuty || WantsRest
                       : HasKey && !Fired && !OffDuty && !WantsRest);

        /// <summary>쉬러 갈 차례 (가득 참). M50-10: 못 쉬어도 일하러 돌아가지 않고 휴게실 앞에서 기다린다.</summary>
        bool WantsRest => NeedsRest;

        /// <summary>휴게실을 못 써(쓰레기 가득) 도망가기까지 남은 초 (M50-10). 아니면 −1.</summary>
        public float RunawayRemaining => blockedSince < 0f || rules == null ? -1f : Mathf.Max(0f, rules.RestRunawaySeconds - (Time.time - blockedSince));

        /// <summary>
        /// 해고 (GDD 11.3). 바로 명단에서 빠진다 (빈자리는 다시 고용 가능).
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
            if (!dropping || State is not (Phase.Moving or Phase.Working)) Abort();
        }

        void Start()
        {
            if (siteGrid != null) siteGrid.OnMoved.Subscribe(_ => Repath()).AddTo(this);
        }

        /// <summary>모듈 재배치 알림 (GDD 4.4). 옮긴 모듈은 팝 연출(크기 0 → 1) 중이라 바로 계산하지 않고, 연출이 끝난 뒤 판단 때 <see cref="ApplyRepath"/>.</summary>
        void Repath()
        {
            if (rules == null || leaving) return;
            repathPending = true;
        }

        /// <summary>존이 제자리 크기(1)인가. 해금 · 재배치 팝 연출 중(크기 0 → 1)인 존은 위치 계산이 틀어지므로 쓰지 않는다.</summary>
        static bool IsSettled(InteractionZone target) => Mathf.Abs(target.transform.lossyScale.x - 1f) < 0.01f;

        /// <summary>
        /// 모듈 재배치 (GDD 4.4): 서는 위치는 대상 존 로컬로 들고 있어 존과 같이 옮겨진다 — 1m 넘게 옮겨갔으면 새 자리로 다시 간다.
        /// 대기 중이면 대기 위치를 다시 고른다 (옮겨진 모듈이 대기 자리를 덮었을 수 있음).
        /// </summary>
        void ApplyRepath()
        {
            var reference = TargetZone != null ? TargetZone : waitZone;
            if (reference != null && reference.isActiveAndEnabled && !IsSettled(reference)) return; // 팝 연출이 끝난 뒤에
            repathPending = false;
            if (leaving || !OnNav) return;
            if (toYard)
            {
                GoYard(); // 지게차 구역이 옮겨졌을 수 있다
                return;
            }
            if (State == Phase.Parked || (State == Phase.Moving && parking))
            {
                Park();
                return;
            }
            var target = TargetZone;
            if (target == null || !hasStand) return;
            var stand = target.transform.TransformPoint(standLocal);
            switch (State)
            {
                case Phase.Moving when (destination - stand).sqrMagnitude > 1f:
                    SetPath(stand);
                    break;
                case Phase.Working when (transform.position - stand).sqrMagnitude > 1f:
                    interactor.Target = null;
                    State = Phase.Moving;
                    SetPath(stand);
                    break;
            }
        }

        void OnDisable()
        {
            riding = false; // 꺼지면 지게차는 구역으로 (모습은 다시 켜진 뒤 Update에서 맞춘다 — 꺼지는 중엔 자식을 못 건드림)
            if (OnNav && StaffNav.Shared != null) StaffNav.Shared.Release(crowdId);
            crowdId = -1;
            ReleaseAll();
            registration.Disable(this);
            thinkQueued = thinkTurn = false;
            if (staffService != null && !OffDuty) staffService.Remove(this); // 퇴근해 꺼진 알바는 명단에 남는다 (M26-2)
        }

        /// <summary>
        /// 세이브 불러오기 (M31-9, 2026-12-15 칸 하나로): 파트 칸(1 ~ 3, 0 = 대기 명단) · 직무 · 열쇠 · 오늘 일함 · 스트레스를 넣는다. 지금 파트 출근 · 퇴근은 StaffService.ApplyPart가.
        /// </summary>
        internal void RestoreState(int part, StaffRole role, bool key, bool workedToday, float savedStress, int unpaidWage, int unpaidDays)
        {
            for (var p = 1; p <= partRoles.Length; p++) SetRoleForPart(p, p == part ? role : null);
            SetKeyForPart(part, key);
            DayShare = workedToday ? 1f : 0f;
            stress = Mathf.Clamp(savedStress, 0f, StressMax);
            UnpaidWage = Mathf.Max(0, unpaidWage);
            UnpaidDays = Mathf.Max(0, unpaidDays);
        }

        /// <summary>세이브용 파트 칸 (1 ~ 3, 0 = 대기 명단). 알바 1명 = 칸 1개 (M50-3).</summary>
        internal int SavePart()
        {
            for (var p = 1; p <= partRoles.Length; p++) if (partRoles[p - 1] != null) return p;
            return 0;
        }

        /// <summary>오브젝트 배치를 [적용]한 뒤 (M31-5): 하던 일(예약 · 목표 존)을 풀고 바로 다시 판단한다. 쉬는 중 · 퇴근 중이면 그대로.</summary>
        public void Replan()
        {
            if (leaving || Dragged || State == Phase.Resting) return;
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
            if (leaving || State == Phase.Resting) return;
            Abort();
            thinkTimer = 0f;
        }

        /// <summary>플레이어가 끌고 있는 중 (M24-5, StaffDragger — 2026-12-02 되살림). 판단 · 이동을 멈춘다.</summary>
        public bool Dragged { get; private set; }

        /// <summary>끌기 시작: 하던 일을 멈춘다 (예약 풀기). 손에 든 화물은 그대로.</summary>
        public void BeginDrag()
        {
            if (leaving) return;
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

        void Update()
        {
            if (!riding && forklift != null && forklift.activeSelf && rules != null) ApplyRide(); // 탄 채 꺼졌다 켜짐 → 내린 모습으로
            UpdateWaitBubble();
            var deltaTime = Time.deltaTime;
            if (rules == null || deltaTime <= 0f || Dragged) return;

            thinkTimer -= deltaTime;
            var think = thinkTimer <= 0f && !leaving; // 퇴근 중엔 길만 따라간다 — 판단 예산을 일하는 알바 몫으로 (최적화 2차 4.5)
            // 위상 유지: 긴 프레임(0.25초+) 한 번에 전원이 0 아래로 → '= 간격'이면 모두 같은 프레임에 판단하게 굳는다 (100명 = 80ms 끊김, 2026-11-25)
            if (think) thinkTimer = ThinkInterval - Mathf.Repeat(-thinkTimer, ThinkInterval);
            if (think && !TakeThinkBudget())
            {
                thinkTimer = 0f; // 다음 프레임에 다시 (차례 큐에서 기다림)
                think = false;
            }
            if (think && repathPending) ApplyRepath();

            switch (State)
            {
                case Phase.Moving when goingToRest:
                    if (Arrived()) StartResting();
                    break;
                case Phase.Moving when toYard:
                    if (pathFailed || !OnNav || StaffNav.Shared.Remaining(crowdId) <= ArriveDistance)
                        ArriveYard();
                    break;
                case Phase.Moving when queueing:
                    if (think) Think(); // 자리가 났나
                    if (State == Phase.Moving && queueing && Arrived()) State = Phase.Waiting;
                    break;
                case Phase.Resting:
                    TickRest(deltaTime);
                    break;
                case Phase.Moving when leaving:
                    // 출구까지 길이 없거나(벽에 갇힘) 너무 오래 걸리면 그 자리에서 사라진다 — 길 없음 → Hold → 다시 Leave를 끝없이 돌았다 (2026-12-02)
                    var giveUp = pathFailed || !OnNav || Time.time - leaveStartedAt > LeaveGiveUp;
                    if (!giveUp && !Arrived()) break;
                    if (Fired) Destroy(gameObject);
                    else
                    {
                        leaving = false; // 퇴근 (M26-2): 다음 근무 파트까지 꺼 둔다
                        State = Phase.Idle;
                        gameObject.SetActive(false);
                    }
                    break;
                case Phase.Moving when parking:
                    if (think) Think(); // 기다리러 가는 중에도 일이 생기면 바로 간다
                    if (State == Phase.Moving && parking && Arrived())
                    {
                        // 길이 중간에 끊겨(부분 경로) 대기 위치에 못 갔어도 존을 막지 않는 곳이면 거기서 기다린다 —
                        // 예전엔 멈췄다가 다시 골라 또 걸어가서, 할 일 없는 알바가 돌아다니는 것처럼 보였다 (2026-11-26)
                        var fellShort = FlatDistance(transform.position, waitPoint) > rules.WaitSpacing;
                        if (fellShort && NearAnyZone(interactionZones, transform.position))
                        {
                            Hold();
                            parkRetryAt = Time.time + ParkRetryDelay; // 바로 다시 고르지 않는다
                        }
                        else
                        {
                            if (fellShort) waitPoint = transform.position;
                            parking = false;
                            State = Phase.Parked;
                        }
                    }
                    break;
                case Phase.Moving:
                    if (think && !StillValid()) // 가는 중에 대상이 사라지면 예약을 풀고 다시 고른다 (GDD 11.4)
                    {
                        Abort();
                        Think();
                    }
                    else if (Arrived()) BeginWork();
                    break;
                case Phase.Working:
                    TickWork(deltaTime);
                    break;
                default:
                    if (think) Think();
                    break;
            }
        }

        void Think()
        {
            if (thinkFrame != Time.frameCount)
            {
                thinkFrame = Time.frameCount;
                thinksThisFrame = 0;
            }
            maxThinksPerFrame = Mathf.Max(maxThinksPerFrame, ++thinksThisFrame);

            if (NeedsYard()) // 지게차 타러 · 세우러 (열쇠, 2026-12-10)
            {
                GoYard();
                return;
            }
            if ((Fired || OffDuty) && stack.Count.CurrentValue == 0)
            {
                Leave();
                return;
            }
            if (!NeedsRest) blockedSince = -1f; // 못 쉰 시간은 쉬어야 할 때만 (M50-10)
            if (NeedsRest && stack.Count.CurrentValue == 0) // 배달을 끝낸 뒤 휴게실로 (M27-2)
            {
                GoRest();
                return;
            }
            if (stack.Count.CurrentValue > 0)
            {
                // 배달할 곳이 없으면 그 자리에서 기다린다
                if (Find(drop: true, out var dropZone))
                {
                    strandedSince = -1f;
                    Go(dropZone, drop: true);
                }
                else if ((Fired || OffDuty) && Stranded())
                {
                    // 퇴근 · 해고인데 받아 줄 곳이 없으면 버리고 간다 — 기다리기만 해서 퇴근을 못 했다 (2026-12-02)
                    Cargo cargo;
                    while ((cargo = stack.TakeTopMatching(_ => true)) != null) cargo.Release();
                    Leave();
                }
                else
                {
                    Hold();
                    IdleBackoff();
                }
                return;
            }

            if (TryRepair()) return; // 고장 난 보관함은 아무 직무나 한 명이 고친다 (2026-12-10)
            if (Role == StaffRole.Scan && TryScan()) return; // 분류는 분류 알바 (M24-4, 엑셀 — 옛: 하차 알바)

            if (Find(drop: false, out var pickZone))
            {
                Go(pickZone, drop: false);
                return;
            }
            if (State == Phase.Parked || (State == Phase.Moving && parking))
            {
                IdleBackoff(); // 이미 기다리는 중 — 일이 없으니 판단을 늦춘다
                return;
            }
            Park();
        }

        float strandedSince = -1f;

        /// <summary>배달할 곳을 못 찾은 지 `StrandedGiveUp`초가 지났나 (퇴근 · 해고 알바만 씀).</summary>
        bool Stranded()
        {
            if (strandedSince < 0f) strandedSince = Time.time;
            return Time.time - strandedSince >= StrandedGiveUp;
        }

        const float StrandedGiveUp = 5f; // `임시`

        /// <summary>할 일이 없을 때 다음 판단을 `idleThinkMultiplier`배 뒤로 (2026-11-26). 대기 알바가 0.25초마다 존 전체를 훑던 것.</summary>
        void IdleBackoff() => thinkTimer = ThinkInterval * rules.IdleThinkMultiplier * (0.75f + 0.5f * Random.value); // 흩어서 위상이 묶이지 않게

        /// <summary>
        /// 이번 프레임 판단 예산 (`maxThinksPerFrame`). 쓰면 true. 못 쓰면 차례 큐에 서고, 다음 프레임 예산은 먼저 선 알바부터 —
        /// 옛: Update 순서가 앞인 알바가 늘 먼저 써서 100명 · 20FPS 아래면 뒤쪽 알바(상차)가 영영 판단을 못 했다 (2026-12-14).
        /// </summary>
        bool TakeThinkBudget()
        {
            var frame = Time.frameCount;
            if (budgetFrame != frame)
            {
                budgetFrame = frame;
                budgetUsed = 0;
                while (budgetUsed < rules.MaxThinksPerFrame && ThinkQueue.Count > 0)
                {
                    var next = ThinkQueue.Dequeue();
                    if (next == null || !next.thinkQueued) continue; // 꺼지거나 사라진 알바
                    next.thinkQueued = false;
                    next.thinkTurn = true;
                    budgetUsed++;
                }
            }
            if (thinkTurn)
            {
                thinkTurn = false;
                return true;
            }
            if (thinkQueued) return false;
            if (budgetUsed < rules.MaxThinksPerFrame)
            {
                budgetUsed++;
                return true;
            }
            thinkQueued = true;
            ThinkQueue.Enqueue(this);
            return false;
        }

        static readonly Queue<StaffWorker> ThinkQueue = new();
        bool thinkQueued; // 차례 큐에 서 있음
        bool thinkTurn; // 이번 프레임 차례를 받음

        /// <summary>
        /// 갈 존 고르기 (2026-11-19). drop = 들고 있는 화물을 받는 존, 아니면 할 일이 있는 역할 존.
        /// 점수 = 가장 가까운 서는 위치 후보까지 거리 + 그 존을 맡은 같은 직무 수 × 몰림 벌점. 동시 인원 상한은 없다.
        /// 집을 때 벌점(`WorkCrowdPenalty`)은 내려놓을 때(`CrowdPenalty`)보다 크다 — 먼 일감도 비지 않게 (M50-7).
        /// </summary>
        bool Find(bool drop, out CargoZone bestZone)
        {
            bestZone = null;
            var bestScore = float.MaxValue;
            var from = transform.position;

            RefreshZoneLists(interactionZones);
            var candidates = drop ? DropZones : RoleZones[(int)Role];
            for (var i = 0; i < candidates.Count; i++)
            {
                var cargoZone = candidates[i];
                if (!IsSettled(cargoZone)) continue;
                var ok = drop ? cargoZone.CanReceiveAny(interactor)
                    : IsRoleZone(cargoZone) && HasWork(cargoZone);
                if (!ok) continue;

                var score = NearestSlotDistance(cargoZone, from) + CountSameRoleAt(cargoZone, drop) * (drop ? rules.CrowdPenalty : rules.WorkCrowdPenalty);
                if (score >= bestScore) continue;
                bestZone = cargoZone;
                bestScore = score;
            }
            return bestZone != null;
        }

        // 직무별로 볼 존을 미리 나눠 둔다 (2026-11-27). 판단마다 존 전체(TycoonTest 약 190개)를 돌며 직무와 상관없는 존까지 확인하던 것.
        // 종류(타입 · 보관 종류)만으로 나누고, 지금 상태에 따른 조건(랙 품목)은 IsRoleZone이 그대로 본다
        static readonly List<CargoZone> DropZones = new();
        static readonly List<CargoZone>[] RoleZones = { new(), new(), new(), new(), new(), new(), new(), new() }; // StaffRole 값 순서 (3 = 옛 반품 · 5 = 스캔 · 6 = 검수 · 7 = 대기실, 비어 있음 — TryScan · M35-1)
        static int zoneListVersion = -1;

        static void RefreshZoneLists(Core.Registry<InteractionZone> all) // R3-1: 목록을 인자로
        {
            if (zoneListVersion == InteractionZone.ListVersion) return;
            zoneListVersion = InteractionZone.ListVersion;
            DropZones.Clear();
            foreach (var list in RoleZones) list.Clear();
            if (all == null) return; // 컨테이너 없는 씬
            for (var i = 0; i < all.Count; i++)
            {
                if (all[i] is not CargoZone zone || zone.Slots.Length == 0) continue;
                DropZones.Add(zone);
                for (var role = 0; role < RoleZones.Length; role++)
                    if (CouldBeRoleZone((StaffRole)role, zone)) RoleZones[role].Add(zone);
            }
        }

        /// <summary>IsRoleZone의 종류 부분 (상태와 무관). IsRoleZone을 바꾸면 같이 바꾼다.</summary>
        static bool CouldBeRoleZone(StaffRole role, CargoZone zone) => role switch
        {
            StaffRole.Unload => zone is TruckPickupZone || (zone is StorageZone unload && unload.Storage.Kind == StorageKind.Pallet),
            StaffRole.Sort => zone is StorageZone storage && storage.Storage.Kind == StorageKind.Sorted, // 분류대 → 선반만 (2026-12-11)
            StaffRole.Pick => zone is ShelfZone, // 선반 → 트럭 바로 (2026-12-11, 옛 M24-3 중간 공간 삭제)
            _ => false,
        };

        static float NearestSlotDistance(InteractionZone target, Vector3 from)
        {
            var best = float.MaxValue;
            foreach (var slot in target.Slots)
            {
                if (!slot.isActiveAndEnabled) continue;
                best = Mathf.Min(best, FlatDistance(slot.transform.position, from));
            }
            return best < float.MaxValue ? best : FlatDistance(target.transform.position, from);
        }

        /// <summary>그 존에 가고 있거나 일하는 같은 직무 알바 수 (나 빼고). 집을 존이면 거기서 집어 나르는 중인 알바도 센다.</summary>
        int CountSameRoleAt(CargoZone target, bool drop)
        {
            var n = 0;
            foreach (var other in Workers)
            {
                if (other == this || other.Role != Role) continue;
                if (other.TargetZone == target || (!drop && other.pickZone == target && other.stack.Count.CurrentValue > 0)) n++;
            }
            return n;
        }

        bool IsRoleZone(CargoZone candidate) => Role switch
        {
            // 하차 알바 = 하차 칸 미분류 → 분류 테이블, 분류 테이블이 없으면(Lv.1) 하차 칸 → 선반 (2026-12-11, 옛 M45-3 운반 몫)
            StaffRole.Unload => candidate is TruckPickupZone || (candidate is StorageZone unload && unload.Storage.Kind == StorageKind.Pallet),
            StaffRole.Sort => candidate is StorageZone storage && storage.Storage.Kind == StorageKind.Sorted, // 운반 = 분류대 → 선반만 (2026-12-11)
            StaffRole.Pick => candidate is ShelfZone, // 상차 = 선반 → 트럭 바로 (2026-12-11, 옛 M24-3 중간 공간 삭제)
            _ => false,
        };

        /// <summary>
        /// 하차 알바 스캔 (GDD 7.2a): 미분류가 1개 이상(M20-1, 최소 개수 규칙 삭제)이고 아무도 스캔하지 않는
        /// 가장 가까운 하차 칸 공간으로 간다. 한 칸 한 사람 — 다른 하차 알바가 스캔하러 가는 칸은 고르지 않는다.
        /// </summary>
        bool TryScan()
        {
            var best = NearestScanStation(); // 벨트 스캔 구역은 M32-2에서 삭제

            if (best == null) return false;
            ReleaseAll();
            scanStation = best;
            SetStand(best, ChooseStand(best));
            dropping = false;
            scanning = true; // 화물 예약 없음
            SetPath(OccupiedPosition);
            State = Phase.Moving;
            return true;
        }

        /// <summary>
        /// 터진 파레트 · 선반 고치기 (2026-12-10): 아무도 고치지 않고 다른 알바도 가지 않는 가장 가까운 고장의 둘레 존으로.
        /// 도착하면 존이 수리를 시작하고(StorageRepair.Tick), 고쳐지면 다음 일.
        /// </summary>
        bool TryRepair()
        {
            if (brokenStorages.Count == 0) return false;
            CargoZone best = null;
            var bestDistance = float.MaxValue;
            var from = transform.position;
            RefreshZoneLists(interactionZones);
            foreach (var candidate in DropZones)
            {
                if (candidate.Repair is not { IsBroken: true, Repairer: null } repair || !IsSettled(candidate) || RepairTaken(repair)) continue;
                var distance = NearestSlotDistance(candidate, from);
                if (distance >= bestDistance) continue;
                best = candidate;
                bestDistance = distance;
            }
            if (best == null) return false;
            ReleaseAll();
            zone = best;
            repairing = true;
            SetStand(best, ChooseStand(best));
            dropping = false;
            SetPath(OccupiedPosition);
            State = Phase.Moving;
            return true;
        }

        bool RepairTaken(StorageRepair repair)
        {
            foreach (var other in Workers)
            {
                if (other != this && other.repairing && other.zone != null && other.zone.Repair == repair) return true;
            }
            return false;
        }

        InteractionZone NearestScanStation()
        {
            InteractionZone best = null;
            var bestDistance = float.MaxValue;
            var from = transform.position;
            foreach (var candidate in interactionZones)
            {
                if (candidate is not IScanStation station || candidate.Slots.Length == 0 || !IsSettled(candidate)) continue;
                if (!station.StaffScanWanted || !station.HasScanRoom(interactor) || ScanTakersOther(candidate) >= StaffPerSortStation) continue;
                var distance = NearestSlotDistance(candidate, from) + ScanTakersOther(candidate) * rules.WorkCrowdPenalty; // 빈 분류대부터 (M50-7)
                if (distance >= bestDistance) continue;
                best = candidate;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>분류 작업대 1개에 분류 알바 1명 (M54-1, GDD 7.2a — 옛: 같이 스캔 최대 `MaxScanners`). 플레이어는 같이 할 수 있다.</summary>
        const int StaffPerSortStation = 1;

        /// <summary>이 스캔 자리로 가거나 스캔 중인 다른 알바 수 (같이 스캔 최대 인원 확인).</summary>
        int ScanTakersOther(InteractionZone target)
        {
            var n = 0;
            foreach (var other in Workers)
            {
                if (other != this && other.scanning && other.scanStation == target) n++;
            }
            return n;
        }

        // 하차 칸 공간 빈자리 · 선반 빈자리 · 수요는 존 규칙(HasCargoFor)에 이미 들어 있다.
        bool HasWork(CargoZone candidate) => candidate.HasCargoFor(interactor);

        void Go(CargoZone target, bool drop)
        {
            ReleaseAll();
            zone = target;
            SetStand(target, ChooseStand(target));
            dropping = drop;
            if (!drop && target is StorageZone sortZone
                && ((Role == StaffRole.Sort && sortZone.Storage.Kind == StorageKind.Sorted) || (Role == StaffRole.Unload && sortZone.Storage.Kind == StorageKind.Pallet && !SharedStorage.HasSortTable(sharedStorages))))
                pickBudget = PickBudget(sortZone.Storage); // 출발할 때 선반에 갈 상자만 (GDD 7.2a)
            if (!drop) Reserve();

            SetPath(OccupiedPosition);
            State = Phase.Moving;
        }

        /// <summary>보관 알바가 이번에 집을 최대 수: 지금 선반에 갈 스캔된 상자 (적재 수까지).</summary>
        int PickBudget(SharedStorage storage)
        {
            var room = stack.Capacity.CurrentValue - stack.Count.CurrentValue;
            var total = storage.PlanForShelves(room, ScratchPlan);
            return stack.Count.CurrentValue + Mathf.Min(room, total);
        }

        void SetStand(InteractionZone target, Vector3 world)
        {
            standLocal = target.transform.InverseTransformPoint(world);
            hasStand = true;
            hasWait = false;
        }

        /// <summary>
        /// 서는 위치 고르기 (2026-11-19). 부지 안 후보(WorkSlot) 중 다른 알바가 `standSpacing` 안에 가장 적은 곳 (같으면 가까운 곳).
        /// 모두 차 있으면 후보 둘레를 `standSpacing`씩 넓혀 가며 존 안 · 네비메시 위의 빈 곳을 찾는다. 없으면 가장 덜 붐비는 후보 (겹쳐 섬).
        /// 어느 경우든 존 가장자리에서 `zoneEdgeMargin` 안쪽이다.
        /// </summary>
        Vector3 ChooseStand(InteractionZone target)
        {
            var from = transform.position;
            var spacing = rules.StandSpacing;
            var best = ClampInside(target, target.transform.position);
            var bestCrowd = int.MaxValue;
            var bestDistance = float.MaxValue;
            foreach (var slot in target.Slots)
            {
                if (!slot.isActiveAndEnabled) continue;
                var p = ClampInside(target, slot.transform.position);
                // 사방 작업 지점(2026-12-01) 중 부지 밖 · 닫힌 칸 쪽은 건너뜀. A* 칸은 안 봄 — 몸체 둘레 장애물 부풀림에 앞 지점도 걸려 있고 길찾기가 가까운 칸으로 붙인다
                if (!space.IsWalkable(p)) continue;
                var crowd = CountNear(p, spacing);
                var distance = FlatDistance(p, from);
                if (crowd > bestCrowd || (crowd == bestCrowd && distance >= bestDistance)) continue;
                best = p;
                bestCrowd = crowd;
                bestDistance = distance;
            }
            if (bestCrowd <= 0) return best;

            // 다 차 있음 → 존 안에서 비켜 서기 (가까운 둘레부터)
            for (var ring = 1; ring <= 4; ring++)
            {
                var found = false;
                var ringBest = best;
                var ringDistance = float.MaxValue;
                foreach (var slot in target.Slots)
                {
                    if (!slot.isActiveAndEnabled) continue;
                    var center = slot.transform.position;
                    for (var i = 0; i < 8; i++)
                    {
                        var angle = i * Mathf.PI * 0.25f;
                        var p = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (spacing * ring);
                        if (!TrySnapInside(target, p, out var snapped) || CountNear(snapped, spacing) > 0) continue;
                        var distance = FlatDistance(snapped, from);
                        if (distance >= ringDistance) continue;
                        ringBest = snapped;
                        ringDistance = distance;
                        found = true;
                    }
                }
                if (found) return ringBest;
            }
            return best;
        }

        /// <summary>존 사각형을 가장자리에서 zoneEdgeMargin만큼 줄인 안쪽으로 점을 넣는다.</summary>
        Vector3 ClampInside(InteractionZone target, Vector3 world)
        {
            var t = target.transform;
            var local = t.InverseTransformPoint(world);
            var hx = Mathf.Max(0f, target.Size.x * 0.5f - rules.ZoneEdgeMargin);
            var hz = Mathf.Max(0f, target.Size.y * 0.5f - rules.ZoneEdgeMargin);
            local.x = Mathf.Clamp(local.x, -hx, hx);
            local.z = Mathf.Clamp(local.z, -hz, hz);
            return t.TransformPoint(local);
        }

        /// <summary>점을 존 안쪽으로 넣고 바닥에 붙인다. 붙인 점이 여전히 존 안쪽(가장자리 여유 절반 이상)이면 true. 격자 칸이라 소품 검사도 포함.</summary>
        bool TrySnapInside(InteractionZone target, Vector3 world, out Vector3 snapped)
        {
            if (!TrySnapWalkable(ClampInside(target, world), out snapped)) return false;
            var local = target.transform.InverseTransformPoint(snapped);
            var margin = rules.ZoneEdgeMargin * 0.5f;
            return Mathf.Abs(local.x) <= target.Size.x * 0.5f - margin && Mathf.Abs(local.z) <= target.Size.y * 0.5f - margin;
        }

        /// <summary>
        /// 그 점이 걸을 수 있는 바닥인가 (2026-11-26): A* 격자 칸 하나만 본다 — 장애물을 알바 반경만큼 키워 구워 두었으니
        /// 소품 검사까지 포함, 물리 · 네비 쿼리 없음. 닫힌 방 칸은 걸을 수 없다.
        /// </summary>
        bool TrySnapWalkable(Vector3 point, out Vector3 snapped)
        {
            snapped = point;
            if (!OnNav) return false;
            var grid = StaffNav.Shared.Site.World.Grid;
            var cell = grid.WorldToCell(point);
            return grid.IsWalkable(cell.x, cell.y);
        }

        /// <summary>다른 알바(가는 · 일하는 · 대기 위치 포함, 나 빼고) 중 점에서 radius 안에 있는 수.</summary>
        int CountNear(Vector3 point, float radius)
        {
            var n = 0;
            foreach (var other in Workers)
            {
                if (other == this || other.leaving) continue;
                if (FlatDistance(other.OccupiedPosition, point) < radius) n++;
            }
            return n;
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        /// <summary>
        /// 할 일이 없을 때 기다리러 간다 (2026-11-19). 기다리는 알바가 가장 적은 작업 구역(M50-8) 가장자리에서 바깥으로 `waitOffset` 비켜 선 곳,
        /// 다른 알바와 겹치면 변을 따라 `waitSpacing`씩 옆으로. 작업 구역이 없으면 생성 지점 근처. 대기 중엔 아무 존도 막지 않는다.
        /// 마땅한 곳이 없으면 그 자리에서 멈춘다.
        /// </summary>
        void Park()
        {
            // 임시 1초: 대기 위치 찾기 실패 뒤엔 잠깐 다시 찾지 않는다 — 붐비면 후보 81곳을 0.25초마다 다 봐서 알바 100명 = 프레임당 30ms (2026-11-25). 일 찾기(Find)는 그대로
            if (Time.time < parkRetryAt)
            {
                Hold();
                return;
            }
            ReleaseAll();
            // 막 생성된 프레임 등 에이전트가 아직 네비메시에 없으면 길을 못 잡는다 → 그 자리에서 기다렸다가 다음 판단 때 다시
            if (!OnNav || !TryChooseWaitPoint(out var point) || !SetPath(point))
            {
                unreachableWait = pathFailed ? waitZone : null;
                Hold();
                parkRetryAt = Time.time + ParkRetryDelay;
                return;
            }
            unreachableWait = null;
            waitPoint = point;
            hasWait = true;
            parking = true;
            dropping = false;
            State = Phase.Moving;
        }

        bool TryChooseWaitPoint(out Vector3 point)
        {
            RefreshZoneLists(interactionZones);
            TriedWaitZones.Clear();
            if (unreachableWait != null) TriedWaitZones.Add(unreachableWait);
            for (var i = 0; i < WaitZoneTries; i++)
            {
                waitZone = QuietestWaitZone();
                if (waitZone == null) break;
                TriedWaitZones.Add(waitZone);
                CollectEdgePoints(waitZone);
                if (TryNearestWaitPoint(transform.position, out point)) return true;
            }

            waitZone = null; // 작업 구역이 없거나 둘레가 꽉 참 → 생성 지점 근처
            var spawn = StaffSpawnPoint.Current;
            var center = spawn != null ? spawn.transform.position : transform.position;
            WaitCandidates.Clear();
            WaitCandidates.Add(center);
            for (var ring = 1; ring <= 4; ring++)
            {
                var count = ring * 8;
                for (var i = 0; i < count; i++)
                {
                    var angle = i * Mathf.PI * 2f / count;
                    WaitCandidates.Add(center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (rules.WaitSpacing * ring));
                }
            }
            return TryNearestWaitPoint(center, out point);
        }

        static readonly List<CargoZone> TriedWaitZones = new(); // 이번 고르기에서 이미 본 구역 (메인 스레드 · 재진입 없음)
        const int WaitZoneTries = 3; // 구역마다 후보 수십 곳을 보므로 몇 곳만 (붐빌 때 프레임 튐 방지)

        /// <summary>기다리는 알바가 가장 적은 작업 구역, 같으면 가까운 곳 (M50-8). 자기 직무 구역부터 본다.</summary>
        CargoZone QuietestWaitZone()
        {
            CargoZone best = null;
            var bestRank = int.MaxValue;
            var bestDistance = float.MaxValue;
            foreach (var candidate in DropZones)
            {
                if (!IsSettled(candidate) || TriedWaitZones.Contains(candidate)) continue;
                var rank = WaitersAt(candidate) + (WaitsAt(candidate) ? 0 : 10000);
                if (rank > bestRank) continue;
                var distance = FlatDistance(candidate.transform.position, transform.position);
                if (rank == bestRank && distance >= bestDistance) continue;
                best = candidate;
                bestRank = rank;
                bestDistance = distance;
            }
            return best;
        }

        bool WaitsAt(CargoZone candidate) => Role switch
        {
            StaffRole.Scan => candidate is StorageZone storage && storage.Storage.Kind == StorageKind.Scan,
            _ => CouldBeRoleZone(Role, candidate),
        };

        /// <summary>그 구역 옆에서 기다리거나 기다리러 가는 다른 알바 수 (직무 상관없음).</summary>
        int WaitersAt(CargoZone target)
        {
            var n = 0;
            foreach (var other in Workers)
            {
                if (other != this && other.hasWait && other.waitZone == target) n++;
            }
            return n;
        }

        /// <summary>존 네 변 바깥 (내 위치에서 가장 가까운 변 위 점부터), 변을 따라 waitSpacing씩 옆으로 → WaitCandidates.</summary>
        void CollectEdgePoints(CargoZone target)
        {
            WaitCandidates.Clear();
            var t = target.transform;
            var half = target.Size * 0.5f;
            var local = t.InverseTransformPoint(transform.position);
            var offset = rules.WaitOffset;
            var spacing = rules.WaitSpacing;
            for (var side = 0; side < 4; side++)
            {
                var alongX = side < 2; // 0 · 1 = 앞뒤 변(z = ±), 2 · 3 = 좌우 변(x = ±)
                var sign = side % 2 == 0 ? 1f : -1f;
                var along = alongX ? Mathf.Clamp(local.x, -half.x, half.x) : Mathf.Clamp(local.z, -half.y, half.y);
                var extent = alongX ? half.x : half.y;
                var steps = Mathf.CeilToInt((extent * 2f + offset) / spacing) + 1;
                for (var k = -steps; k <= steps; k++)
                {
                    var a = along + k * spacing;
                    if (Mathf.Abs(a) > extent + offset) continue; // 변 밖으로 벗어난 점은 그 구역 옆이 아니다
                    var p = alongX
                        ? new Vector3(a, 0f, sign * (half.y + offset))
                        : new Vector3(sign * (half.x + offset), 0f, a);
                    WaitCandidates.Add(t.TransformPoint(p));
                }
            }
        }

        bool TryNearestWaitPoint(Vector3 origin, out Vector3 point)
        {
            sortOrigin = origin;
            WaitCandidates.Sort(ByOriginDistance);
            foreach (var candidate in WaitCandidates)
            {
                if (IsGoodWaitPoint(candidate, out point)) return true;
            }
            point = default;
            return false;
        }

        /// <summary>걸을 수 있는 바닥 · 어떤 존 사각형에서도 WaitZoneClearance 밖 · 다른 알바와 waitSpacing 이상 · 소품과 겹치지 않음.</summary>
        bool IsGoodWaitPoint(Vector3 candidate, out Vector3 point)
        {
            if (!TrySnapWalkable(candidate, out point)) return false;
            if (CountNear(point, rules.WaitSpacing * 0.95f) > 0) return false; // 붐벼서 실패가 가장 흔하다 → 존 193개보다 먼저 (결과는 같음)
            return !NearAnyZone(interactionZones, point);
        }

        /// <summary>어떤 존 사각형에서 WaitZoneClearance 안에 있는가 (대기 자리가 존 바닥을 막지 않게).</summary>
        static bool NearAnyZone(Core.Registry<InteractionZone> all, Vector3 point) // R3-1: 목록을 인자로
        {
            if (all == null) return false;
            foreach (var other in all)
            {
                var local = other.transform.InverseTransformPoint(point);
                if (Mathf.Abs(local.x) <= other.Size.x * 0.5f + WaitZoneClearance && Mathf.Abs(local.z) <= other.Size.y * 0.5f + WaitZoneClearance) return true;
            }
            return false;
        }

        bool Arrived()
        {
            if (!OnNav) return false;
            if (pathFailed)
            {
                var target = TargetZone;
                NoPathCount++;
                EditorWarning($"[StaffWorker] {name}: '{(leaving ? "출구" : target != null ? target.name : "대기 위치")}'까지 길이 없습니다.", this);
                Hold();
                return false;
            }
            return StaffNav.Shared.Remaining(crowdId) <= ArriveDistance;
        }

        /// <summary>가는 중인 목표가 아직 유효한가. 존은 자기 예약을 더해서 보므로(OwnReserved) 풀지 않고 그대로 확인한다.</summary>
        bool StillValid()
        {
            if (scanning) return scanStation != null && scanStation.isActiveAndEnabled && scanStation is IScanStation scanZone && scanZone.StaffScanWanted && scanZone.HasScanRoom(interactor);
            if (zone == null || !zone.isActiveAndEnabled) return false;
            if (repairing) return zone.Repair is { IsBroken: true } repair && (repair.Repairer == null || repair.Repairer == interactor);
            if (dropping) return zone.CanReceiveAny(interactor);

            return IsRoleZone(zone) && HasWork(zone);
        }

        void BeginWork()
        {
            // 예약은 도착 뒤에도 유지한다 — 풀면 집기 전(InteractionDelay) 다른 알바가 가져가 둘 다 헛걸음했다 (2026-11-26). 집은 만큼 TickWork에서 줄인다
            interactor.AllowDrop = dropping && !scanning && !repairing;
            interactor.AllowPick = !dropping && !scanning && !repairing;
            interactor.AllowScan = scanning;
            interactor.Target = TargetZone;
            if (!dropping && !scanning && !repairing) pickZone = zone;
            workTime = 0f;
            idleTime = 0f;
            lastCount = stack.Count.CurrentValue;
            State = Phase.Working;
        }

        void TickWork(float deltaTime)
        {
            workTime += deltaTime;
            if (scanning) // 스캔: 게이지는 스캔 자리(팔레트 · 벨트 스캔 구역)가 채운다. 끝났거나(벨트가 비면 떠남) 다른 사람이 스캔하면 다음 일
            {
                var scanZone = scanStation as IScanStation;
                var stuckAtScan = workTime >= rules.InteractionDelay + StuckTimeout && interactor.CurrentZone != scanStation && !repathPending;
                if (scanZone == null || stuckAtScan || !scanZone.StaffScanWanted || !scanZone.HasScanRoom(interactor)) FinishWork();
                return;
            }
            if (repairing) // 수리: 존이 고친다. 고쳐졌거나 남이 고치거나 존에 못 들어가면 다음 일
            {
                var repair = zone != null ? zone.Repair : null;
                var stuckAtRepair = workTime >= rules.InteractionDelay + StuckTimeout && interactor.CurrentZone != zone && !repathPending;
                if (repair == null || !repair.IsBroken || (repair.Repairer != null && repair.Repairer != interactor) || stuckAtRepair) FinishWork();
                return;
            }
            var count = stack.Count.CurrentValue;
            if (count != lastCount)
            {
                if (!dropping) ConsumeReservation(lastCount, count);
                else if (count == 0) AddStress(riding ? rules.StressPerForkliftTrip : rules.StressPerTrip); // 한 번 옮기기 = 다 내려놓음 (M50-7)
                lastCount = count;
                idleTime = 0f;
            }
            else if (interactor.IsReady)
            {
                idleTime += deltaTime;
            }

            var done = dropping ? count == 0 : stack.IsFull || (pickBudget >= 0 && count >= pickBudget);
            var stuck = workTime >= rules.InteractionDelay + StuckTimeout && interactor.CurrentZone != zone && !repathPending; // 재배치 팝 연출 중엔 존이 잠깐 안 잡힌다
            if (stuck) EditorWarning($"[StaffWorker] {name}: 작업 지점 {OccupiedPosition}이 존 '{zone.name}' 밖에 있습니다.", zone);
            if (done || idleTime >= rules.WorkIdleTimeout || stuck) FinishWork();
        }

        void FinishWork()
        {
            ReleaseAll();
            State = Phase.Idle;
            ScatterNextThink(); // 다음 일을 곧 고른다
        }

        /// <summary>
        /// 다음 판단을 곧(0 ~ 간격의 절반 뒤) 하게 한다 (2026-11-26). 0으로 두면 같은 프레임에 일을 끝낸 알바들(트럭이 빔 등)이
        /// 다음 프레임에 함께 판단하고 그 뒤로도 위상이 묶여 한 프레임에 판단이 몰렸다.
        /// </summary>
        void ScatterNextThink() => thinkTimer = Random.value * ThinkInterval * 0.5f;

        /// <summary>해고 후 빈손: 생성 지점(사무실 PC 앞)으로 걸어가 사라진다.</summary>
        float leaveStartedAt;
        const float LeaveGiveUp = 30f; // `임시`

        void Leave()
        {
            ReleaseAll();
            leaving = true;
            leaveStartedAt = Time.time;
            var spawn = StaffSpawnPoint.Current;
            SetPath(spawn != null ? spawn.transform.position : transform.position);
            State = Phase.Moving;
        }

        /// <summary>그 자리에서 멈춰 기다린다 (배달할 곳 없음 / 대기 위치 없음). 아무 존도 막지 않는다.</summary>
        void Hold()
        {
            ReleaseAll();
            StopPath();
            State = Phase.Waiting;
        }

        void Abort()
        {
            ReleaseAll();
            StopPath();
            State = Phase.Idle;
            ScatterNextThink();
        }

        /// <summary>
        /// 휴게실로 (M44-3, 규칙 1210): 정원(10)에 들어 빈 의자(없으면 방 안 바닥 자리)를 잡고 → 재고 있는 간식에 들렀다가 → 자리로.
        /// 정원이 차면 휴게실 앞에서 자리가 날 때까지 기다린다(시간 안 셈). 쓰레기 가득이면 앞에서 화난 채 기다리다 `RestRunawaySeconds` 지나면 도망 (M50-10,
        /// 옛 10초 뒤 일하러 복귀 대체). 휴게실이 없으면 그 자리에서 기다린다.
        /// </summary>
        void GoRest()
        {
            if (State == Phase.Resting || goingToRest) return;
            var area = RestArea.Nearest(restAreas, restSeats, transform.position); // 쓸 수 있고 정원이 남은 곳 먼저
            if (area == null)
            {
                if (State != Phase.Waiting) Hold();
                IdleBackoff();
                return;
            }
            if (restArea != area)
            {
                ReleaseAll();
                restArea = area;
            }
            if (!area.Join(this, out var seat, out var spot)) // 소파 자리가 다 찼다 — 앞에서 기다리다 도망 (M53-3, 옛 정원 = 시간 안 셈)
            {
                WaitAngry(area);
                return;
            }
            blockedSince = -1f; // 자리 남 → 바로 쉼
            queueing = false;
            restSeat = seat;
            restSofa = seat != null ? seat.GetComponentInParent<RestSeat>() : null;
            hasSeat = seat != null;
            restSpot = spot;
            snackPoint = area.TakeSnack(spot, out snackRelief); // 고른 소파 자리에서 범위 안 자판기만 (M56-9)
            goingToRest = true;
            SetPath(snackPoint != null ? snackPoint.position : spot);
            State = Phase.Moving;
        }

        void StartResting()
        {
            goingToRest = false;
            StopPath();
            vended = snackPoint == null; // 간식이 없으면 바로 자리에
            seated = false;
            vendTimer = restArea != null ? restArea.VendSeconds : 0f;
            if (!vended) transform.rotation = snackPoint.rotation;
            State = Phase.Resting;
        }

        bool vended;  // 간식을 꺼냈다 (그 뒤 자리로)
        float vendTimer;
        bool seated;

        /// <summary>
        /// 쉬는 중 (M44): 간식 앞에서 `VendSeconds` → 잡은 의자 자리(없으면 방 안 바닥 자리)로 가서 회복(간식 속도, 간식이 없으면 의자 · 서기 속도) →
        /// 0이면 간식을 먹었을 때만 쓰레기 1개를 남기고 일하러. **바뀜 (2026-12-11 사용자)**: 휴게실에 도착한 순간부터(간식 꺼내는 · 자리로 걷는 동안도) 회복.
        /// </summary>
        void TickRest(float deltaTime)
        {
            if (restArea == null || (hasSeat && restSeat == null)) // 휴게실 · 의자가 치워졌으면 다시 찾는다
            {
                Abort();
                return;
            }
            // 소파 단계 배율(M50-8) × 그 소파 쓰레기 배율(M53-6) — 앉기 전에는 기본
            stress = Mathf.Max(0f, stress - restArea.RecoverRate(seated ? restSofa : null) * deltaTime);
            if (stress <= 0f)
            {
                if (restSofa != null) restArea.DropTrash(restSofa, restSeat); // 소파 1번 사용 = 그 소파 앞 쓰레기 1개 (M53-6)
                Abort();
                return;
            }
            if (!vended)
            {
                vendTimer -= deltaTime;
                if (vendTimer > 0f) return;
                vended = true;
                stress = Mathf.Max(0f, stress - snackRelief); // 먹으면 바로 (M50-8)
                SetPath(restSpot);
                return;
            }
            if (!seated)
            {
                // 도착 (Arrived()는 길이 없으면 Hold로 휴식을 풀어 버려 따로 잰다)
                if (OnNav && !pathFailed && StaffNav.Shared.Remaining(crowdId) > ArriveDistance) return;
                seated = true;
                StopPath();
                if (hasSeat) transform.rotation = restSeat.rotation;
            }
        }

        // 휴게실 앞 줄 자리로 (이미 줄이면 그대로)
        void QueueAt(RestArea area)
        {
            if (queueing) return;
            queueing = true;
            SetPath(area.QueuePosition(Number, transform.position));
            State = Phase.Moving;
        }

        // 못 쉼 (M50-10 쓰레기 가득 → M53-3 소파 자리가 다 참): 앞에서 화남 + 남은 시간(StressGauge), 다 지나면 도망 = 퇴사(명단에서 빠짐, 열쇠도 같이)
        void WaitAngry(RestArea area)
        {
            if (blockedSince < 0f)
            {
                blockedSince = Time.time;
            }
            if (RunawayRemaining <= 0f)
            {
                toasts.Show(APC.Core.ToastKind.Runaway, database.AlbaMessage("msg_runaway", $"{Number}번", database.AlbaMessage("msg_runaway_no_rest")), transform.position, $"{Number}번"); // M50-15
                ReleaseAll();
                blockedSince = -1f;
                Quit();
                return;
            }
            QueueAt(area);
        }

        /// <summary>화물 예약 · 서는 / 대기 위치 · 대상 존을 모두 푼다.</summary>
        void ReleaseAll()
        {
            if (restArea != null) restArea.ReleaseSeat(this);
            restArea = null;
            restSeat = null;
            restSofa = null;
            hasSeat = false;
            snackPoint = null;
            goingToRest = false;
            queueing = false;
            ReleaseReservation();
            zone = null;
            scanStation = null;
            hasStand = false;
            hasWait = false;
            parking = false;
            scanning = false;
            repairing = false;
            toYard = false;
            pickBudget = -1;
            if (interactor != null)
            {
                interactor.Target = null;
                interactor.AllowScan = false;
            }
        }

        /// <summary>
        /// 집으러 출발할 때 가져갈 만큼 예약한다 (GDD 8.4). 여러 알바가 같은 화물 · 수요를 두고 같은 곳으로 가지 않게.
        /// 하차 = 트럭 남은 화물, 분류 = 선반 빈자리(품목별), 피킹 = 주문 수요. 도착하면 푼다 (그 뒤로는 들고 있는 수가 대신 잡힌다).
        /// </summary>
        void Reserve()
        {
            var room = stack.Capacity.CurrentValue - stack.Count.CurrentValue;
            if (room <= 0) return;

            switch (zone)
            {
                case TruckPickupZone pickup when pickup.Bay.DockedTruck != null:
                {
                    var truck = pickup.Bay.DockedTruck;
                    var space = pickup.Room;
                    var count = Mathf.Min(room, Mathf.Min(truck.Available, space)); // 그 칸 공간 빈자리까지 (GDD 8.4)
                    if (count <= 0) return;
                    truck.Reserve(count);
                    reserved = Reservation.Truck;
                    reservedTruck = truck;
                    reservedCount = count;
                    break;
                }
                case StorageZone storageZone when siteWarehouse != null:
                {
                    var warehouse = siteWarehouse;
                    storageZone.Storage.PlanForShelves(room, reservedPlan);
                    reservedStorage = storageZone.Storage;
                    foreach (var pair in reservedPlan)
                    {
                        warehouse.ReserveShelfSpace(pair.Key, pair.Value);
                        reservedStorage.ReserveBoxes(pair.Key, pair.Value); // 같은 상자에 여러 명이 몰려가지 않게 (2026-11-26)
                    }
                    reserved = Reservation.ShelfSpace;
                    break;
                }
                case ShelfZone shelfZone when orderService != null && shelfZone.Shelf.Item != null:
                {
                    var orders = orderService;
                    var item = shelfZone.Shelf.Item;
                    var count = Mathf.Min(room, orders.GetDemand(item));
                    if (count <= 0) return;
                    orders.Reserve(item, count);
                    reserved = Reservation.Demand;
                    reservedItem = item;
                    reservedCount = count;
                    break;
                }
            }
        }

        /// <summary>존이 내줄 때 더해 볼 자기 예약 (Interactor.OwnReservation). 지금 대상 존이 아니면 0.</summary>
        int OwnReserved(InteractionZone at, ItemDefinition item)
        {
            if (at == null || at != zone) return 0;
            return reserved switch
            {
                Reservation.Truck => reservedCount,
                Reservation.Demand => item == reservedItem ? reservedCount : 0,
                Reservation.ShelfSpace => item != null && reservedPlan.TryGetValue(item, out var n) ? n : 0,
                _ => 0,
            };
        }

        /// <summary>새로 집은 상자(stack [from, to))만큼 예약을 줄인다 — 이제 들고 있는 수가 그 몫을 잡는다.</summary>
        void ConsumeReservation(int from, int to)
        {
            if (reserved == Reservation.None || to <= from) return;
            var items = stack.Items;
            for (var i = from; i < to && i < items.Count; i++)
            {
                switch (reserved)
                {
                    case Reservation.Truck when reservedCount > 0:
                        if (reservedTruck != null) reservedTruck.Unreserve(1);
                        reservedCount--;
                        break;
                    case Reservation.Demand when reservedCount > 0 && items[i].Item == reservedItem:
                        if (orderService != null) orderService.Unreserve(reservedItem, 1);
                        reservedCount--;
                        break;
                    case Reservation.ShelfSpace when items[i].State == CargoState.Normal && items[i].Item != null && reservedPlan.TryGetValue(items[i].Item, out var n) && n > 0:
                        if (siteWarehouse != null) siteWarehouse.UnreserveShelfSpace(items[i].Item, 1);
                        if (reservedStorage != null) reservedStorage.UnreserveBoxes(items[i].Item, 1);
                        reservedPlan[items[i].Item] = n - 1;
                        break;
                }
            }
        }

        void ReleaseReservation()
        {
            var kind = reserved;
            reserved = Reservation.None; // 먼저 비운다 (푸는 중 다시 불려도 두 번 풀지 않게)
            switch (kind)
            {
                case Reservation.Truck:
                    if (reservedTruck != null) reservedTruck.Unreserve(reservedCount);
                    break;
                case Reservation.ShelfSpace:
                    var warehouse = siteWarehouse;
                    if (warehouse != null)
                    {
                        foreach (var pair in reservedPlan) warehouse.UnreserveShelfSpace(pair.Key, pair.Value);
                    }
                    if (reservedStorage != null)
                    {
                        foreach (var pair in reservedPlan) reservedStorage.UnreserveBoxes(pair.Key, pair.Value);
                    }
                    reservedPlan.Clear();
                    break;
                case Reservation.Demand:
                    if (orderService != null) orderService.Unreserve(reservedItem, reservedCount);
                    break;
            }
            reservedTruck = null;
            reservedStorage = null;
            reservedItem = null;
        }

        /// <summary>
        /// 에디터에서만 경고 (2026-11-26). 빌드에서는 호출이 통째로 빠져 문자열도 만들지 않는다 —
        /// 기기에서 같은 상황이 반복되면 판단마다 문자열 할당 + 스택트레이스 수집(Stack Trace = ScriptOnly) + logcat 쓰기가 들었다.
        /// </summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        static void EditorWarning(string message, Object context) => Debug.LogWarning(message, context);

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
