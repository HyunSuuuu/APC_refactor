using UnityEngine;

namespace APC.Data
{
    /// <summary>업그레이드 1단계 (GDD 5.1 · 9.4). 이름 · 오른 뒤 값 · 열리는 레벨 · 비용(보유 재화).</summary>
    [System.Serializable]
    public struct PlayerUpgradeStep
    {
        public string name;
        public float value;
        [Min(1)] public int unlockLevel;
        [Min(0)] public int cost;

        public PlayerUpgradeStep(string name, float value, int unlockLevel, int cost)
        {
            this.name = name;
            this.value = value;
            this.unlockLevel = unlockLevel;
            this.cost = cost;
        }
    }

    /// <summary>플레이어 기본 수치 + 사무실 업그레이드 책상 단계 (GDD 5.1).</summary>
    [CreateAssetMenu(menuName = "APC/Data/Player Config", fileName = "PlayerConfig")]
    public sealed class PlayerConfig : ScriptableObject
    {
        [Header("이동")]
        [SerializeField, Min(0.1f), Tooltip("조이스틱을 끝까지 당겼을 때 속도 (m/s). 속도는 입력 크기에 비례")] float moveSpeed = 4f;
        [SerializeField, Min(1f), Tooltip("이동 방향으로 도는 속도 (도/초)")] float turnSpeed = 720f;
        [SerializeField, Range(0f, 1f), Tooltip("입력 크기가 이 값 이상이면 뛰기 애니메이션 (GDD 3.1)")] float runThreshold = 0.5f;
        [SerializeField, Min(0f), Tooltip("든 상자 · 도구 끝과 칸 경계 사이 최소 거리 (m). 벽 조각이 경계에서 안쪽으로 들어온 두께 (벽 0.18 · 창문 0.25)")] float wallClearance = 0.25f;

        [Header("운반")]
        [SerializeField, Min(1), Tooltip("기본 적재 수 (손으로 들기)")] int maxCarry = 3;
        [SerializeField, Min(0.01f), Tooltip("집기/내려놓기 간격 (초 / 1개)")] float pickInterval = 0.15f;

        [Header("상호작용")]
        [SerializeField, Min(0f), Tooltip("존 안에서 이만큼 가만히 있어야 상호작용 시작 (초, GDD 5.3)")] float interactionDelay = 0.5f;
        [SerializeField, Min(0f), Tooltip("내려놓기 ↔ 집기를 바꿀 때 쉬는 시간 (초, GDD 5.4). 플레이어만")] float transferSwitchCooldown = 0.5f;

        [Header("업그레이드 (사무실 책상, 기본값 다음 단계부터)")]
        [SerializeField, Tooltip("적재량 5단계 (M33-2): value = 손으로 드는 최대 상자 수 — 기본 3에서 단계마다 +3 (2026-12-01) `임시`")]
        PlayerUpgradeStep[] carrySteps =
        {
            new("1단계", 6, 1, 100), new("2단계", 9, 3, 200), new("3단계", 12, 6, 400), new("4단계", 15, 10, 700), new("5단계", 18, 15, 1100),
        };
        [SerializeField, Tooltip("이동 속도 5단계 (M33-2): value = m/s `임시`")]
        PlayerUpgradeStep[] speedSteps =
        {
            new("1단계", 4.4f, 1, 100), new("2단계", 4.8f, 3, 200), new("3단계", 5.2f, 6, 400), new("4단계", 5.6f, 10, 700), new("5단계", 6f, 15, 1100),
        };
        [SerializeField, Tooltip("상차 트럭 단계 — 모든 트럭 같이 (M56-5, 옛 2026-12-12 색마다). [0] 1단계 = 기본(cost 안 씀), [1]~ = 강화 비용 · 해금 레벨. value = 표시용 갈색 싣는 수 — 실제 수 · 돌아오는 시간은 색마다 CompanyDefinition")]
        PlayerUpgradeStep[] truckSteps = { new("1단계", 20, 1, 0), new("2단계", 25, 2, 450), new("3단계", 30, 3, 2200), new("4단계", 40, 4, 3800) }; // M46-5: 상차 트럭 (0 = 아직 안 삼 → 트럭 안 옴). 하차 강화는 M46-4에 삭제

        public PlayerUpgradeStep[] TruckSteps => truckSteps;

        [SerializeField, Min(0), Tooltip("상차 트럭 기본 값 (M56-5 레벨디자인 v2 `트럭`) — 첫 1대는 무료(시작 세트), 그 뒤 n번째 = 이 값 × 비율^(n−1)")] int outboundTruckPrice = 100;
        [SerializeField, Min(1f), Tooltip("상차 트럭 살수록 오르는 비율")] float outboundTruckRate = 1.04f;
        [SerializeField, Tooltip("레벨마다 상차 트럭 최대 (대) — [0] = Lv.1")] int[] outboundTruckMax = { 4, 6, 12, 12, 15, 15, 24, 24, 28, 28, 32, 40, 45, 45, 50 };
        [SerializeField, Tooltip("레벨마다 상차장 1곳에 들어오는 최대 (대)")] int[] outboundTrucksPerDock = { 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 4, 5, 5, 5, 5 };
        public int OutboundTruckPrice => outboundTruckPrice;
        public float OutboundTruckRate => outboundTruckRate;
        public int[] OutboundTruckMax => outboundTruckMax;
        public int[] OutboundTrucksPerDock => outboundTrucksPerDock;
        public float MoveSpeed => moveSpeed;
        public PlayerUpgradeStep[] CarrySteps => carrySteps;
        public PlayerUpgradeStep[] SpeedSteps => speedSteps;
        public float TurnSpeed => turnSpeed;
        public float RunThreshold => runThreshold;
        public float WallClearance => wallClearance;
        public int MaxCarry => maxCarry;
        public float PickInterval => pickInterval;
        public float InteractionDelay => interactionDelay;
        public float TransferSwitchCooldown => transferSwitchCooldown;
    }
}
