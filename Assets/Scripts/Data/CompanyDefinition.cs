using System.Collections.Generic;
using UnityEngine;

namespace APC.Data
{
    /// <summary>회사 (GDD 6.1, 6.3). 회사 1곳 = 품목 1종. 입고 시작 레벨이 되면 자동으로 들어온다 (계약 없음).</summary>
    [CreateAssetMenu(menuName = "APC/Data/Company", fileName = "Company_")]
    public sealed class CompanyDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("회사 ID (예: A) — 세이브 · 표에서 이 값으로 찾음")] string id;
        [SerializeField, Tooltip("화면에 보이는 회사 이름")] string displayName;
        [SerializeField, Min(1), Tooltip("입고 시작 레벨. 이 레벨이 되면 입고 · 주문 가중치에 자동으로 들어간다")] int unlockLevel = 1;
        [SerializeField, Min(0), Tooltip("입고 트럭 · 주문 회사를 고르는 가중치 (GDD 6.1). 입고 중인 회사끼리 비율로 나눈다")] int weight = 100;
        [SerializeField, Tooltip("대형 화물 회사 (지게차 전용, GDD 5.1 · M11-8). 지금은 표시만")] bool isLarge;
        [SerializeField, Tooltip("이 회사 품목 (1종)")] List<ItemDefinition> items = new();
        [SerializeField, Min(1), Tooltip("하차 트럭 1대 상자 수 (1단계, GDD 6.2)")] int inboundTruckCapacity = 8;
        [SerializeField, Min(1), Tooltip("하차 트럭 2단계 상자 수 (B책상에서 산 뒤, GDD 7.1). 보라 = 1단계와 같게")] int inboundTruckCapacityStage2 = 15;
        [SerializeField, Min(1), Tooltip("하차 트럭 3단계 상자 수 (GDD 7.1). 보라 = 1단계와 같게")] int inboundTruckCapacityStage3 = 20;
        [SerializeField, Tooltip("상차 트럭 모델 [0] 1단계 ~ [3] 4단계 (M47-5: 1 · 2 = `Prop_2/Truck_<색>_Level1 · 2`, 3 · 4 = Level2 그대로 (2026-12-13)). 비우면 프리팹 기본 모델")] GameObject[] truckModels = new GameObject[4];
        [SerializeField, Min(0), Tooltip("단가: 출고 상자 1개당 현금 (GDD 6.1, 8.5). 출발 순간 실린 상자 수 × 이 값")] int contractUnitPrice = 10;
        [SerializeField, Min(1), Tooltip("상차 트럭 싣는 수 [0] 1단계 ~ [3] 4단계 (M46-5 레벨디자인 엑셀 `트럭`)")] int[] outboundCapacity = { 20, 25, 30, 40 };
        [SerializeField, Min(1f), Tooltip("상차 트럭 돌아오는 시간 (초) [0] 1단계 ~ [3] 4단계 (M46-5)")] float[] outboundReturnSeconds = { 30f, 25f, 20f, 15f };
        [SerializeField, Tooltip("이 회사 선반이 생기는 선반 구역 = SiteLayout 배치 id (예: StoreA1 = A보관, StoreB = B보관). 거기 자리가 없으면 아무 빈 자리. 비우면 아무 빈 자리 (M11-5 선반 모듈 전 임시)")]
        string shelfAreaId;

        public string Id => id;
        public string DisplayName => displayName;
        public int UnlockLevel => unlockLevel;
        public int Weight => weight;
        public bool IsLarge => isLarge;
        public List<ItemDefinition> Items => items; // 읽기만 한다 — 구체 타입은 GetCompanyOf foreach 박싱을 없애려고 (알바 판단마다, 2026-11-25)
        public int InboundTruckCapacity => inboundTruckCapacity;

        /// <summary>상차 트럭 단계(0 ~ 3)의 모델. 없으면 null.</summary>
        public GameObject GetTruckModel(int truckStep) => truckModels != null && truckStep < truckModels.Length ? truckModels[truckStep] : null;

        /// <summary>트럭 단계(0 · 1 · 2)의 상자 수.</summary>
        public int GetInboundCapacity(int truckStep) => truckStep switch { 0 => inboundTruckCapacity, 1 => inboundTruckCapacityStage2, _ => inboundTruckCapacityStage3 };
        public int ContractUnitPrice => contractUnitPrice;

        /// <summary>상차 트럭 단계(1 ~ 4) 싣는 수 (M46-5). 단계 0(트럭 없음)은 1단계로.</summary>
        public int GetOutboundCapacity(int stage) => outboundCapacity[Mathf.Clamp(stage - 1, 0, outboundCapacity.Length - 1)];

        /// <summary>상차 트럭 단계(1 ~ 4) 돌아오는 시간 (초, M46-5) = 떠난 뒤 다음 트럭이 오기까지.</summary>
        public float GetOutboundReturn(int stage) => outboundReturnSeconds[Mathf.Clamp(stage - 1, 0, outboundReturnSeconds.Length - 1)];
        public string ShelfAreaId => shelfAreaId;
    }
}
