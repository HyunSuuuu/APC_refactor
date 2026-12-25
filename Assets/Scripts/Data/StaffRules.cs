using System.Collections.Generic;
using UnityEngine;

namespace APC.Data
{
    /// <summary>알바 직무 (GDD 10.3). 하차(Unload) = 트럭 → 하차 팔레트, 분류(Scan) = 하차 팔레트 → 분류 작업대, 보관(Sort) = 색 라인(작업대가 없으면 하차 팔레트) → 선반, 상차(Pick) = 선반 → 상차 트럭. Forklift = 지게차 열쇠 칸(보관 · 상차 알바가 받음). 숫자 고정 — 끝에만 더한다.</summary>
    // Sort = 운반 · Pick = 상차 (이름은 옛 그대로, M24-4). 3 = 옛 반품 (M23-1 삭제) — 저장된 숫자를 지키려고 비워 둠
    public enum StaffRole { Unload, Sort, Pick, Forklift = 4, Scan = 5, Idle = 7, Fresh = 8 } // 6 = 옛 검수 (M25-2, M45-2에서 없앰 — 세이브는 운반으로 바꿔 읽음), 7 = 대기실 (M35-1: 일 안 함, 인사실 근처에서 쉼), 8 = 신선 작업장 (IdeaProposal 3.5 — 한 장소에서 재료 가져오기 · 개봉 · 조합)

    /// <summary>알바 성격. 2026-12-10 자리만 — 효과 없음. 숫자 고정 — 끝에만 더한다.</summary>
    public enum Personality { MachineInept = 0, Hasty = 1, Relaxed = 2, Nocturnal = 3, Kleptomaniac = 4 } // 기계치 · 성급함 · 느긋함 · 야행성 · 도벽

    /// <summary>
    /// 알바 스탯 4종 (M24-6, 콘텐츠 기획 엑셀): 이동속도 · 힘(필드 이름은 옛 `carry`, 1~10 = 한 번에 드는 상자 수) · 정확도(80~100%, 스캔 오분류 M25) · 스트레스 최대치(M27).
    /// 고용할 때 정해지고 바뀌지 않는다 (스탯 성장은 다음 버전). 음수 불가.
    /// </summary>
    [System.Serializable]
    public struct StaffStats
    {
        public int moveSpeed;
        public int carry;
        public int accuracy;
        public int stressMax;
        public Personality[] personalities; // 2026-12-10 자리만 (비어 있음, 효과 없음). 옛 세이브는 null

        public StaffStats(int moveSpeed, int carry, int accuracy = 5, int stressMax = 5)
        {
            this.moveSpeed = moveSpeed;
            this.carry = carry;
            this.accuracy = accuracy;
            this.stressMax = stressMax;
            personalities = System.Array.Empty<Personality>();
        }

        /// <summary>능력치 합 (M46-9: 4개 × 1 ~ 5) — 일급 = 합 × 3, 고용금 = 일급 × 3.</summary>
        public int Total => moveSpeed + carry + accuracy + stressMax;

        /// <summary>옛 세이브(힘 · 이동 1 ~ 10, 정확도 %, 스트레스 최대치 값)면 1 ~ 5 단계로 (M46-9). 정확도가 5보다 크면 옛 값.</summary>
        public StaffStats Upgraded()
        {
            if (accuracy <= 5 && stressMax <= 5) return this;
            var s = this;
            s.moveSpeed = UnityEngine.Mathf.Clamp((moveSpeed + 1) / 2, 1, 5);
            s.carry = UnityEngine.Mathf.Clamp((carry + 1) / 2, 1, 5);
            s.accuracy = UnityEngine.Mathf.Clamp(UnityEngine.Mathf.RoundToInt((accuracy - 75) / 5f), 1, 5);
            s.stressMax = UnityEngine.Mathf.Clamp(UnityEngine.Mathf.RoundToInt((stressMax - 50) / 10f), 1, 5);
            return s;
        }
    }

    /// <summary>알바 스탯 생성 · 효과 · 비용 · 외형 (GDD 10.1, 11.2, 11.7, 9.4).</summary>
    [CreateAssetMenu(menuName = "APC/Data/Staff Rules", fileName = "StaffRules")]
    public sealed class StaffRules : ScriptableObject
    {
        /// <summary>그 직무가 일하는 장소 이름 (IdeaProposal 3.5 — 장소 카드).</summary>
        public static string PlaceName(StaffRole role) => role switch
        {
            StaffRole.Unload => "하차장",
            StaffRole.Scan => "분류장",
            StaffRole.Sort => "보관소",
            StaffRole.Pick => "상차장",
            StaffRole.Fresh => "신선 작업장",
            _ => RoleName(role),
        };

        /// <summary>직무 이름 (GDD 10.3). R5-2: 옛 `UI.HireCard.RoleName` — 입력(StaffDragger)과 UI가 같이 쓴다.</summary>
        public static string RoleName(StaffRole role) => role switch
        {
            StaffRole.Unload => "하차",
            StaffRole.Sort => "보관", // M50-1 (옛 운반)
            StaffRole.Pick => "상차",
            StaffRole.Scan => "분류", // M45-1 (옛 스캔)
            StaffRole.Idle => "대기 명단",
            StaffRole.Fresh => "신선 작업",
            _ => "지게차",
        };

        [Header("스탯 생성 (M24-6: 힘 · 이동 1~10, 낮은 값이 더 자주)")]
        [SerializeField, Range(1, 5), Tooltip("스탯(힘 · 이동 등) 최솟값 — 이력서 생성 범위")] int statMin = 1;
        [SerializeField, Range(1, 5), Tooltip("스탯 최댓값 — 고용 카드 n/최대 표시. 이 단계에서 이동 속도 · 정확도 · 스트레스가 최대값")] int statMax = 5;
        [SerializeField, Range(0, 100), Tooltip("정확도 1단계 (%) — 5단계 = 100, 사이는 고르게 (M46-9)")] int accuracyMin = 80;
        [SerializeField, Range(1, 200), Tooltip("스트레스 최대치 1단계 · 5단계 값 (M46-9: 60 ~ 100, 사이는 고르게)")] int stressMaxMin = 50;
        [SerializeField, Range(1, 200), Tooltip("스트레스 최대치 5단계 값")] int stressMaxMax = 100;

        [Header("스탯 효과")]
        [SerializeField, Min(0.1f), Tooltip("이동 스탯 1단계의 알바 이동 속도 (m/s)")] float baseMoveSpeed = 2.5f;
        [SerializeField, Min(0.1f), Tooltip("이동 스탯 최댓값(statMax)의 알바 이동 속도 (m/s). 사이 단계는 고르게")] float maxMoveSpeed = 3.5f;
        [SerializeField, Min(0.01f), Tooltip("집기/내려놓기 간격 (초)")] float pickInterval = 0.25f;
        [SerializeField, Min(1), Tooltip("지게차 알바 적재 수 = 힘 적재량 × 이 배수 (2026-12-09 `임시`, 옛 4개 고정)")] int forkliftCarryMultiplier = 4;
        [SerializeField, Min(1), Tooltip("알바 힘 1 ~ 5 → 한 번에 드는 상자 (M56-10 레벨디자인 v2 `용량`, 옛 M46-9 = 사장 힘 단계를 따라감)")] int[] carryByStrength = { 4, 6, 8, 10, 12 };

        [Header("작업")]
        [SerializeField, Min(0f), Tooltip("작업 지점(슬롯)에서 멈춘 뒤 상호작용을 시작하기까지 (초). 플레이어는 PlayerConfig")] float interactionDelay = 0.5f;
        [SerializeField, Min(0.05f), Tooltip("옮길 것이 이만큼(초) 없으면 그 작업을 끝낸다")] float workIdleTimeout = 0.5f;
        [SerializeField, Min(0.1f), Tooltip("작업 판단 간격 (초)")] float thinkInterval = 0.25f;
        [SerializeField, Min(1), Tooltip("한 프레임에 판단하는 알바 최대 수. 넘으면 다음 프레임으로 미룬다 — 느린 프레임에 판단이 몰려 더 느려지는 악순환 끊기 (2026-11-26 임시)")] int maxThinksPerFrame = 15;
        [SerializeField, Min(1f), Tooltip("할 일이 없어 기다릴 때(대기 위치 · 배달할 곳 없음) 판단 간격 배수 (2026-11-26 임시)")] float idleThinkMultiplier = 4f;

        [Header("서는 위치 · 대기 (2026-11-19 알바 상호작용 개편)")]
        [SerializeField, Min(0f), Tooltip("내려놓을 존 고르기 몰림 벌점 (m). 점수 = 거리 + 그 존에 가고 있거나 일하는 같은 직무 수 × 이 값 (임시)")] float crowdPenalty = 4f;
        [SerializeField, Min(0f), Tooltip("일감(집기 · 분류) 고르기 몰림 벌점 (m). 같은 직무 한 명이 맡은 곳보다 이만큼 더 먼 빈 곳을 고른다 — 12m = 모듈 한 칸. 클수록 퍼지고 많이 걷는다 (M50-7 임시)")] float workCrowdPenalty = 24f;
        [SerializeField, Min(0.1f), Tooltip("같은 존에서 일하는 알바끼리 떨어져 서는 거리 (m). 후보 자리가 이 거리 안에 다른 알바가 있으면 '차 있음' (임시)")] float standSpacing = 0.5f;
        [SerializeField, Min(0f), Tooltip("서는 위치는 존 가장자리에서 이만큼(m) 안쪽으로 (경계에 걸쳐 들락날락하지 않게)")] float zoneEdgeMargin = 0.3f;
        [SerializeField, Min(0.1f), Tooltip("할 일 없을 때 마지막 일한 존 가장자리에서 바깥으로 비켜 서는 거리 (m) (임시)")] float waitOffset = 0.6f;
        [SerializeField, Min(0.1f), Tooltip("대기하는 알바끼리 옆으로 벌려 서는 간격 (m) (임시)")] float waitSpacing = 0.6f;

        [Header("스트레스 · 휴게실 (M27, 수치 임시)")]
        [SerializeField, Min(0f), Tooltip("한 번 옮기기(든 상자를 다 내려놓음)마다 오르는 스트레스 (M50-7 임시)")] float stressPerTrip = 3f;
        [SerializeField, Min(1), Tooltip("분류한 상자 이만큼마다 스트레스 +stressPerSort (M50-7 임시)")] int sortsPerStress = 3;
        [SerializeField, Min(0f), Tooltip("분류 sortsPerStress개마다 오르는 스트레스 (M50-7 임시)")] float stressPerSort = 1f;
        [SerializeField, Min(0f), Tooltip("지게차로 한 번 옮기기마다 오르는 스트레스 (M50-7 임시)")] float stressPerForkliftTrip = 5f;
        [SerializeField, Min(1f), Tooltip("휴게실이 쓰레기 가득이라 못 쉬면 앞에서 이만큼(초) 기다리다 도망 (M50-10 임시). 정원이 차서 기다리는 시간은 안 셈")] float restRunawaySeconds = 30f;
        [SerializeField, Range(0f, 1f), Tooltip("일급이 1일 밀린 알바가 출근 때 도망갈 확률 (M50-11 임시). 2일이면 확정")] float unpaidRunawayChance = 0.5f;
        [SerializeField, Min(1), Tooltip("일급이 이만큼 밀리면 출근 때 반드시 도망 (M50-11)")] int unpaidRunawayDays = 2;

        [Header("고용 (계약 PC 고용 탭)")]
        [SerializeField, Min(1), Tooltip("고용 탭 후보 수. 자동 교체 · [새로고침]으로 다시 뽑는다")] int candidateCount = 3;
        [SerializeField, Min(1f), Tooltip("안 씀 (M50-5 공고로 바뀜 — 옛 후보 자동 교체 간격 초)")] float candidateRefreshSeconds = 1800f;
        [SerializeField, Min(0), Tooltip("공고 2번째 가격 (M50-5: 하루 첫 공고 무료 → 이 값 → +step … `임시`)")] int manualRefreshCost = 20;
        [SerializeField, Min(0), Tooltip("공고를 올릴 때마다 오르는 가격 (+₩10 `임시`). 다음 날 처음으로 (M50-5)")] int manualRefreshCostStep = 10;

        [Header("비용")]
        [SerializeField, Min(0), Tooltip("고용비 = 스탯 합 × 이 값 (무료 알바 제외)")] int hireCostPerStat = 15;
        [SerializeField, Min(0), Tooltip("파트 정산마다")] int wagePerStat = 4;

        [Header("외형 (GDD 10.1)")]
        [SerializeField, Range(0f, 1f), Tooltip("코스튬 알바가 나올 확률 (나머지는 물류 유니폼)")] float costumeChance = 0.1f;

        [Header("직무 색 (발밑 원판)")]
        [SerializeField, Tooltip("Unload 직무 (하차)")] Color unloadColor = new(0.95f, 0.55f, 0.15f);
        [SerializeField, Tooltip("Sort 직무")] Color sortColor = new(0.15f, 0.75f, 0.75f);
        [SerializeField, Tooltip("Pick 직무")] Color pickColor = new(0.55f, 0.35f, 0.8f);
        [SerializeField, Tooltip("Forklift 직무 (지게차)")] Color forkliftColor = new(0.95f, 0.8f, 0.15f);
        [SerializeField, Tooltip("Scan 직무 (스캔)")] Color scanColor = new(0.3f, 0.6f, 0.95f);
        [SerializeField, Tooltip("대기실 알바 (M35-1)")] Color idleColor = new(0.6f, 0.6f, 0.6f);
        [SerializeField, Tooltip("신선 작업장 알바 (IdeaProposal 3.5)")] Color freshColor = new(0.45f, 0.85f, 0.95f);

        public float StressPerTrip => stressPerTrip;
        public int SortsPerStress => sortsPerStress;
        public float StressPerSort => stressPerSort;
        public float StressPerForkliftTrip => stressPerForkliftTrip;
        public float RestRunawaySeconds => restRunawaySeconds;
        public float UnpaidRunawayChance => unpaidRunawayChance;
        public int UnpaidRunawayDays => unpaidRunawayDays;
        public int CandidateCount => candidateCount;
        public float CandidateRefreshSeconds => candidateRefreshSeconds;

        /// <summary>이번 자동 교체 주기에 수동 새로고침을 count번 했을 때 다음 가격.</summary>
        public int GetManualRefreshCost(int count) => manualRefreshCost + manualRefreshCostStep * count;
        public int StatMin => statMin;
        public int StatMax => statMax;
        public float PickInterval => pickInterval;
        public float InteractionDelay => interactionDelay;
        public float WorkIdleTimeout => workIdleTimeout;
        public float ThinkInterval => thinkInterval;
        public int MaxThinksPerFrame => maxThinksPerFrame;
        public float IdleThinkMultiplier => idleThinkMultiplier;
        public float CrowdPenalty => crowdPenalty;
        public float WorkCrowdPenalty => workCrowdPenalty;
        public float StandSpacing => standSpacing;
        public float ZoneEdgeMargin => zoneEdgeMargin;
        public float WaitOffset => waitOffset;
        public float WaitSpacing => waitSpacing;

        /// <summary>디버그 메뉴 [Costume 100%] (DebugMenu가 Play 시작마다 끈다).</summary>
        public static bool ForceCostume;

        public bool RollCostume() => ForceCostume || Random.value < costumeChance;

        /// <summary>최대 적재 수: 알바 힘 1 ~ 5 → 4 · 6 · 8 · 10 · 12 (`carryByStrength`, M56-10 — 사장 힘은 4 · 8 · 12 · 16 · 20이라 따로).</summary>
        public int GetCarryCapacity(int carry) => carryByStrength[Mathf.Clamp(carry - 1, 0, carryByStrength.Length - 1)];

        /// <summary>정확도 단계 1 ~ 5 → % (M46-9): 80 · 85 · 90 · 95 · 100. 0 = 정확도 없던 옛 저장 → 100.</summary>
        public int GetAccuracy(int level) => level <= 0 ? 100 : accuracyMin + (100 - accuracyMin) * (Mathf.Clamp(level, 1, statMax) - 1) / Mathf.Max(1, statMax - 1);

        /// <summary>스트레스 최대치 단계 1 ~ 5 → 값 (M46-9): 60 · 70 · 80 · 90 · 100.</summary>
        public float GetStressMax(int level) => level <= 0 ? 100f : stressMaxMin + (stressMaxMax - stressMaxMin) * (Mathf.Clamp(level, 1, statMax) - 1) / (float)Mathf.Max(1, statMax - 1);

        /// <summary>이동 속도 단계 1 ~ 5 → m/s: 2.5 · 2.75 · 3 · 3.25 · 3.5.</summary>
        public float GetMoveSpeed(int moveSpeed) => Mathf.Lerp(baseMoveSpeed, maxMoveSpeed, (moveSpeed - 1) / (float)Mathf.Max(1, statMax - 1));

        /// <summary>성격으로 단계가 더해진 이동 속도 — 5단계를 넘거나 1단계보다 느려질 수 있다 (한 단계 = 1 ~ 5 사이 간격, IdeaProposal 4.4).</summary>
        public float GetMoveSpeed(int moveSpeed, int extraSteps) => Mathf.Max(baseMoveSpeed * 0.6f, GetMoveSpeed(moveSpeed) + extraSteps * (maxMoveSpeed - baseMoveSpeed) / Mathf.Max(1, statMax - 1));

        /// <summary>그 직무의 최대 적재 수: 지게차는 고정, 나머지는 적재량 스탯 (GDD 10.2 · 11.3).
        /// 맵마다 상한(전체 맵 5개 · 캡슐 2개)은 알바가 자기 맵 설정으로 깎는다 (StaffWorker.ApplyRide).</summary>
        public int GetCarry(StaffRole role, int carry) => role == StaffRole.Forklift ? GetCarryCapacity(carry) * forkliftCarryMultiplier : GetCarryCapacity(carry);

        /// <summary>고용금 = 능력치 합 × 계수 (M46-9 엑셀: 일급 × 3 = 합 × 9). 옛 지게차 추가금 +300은 삭제 (2026-12-11 사용자 — 지게차는 열쇠, 직무 고용 없음).</summary>
        public int GetHireCost(int statTotal) => statTotal * hireCostPerStat;
        public int GetWage(int statTotal) => statTotal * wagePerStat;

        public Color GetRoleColor(StaffRole role) => role switch
        {
            StaffRole.Unload => unloadColor,
            StaffRole.Sort => sortColor,
            StaffRole.Pick => pickColor,
            StaffRole.Scan => scanColor,
            StaffRole.Idle => idleColor,
            StaffRole.Fresh => freshColor,
            _ => forkliftColor,
        };

        /// <summary>스탯 생성 (M46-9): 능력치 4개 모두 1 ~ 5 고르게 (평균 합 12, 옛 M24-6 '낮은 값 자주' 삭제).</summary>
        public StaffStats RollStats() => new(Roll(), Roll(), Roll(), Roll());

        int Roll() => Random.Range(Mathf.Min(statMin, statMax), statMax + 1);
    }
}
