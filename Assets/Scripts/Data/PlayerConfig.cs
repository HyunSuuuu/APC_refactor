using UnityEngine;

namespace APC.Data
{
    /// <summary>강화 1단계 (GDD 5.2). 이름 · 오른 뒤 값 · 비용.</summary>
    [System.Serializable]
    public struct PlayerUpgradeStep
    {
        public string name;
        public float value;
        [Min(0)] public int cost;

        public PlayerUpgradeStep(string name, float value, int cost)
        {
            this.name = name;
            this.value = value;
            this.cost = cost;
        }
    }

    /// <summary>플레이어 기본 수치 (GDD 5.1) · 사장 강화 단계 (GDD 5.2) · 트럭 강화 값 (GDD 7.1 · 7.5).</summary>
    [CreateAssetMenu(menuName = "APC/Data/Player Config", fileName = "PlayerConfig")]
    public sealed class PlayerConfig : ScriptableObject
    {
        [Header("이동")]
        [SerializeField, Min(0.1f), Tooltip("조이스틱을 끝까지 당겼을 때 속도 (m/s). 속도는 입력 크기에 비례")] float moveSpeed = 4f;
        [SerializeField, Min(1f), Tooltip("이동 방향으로 도는 속도 (도/초)")] float turnSpeed = 720f;
        [SerializeField, Range(0f, 1f), Tooltip("지금 안 씀 (옛: 입력 크기가 이 값 이상이면 뛰기 애니메이션)")] float runThreshold = 0.5f;
        [SerializeField, Min(0f), Tooltip("든 상자 · 도구 끝과 칸 경계 사이 최소 거리 (m). 벽 조각이 경계에서 안쪽으로 들어온 두께 (벽 0.18 · 창문 0.25)")] float wallClearance = 0.25f;

        [Header("운반")]
        [SerializeField, Min(1), Tooltip("기본 적재 수 (손으로 들기)")] int maxCarry = 3;
        [SerializeField, Min(0.01f), Tooltip("집기/내려놓기 간격 (초 / 1개)")] float pickInterval = 0.15f;

        [Header("상호작용")]
        [SerializeField, Min(0f), Tooltip("존 안에서 이만큼 가만히 있어야 상호작용 시작 (초, GDD 5.3)")] float interactionDelay = 0.5f;
        [SerializeField, Min(0f), Tooltip("내려놓기 ↔ 집기를 바꿀 때 쉬는 시간 (초, GDD 5.4). 플레이어만")] float transferSwitchCooldown = 0.5f;

        [Header("강화 (사장실 컴퓨터 `스탯` · 강화 창, 기본값 다음 단계부터)")]
        [SerializeField, Tooltip("힘 5단계 (M33-2): value = 손으로 드는 최대 상자 수, 1단계 = `maxCarry` `임시`")]
        PlayerUpgradeStep[] carrySteps =
        {
            new("2단계", 8, 300), new("3단계", 12, 1500), new("4단계", 16, 6000), new("5단계", 20, 20000),
        };
        [SerializeField, Tooltip("이동 속도 5단계 (M33-2): value = m/s `임시`")]
        PlayerUpgradeStep[] speedSteps =
        {
            new("2단계", 4.5f, 300), new("3단계", 5f, 1500), new("4단계", 5.5f, 6000), new("5단계", 6f, 20000),
        };
        [SerializeField, Tooltip("트럭 강화 (상차 · 하차 같은 표, 따로 삼 — M56-7): [0] 1단계 = 기본, [1]~ = 그 단계 비용. N단계는 센터 레벨 N에 열린다. value = 표시용 상자 수")]
        PlayerUpgradeStep[] truckSteps = { new("1단계", 20, 0), new("2단계", 30, 1200), new("3단계", 45, 4500), new("4단계", 60, 12000) };

        public PlayerUpgradeStep[] TruckSteps => truckSteps;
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
