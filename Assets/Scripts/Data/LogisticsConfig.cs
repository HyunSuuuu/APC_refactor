using UnityEngine;

namespace APC.Data
{
    /// <summary>물류 시설 수치 (GDD 7.1 ~ 7.6).</summary>
    [CreateAssetMenu(menuName = "APC/Data/Logistics Config", fileName = "LogisticsConfig")]
    public sealed class LogisticsConfig : ScriptableObject
    {
        [Header("보관")]
        [SerializeField, Min(1), Tooltip("하차 팔레트 용량 (하차 게이트마다 따로, GDD 7.2)")] int sharedStorageCapacity = 10;
        [SerializeField, Min(1f), Tooltip("하차 트럭에서 마지막으로 상자를 꺼낸 뒤(안 꺼냈으면 문이 열린 뒤) 이만큼(초) 지나면 남은 상자를 싣고 떠남 (M58)")] float inboundIdleSeconds = 60f;
        [SerializeField, Min(1), Tooltip("선반 1개 단계별 용량 [0] 1단계 ~ [3] 4단계 (GDD 7.4, M56-10 레벨디자인 v2)")] int[] shelfStageCapacities = { 30, 45, 65, 90 };

        [Header("넘침 — 선반 (GDD 7.6)")]
        [SerializeField, Range(0.5f, 1f), Tooltip("이만큼 차면 경고 — 선반 떨림 (더미는 상자 휘청)")] float overflowWarnRatio = 0.9f;
        [SerializeField, Min(0.5f), Tooltip("선반이 가득 찬 채 이만큼(초) 지나면 터져 상자가 모두 사라짐 → 수리 필요. 아래 `shelfOverfillRatio`가 1일 때만 (1보다 크면 확률 판정). 클수록 수리가 드묾 (`임시`)")] float overflowBurstDelay = 20f;
        [SerializeField, Min(1f), Tooltip("선반에 정량(용량)의 이 배까지 넣을 수 있음 — 정량까지는 안 터짐 (2026-12-12 사용자 1.5 `임시`). 1이면 정량까지만 들어가고, 가득 찬 채 `overflowBurstDelay`초면 터짐")] float shelfOverfillRatio = 1.5f;
        [SerializeField, Min(0.5f), Tooltip("선반이 정량을 넘은 동안 이 간격(초)마다 터질지 확률 판정 (2026-12-12 사용자 10 `임시`). 확률 = 넘친 양 ÷ (최대 − 정량) — 정량 30 · 최대 45에서 36개면 40%")] float shelfBurstRollInterval = 10f;
        [SerializeField, Tooltip("선반이 터질 때 연기 (VFX_WorkDust × 3)")] GameObject overflowSmoke;

        [Header("수리 — 선반 (GDD 7.6)")]
        [SerializeField, Min(0), Tooltip("터진 선반을 돈으로 바로 고치는 값")] int repairCost = 300;
        [SerializeField, Min(0.5f), Tooltip("직접 고치는 시간 (초) — 그동안 고치는 사람은 못 움직이고 packing 모션")] float repairSeconds = 60f;

        [Header("입고 트럭")]
        [SerializeField, Min(0.1f), Tooltip("나타난 자리에서 주차 칸까지 후진으로 들어오는 시간 (초)")] float truckReverseDuration = 2f;
        [SerializeField, Min(0.1f), Tooltip("주차 칸에서 앞으로 나가 사라지는 시간 (초)")] float truckLeaveDuration = 1.5f;
        [SerializeField, Min(0), Tooltip("하차 게이트마다 뒤에 줄 서는 최대 트럭 수 (M56-6 레벨디자인 v2 `트럭` 3)")] int inboundQueueSize = 3;
        [SerializeField, Min(1f), Tooltip("하차 트럭이 다 내리고 떠난 뒤 다시 오는 시간 (초) [0] 1단계 ~ [3] 4단계 (M56-6)")] float[] inboundReturnSeconds = { 520f, 480f, 480f, 460f };

        [Header("출고 트럭")]
        [SerializeField, Min(0.1f), Tooltip("나타난 자리에서 상차 칸까지 후진으로 들어오는 시간 (초, GDD 7.5)")] float outboundReverseDuration = 3f;
        [SerializeField, Min(0.1f), Tooltip("주문을 다 싣고 앞으로 나가 사라지는 시간 (초)")] float outboundLeaveDuration = 1.5f;
        [SerializeField, Min(0f), Tooltip("지금 안 씀 — 다음 트럭이 오기까지는 회사 설정의 `outboundReturnSeconds`")] float outboundRespawnDelay = 1f;

        [Header("연출")]
        [SerializeField, Min(0.05f), Tooltip("시설 생성 팝 (초)")] float facilityPopDuration = 0.4f;

        [Header("배치")]
        [SerializeField, Min(0f), Tooltip("길 막힘 검사 · 밀어내기에서 사람 반지름 (m)")] float walkerRadius = 0.4f;
        [SerializeField, Tooltip("배치 격자 · 미리보기 · 바닥 표시 재질 (정점 색 · 반투명, Sprites/Default)")] Material overlayMaterial;

        [Header("분류 · 트럭 단계 (GDD 7.1 · 7.3 · 7.5)")]
        [SerializeField, Min(1), Tooltip("분류기 입구 용량 — 차면 못 놓음 (M45-4, 50 임시)")] int scanPalletCapacity = 50;
        [SerializeField, Min(1), Tooltip("분류기 입구에 보이는 상자 최대 — 넘는 상자는 개수만 세고 안 보임. 더미(`SharedStorage.visibleMax`)에 값이 있으면 그것을 씀 (지금 분류기는 48)")] int scanTableVisibleMax = 30;
        [SerializeField, Min(1), Tooltip("분류기의 색 자리 1칸 용량 — 차면 그 색 분류만 멈춤 (M45-4, 25 임시)")] int sortPalletCapacity = 25;
        [SerializeField, Min(1), Tooltip("하차 트럭 싣고 오는 상자 수 [0] 1단계 ~ [3] 4단계 (M56-6 레벨디자인 v2 `트럭`)")] int[] normalTruckCapacity = { 30, 32, 36, 40 };
        [SerializeField, Min(0.05f), Tooltip("상차 트럭 상자 1개 싣는 시간 (초) [0] 1단계 ~ [3] 4단계 — 누가 넣든 트럭이 이 간격마다 1개만 받음 (M46-6 엑셀 1 · 0.8 · 0.6 · 0.4 → 2026-12-12 사용자 0.2초씩 빠르게 `임시`)")] float[] outboundLoadSeconds = { 0.8f, 0.6f, 0.4f, 0.2f };
        [SerializeField, Tooltip("하차 트럭 모델 — [0]만 씀 (M47-5: 흰색 트럭, 단계마다 모양은 같음)")] GameObject[] normalTruckModels = new GameObject[3];
        [SerializeField, Min(0f), Tooltip("지금 안 씀 (옛: 스캔 때 색 테이프가 붙는 간격, 초)")] float scanRevealInterval = 0.05f;
        [SerializeField, Tooltip("미분류 상자 모델 (무지 골판지, Prop/Box 임시)")] GameObject unsortedBoxModel;
        [SerializeField, Min(0.1f), Tooltip("미분류 상자 모델 크기 배율")] float unsortedBoxScale = 1.667f;
        [SerializeField, Tooltip("미분류 상자 윗면 '?' 표시 · 말풍선 글꼴 (한글)")] TMPro.TMP_FontAsset scanFont;
        [SerializeField, Tooltip("말풍선 배경 스프라이트 (알바 · 수리)")] Sprite scanBubbleSprite;
        [SerializeField, Min(0f), Tooltip("알바 말풍선 높이 (캐릭터 발 기준 m)")] float scanIndicatorHeight = 2.8f;

        public int GetNormalTruckCapacity(int truckStep) => normalTruckCapacity != null && normalTruckCapacity.Length > 0 ? normalTruckCapacity[Mathf.Clamp(truckStep, 0, normalTruckCapacity.Length - 1)] : 10;
        /// <summary>상차 트럭 단계(1 ~ 4) 상자 1개 싣는 시간 (초, M46-6).</summary>
        public float GetOutboundLoadSeconds(int stage) => outboundLoadSeconds[Mathf.Clamp(stage - 1, 0, outboundLoadSeconds.Length - 1)];
        public GameObject GetNormalTruckModel(int truckStep) => normalTruckModels != null && truckStep < normalTruckModels.Length ? normalTruckModels[truckStep] : null;
        public int GetShelfStageCapacity(int stage) => shelfStageCapacities[Mathf.Clamp(stage - 1, 0, shelfStageCapacities.Length - 1)];
        public float ScanRevealInterval => scanRevealInterval;
        public GameObject UnsortedBoxModel => unsortedBoxModel;

        [SerializeField, Tooltip("옛 모델(Art/Model/Prop_old)에 입힐 옛 팔레트 재질 (M_Prop_Old, M22). 비우면 모두 M_Prop")] Material legacyPropMaterial;
        public Material LegacyPropMaterial => legacyPropMaterial;
        public float UnsortedBoxScale => unsortedBoxScale;
        public TMPro.TMP_FontAsset ScanFont => scanFont;
        public Sprite ScanBubbleSprite => scanBubbleSprite;
        public float ScanIndicatorHeight => scanIndicatorHeight;
        public int ScanPalletCapacity => scanPalletCapacity;
        public int ScanTableVisibleMax => scanTableVisibleMax;
        public int SortPalletCapacity => sortPalletCapacity;

        public float WalkerRadius => walkerRadius;
        public Material OverlayMaterial => overlayMaterial;

        public int SharedStorageCapacity => sharedStorageCapacity;
        public float InboundIdleSeconds => inboundIdleSeconds;
        public float OverflowWarnRatio => overflowWarnRatio;
        public float OverflowBurstDelay => overflowBurstDelay;
        public float ShelfOverfillRatio => shelfOverfillRatio;
        public float ShelfBurstRollInterval => shelfBurstRollInterval;
        public ParticleSystem OverflowSmoke => overflowSmoke != null ? overflowSmoke.GetComponent<ParticleSystem>() : null; // 필드는 GameObject 그대로 — 타입을 바꾸면 연결이 끊긴다
        public int RepairCost => repairCost;
        public float RepairSeconds => repairSeconds;
        public float TruckReverseDuration => truckReverseDuration;
        public float TruckLeaveDuration => truckLeaveDuration;
        public int InboundQueueSize => inboundQueueSize;
        /// <summary>하차 트럭 단계(1 ~ 4) 돌아오는 시간 (초, M56-6).</summary>
        public float GetInboundReturn(int stage) => inboundReturnSeconds[Mathf.Clamp(stage - 1, 0, inboundReturnSeconds.Length - 1)];
        public float OutboundReverseDuration => outboundReverseDuration;
        public float OutboundLeaveDuration => outboundLeaveDuration;
        public float OutboundRespawnDelay => outboundRespawnDelay;
        public float FacilityPopDuration => facilityPopDuration;
    }
}
