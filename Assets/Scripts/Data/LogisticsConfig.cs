using UnityEngine;

namespace APC.Data
{
    /// <summary>물류 시설 수치 (GDD 6.2, 7.1~7.3).</summary>
    [CreateAssetMenu(menuName = "APC/Data/Logistics Config", fileName = "LogisticsConfig")]
    public sealed class LogisticsConfig : ScriptableObject
    {
        [Header("보관")]
        [SerializeField, Min(1), Tooltip("하차 칸 상자 두는 공간(하차 팔레트) 용량 (하차 칸마다 따로, 엑셀 10)")] int sharedStorageCapacity = 10;
        [SerializeField, Min(1f), Tooltip("하차 트럭에서 마지막으로 상자를 꺼낸 뒤(안 꺼냈으면 문이 열린 뒤) 이만큼(초) 지나면 남은 상자를 싣고 떠남 (M58)")] float inboundIdleSeconds = 60f;
        [SerializeField, Min(1), Tooltip("보관 구역 하나 용량 (선반 4개 통합, GDD 7.4 M20-2, 1단계 24). 팔레트 랙은 ShelfSlot.capacity")] int shelfCapacity = 24;
        [SerializeField, Min(0), Tooltip("선반 단계마다 모델 1개당 늘어나는 칸 (GDD 7.4) → 구역 24 · 32 · 40, 랙 16 · 24 · 32")] int shelfStageStepPerModel = 2;
        [SerializeField, Min(1), Tooltip("선반 1개 단계별 용량 [0] 1단계 ~ [3] 4단계 (M56-10 레벨디자인 v2 30 · 45 · 65 · 90, 옛 M46-8 60). 칸 수가 정해진 랙(ShelfSlot.capacity)은 옛 공식")] int[] shelfStageCapacities = { 30, 45, 65, 90 };

        [Header("넘침 (2026-12-09 임시)")]
        [SerializeField, Range(0.5f, 1f), Tooltip("이만큼 차면 경고 — 파레트 상자 휘청 · 선반 떨림")] float overflowWarnRatio = 0.9f;
        [SerializeField, Min(0.5f), Tooltip("파레트(하차 팔레트 빼고 — 분류 작업대 · 상차 등): 가득 찬 채 이만큼(초) 지나면 상자가 넘어져 모두 사라짐 → 수리 필요 (선반 · 하차 팔레트는 아래 확률 판정). 클수록 수리가 드묾 (2026-12-12 5 → 20 `임시`)")] float overflowBurstDelay = 20f;
        [SerializeField, Min(1f), Tooltip("선반 · 하차 팔레트에 정량(용량)의 이 배까지 넣을 수 있음 — 정량까지는 안 터짐 (2026-12-12 사용자 1.5 `임시`, 하차 팔레트도 같은 날). 다른 파레트는 정량까지")] float shelfOverfillRatio = 1.5f;
        [SerializeField, Min(0.5f), Tooltip("선반 · 하차 팔레트가 정량을 넘은 동안 이 간격(초)마다 터질지 확률 판정 (2026-12-12 사용자 10 `임시`). 확률 = 넘친 양 ÷ (최대 − 정량) — 정량 30 · 최대 45에서 36개면 40%")] float shelfBurstRollInterval = 10f;
        [SerializeField, Tooltip("선반이 터질 때 연기 (VFX_WorkDust × 3)")] GameObject overflowSmoke;

        [Header("수리 (2026-12-10 임시)")]
        [SerializeField, Min(0), Tooltip("터진 파레트 · 선반을 돈으로 바로 고치는 값")] int repairCost = 300;
        [SerializeField, Min(0.5f), Tooltip("직접 고치는 시간 (초) — 그동안 고치는 사람은 못 움직이고 packing 모션")] float repairSeconds = 60f;

        [Header("입고 트럭")]
        [SerializeField, Min(0.1f), Tooltip("나타난 자리에서 주차 칸까지 후진으로 들어오는 시간 (초)")] float truckReverseDuration = 2f;
        [SerializeField, Min(0.1f), Tooltip("주차 칸에서 앞으로 나가 사라지는 시간 (초)")] float truckLeaveDuration = 1.5f;
        [SerializeField, Min(0), Tooltip("하차장마다 뒤에 줄 서는 최대 트럭 수 (M56-6 레벨디자인 v2 `트럭` 3)")] int inboundQueueSize = 3;
        [SerializeField, Min(1f), Tooltip("하차 트럭이 다 내리고 떠난 뒤 다시 오는 시간 (초) [0] 1단계 ~ [3] 4단계 (M56-6)")] float[] inboundReturnSeconds = { 520f, 480f, 480f, 460f };

        [Header("출고 트럭")]
        [SerializeField, Min(0.1f), Tooltip("나타난 자리에서 상차 칸까지 후진으로 들어오는 시간 (초, GDD 7.5)")] float outboundReverseDuration = 3f;
        [SerializeField, Min(0.1f), Tooltip("주문을 다 싣고 앞으로 나가 사라지는 시간 (초)")] float outboundLeaveDuration = 1.5f;
        [SerializeField, Min(0f), Tooltip("트럭이 출발하고 다음 주문의 트럭이 들어오기까지 (초)")] float outboundRespawnDelay = 1f;

        [Header("연출")]
        [SerializeField, Min(0.05f), Tooltip("시설 생성 팝 (초)")] float facilityPopDuration = 0.4f;

        [Header("배치")]
        [SerializeField, Min(0f), Tooltip("길 막힘 검사 · 밀어내기에서 사람 반지름 (m)")] float walkerRadius = 0.4f;
        [SerializeField, Tooltip("배치 격자 · 미리보기 · 바닥 표시 재질 (정점 색 · 반투명, Sprites/Default)")] Material overlayMaterial;

        [Header("하차 스캔 (GDD 6.2 · 7.2a, M17-4)")]
        [SerializeField, Min(1), Tooltip("분류 대기 칸(분류기 투입구) 용량 — 차면 못 놓음 (M45-4, 50 임시)")] int scanPalletCapacity = 50;
        [SerializeField, Min(1), Tooltip("분류 테이블에 보이는 상자 최대 — 오른쪽 빈 판에 한 줄로 쌓여, 넘는 상자는 개수만 세고 안 보임 (2026-12-13 사용자, 30 임시)")] int scanTableVisibleMax = 30;
        [SerializeField, Min(1), Tooltip("색 칸 1칸 용량 — 차면 그 색 분류만 멈춤 (M45-4, 25 임시)")] int sortPalletCapacity = 25;
        [SerializeField, Min(1), Tooltip("하차 트럭 싣고 오는 상자 수 [0] 1단계 ~ [3] 4단계 (M56-6 레벨디자인 v2 `트럭`)")] int[] normalTruckCapacity = { 30, 32, 36, 40 };
        [SerializeField, Min(0.05f), Tooltip("상차 트럭 상자 1개 싣는 시간 (초) [0] 1단계 ~ [3] 4단계 — 누가 넣든 트럭이 이 간격마다 1개만 받음 (M46-6 엑셀 1 · 0.8 · 0.6 · 0.4 → 2026-12-12 사용자 0.2초씩 빠르게 `임시`)")] float[] outboundLoadSeconds = { 0.8f, 0.6f, 0.4f, 0.2f };
        [SerializeField, Tooltip("하차 트럭 모델 [0] (M47-5: 흰색 `Prop_2/Truck_White_Level2`, 하차 트럭은 단계 없음). [1] · [2]는 안 씀")] GameObject[] normalTruckModels = new GameObject[3];
        [SerializeField, Min(0f), Tooltip("스캔 완료 때 상자마다 색 테이프가 붙는 연출 간격 (초, GDD 7.3 임시)")] float scanRevealInterval = 0.05f;
        [SerializeField, Tooltip("미분류 상자 모델 (무지 골판지, Prop/Box 임시)")] GameObject unsortedBoxModel;
        [SerializeField, Min(0.1f), Tooltip("미분류 상자 모델 크기 배율")] float unsortedBoxScale = 1.667f;
        [SerializeField, Tooltip("미분류 상자 윗면 '?' 표시 · 스캔 말풍선 글꼴 (한글)")] TMPro.TMP_FontAsset scanFont;
        [SerializeField, Tooltip("스캔 말풍선 배경 스프라이트")] Sprite scanBubbleSprite;
        [SerializeField, Min(0f), Tooltip("스캔 게이지 · 말풍선 높이 (캐릭터 발 기준 m)")] float scanIndicatorHeight = 2.8f;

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
        public int ShelfCapacity => shelfCapacity;
        public int ShelfStageStepPerModel => shelfStageStepPerModel;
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
