using UnityEngine;

namespace APC.Data
{
    /// <summary>새 물류센터(NewGame) 값: 레일 · 기차 모델과 속도, 분류기 부품 값 · 속도. 에셋 = `Assets/Data/Castle/FullMapConfig_Castle`.</summary>
    [CreateAssetMenu(menuName = "APC/Data/Full Map Config", fileName = "FullMapConfig")]
    public sealed class FullMapConfig : ScriptableObject
    {
        [Header("레일 · 기차 모델 (나중에 이 칸만 바꿔 끼운다)")]
        [SerializeField, Tooltip("직선 1m: 원점 = 시작, +z로 뻗음")] GameObject railStraight;
        [SerializeField, Tooltip("90° 오른쪽 곡선, 반지름 3m: 원점 = 시작, +z로 들어가 +x로 나옴")] GameObject railCurve;

        public GameObject RailStraight => railStraight;
        public GameObject RailCurve => railCurve;

        [SerializeField, Tooltip("기관차: 원점 = 가운데 바닥, +z가 앞, 길이 2.2m")] GameObject trainEngine;
        [SerializeField, Tooltip("짐칸: 원점 = 가운데 바닥, 길이 2.2m, 바닥 높이 0.55m")] GameObject trainCar;

        public GameObject TrainEngine => trainEngine;
        public GameObject TrainCar => trainCar;

        [SerializeField, Tooltip("성 팔레트 재질 (구역 테두리 띠도 이 색을 쓴다)")] Material paletteMaterial;
        public Material PaletteMaterial => paletteMaterial;

        [Header("기차 `임시`")]
        [SerializeField, Tooltip("처음 짐칸 수 (칸마다 상자 8개)")] int trainCars = 4;
        [SerializeField, Tooltip("처음 속도 (m/s)")] float trainSpeed = 8f;
        [SerializeField, Min(1f), Tooltip("사람이 싣고 내리는 동안 기차가 기다려 주는 최대 시간 (초)")] float stationWait = 20f;

        public int TrainCars => trainCars;
        public float TrainSpeed => trainSpeed;
        public float StationWait => stationWait;

        [Header("분류기 부품 · 알바 `임시`")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("zonePrices"), Tooltip("분류기 강화 값 — 톱니바퀴(새 물류센터는 공짜) · 2단계 · 3단계")] int[] sorterPartPrices = { 400, 900, 1800 };
        public int[] SorterPartPrices => sorterPartPrices;
        [SerializeField, Tooltip("분류기 속도 배율 — 부품 0 · 1 · 2 · 3개 (`LandmarkSorter.perSecond`에 곱함)")] float[] sorterSteps = { 0.15f, 0.35f, 0.85f, 2f };
        public float[] SorterSteps => sorterSteps;

        [Header("냉동 · 온실 창고 `임시`")]
        [SerializeField, Range(0f, 0.5f), Tooltip("열린 창고마다 그 상자가 나오는 비율")] float annexShare = 0.2f;
        [SerializeField, Tooltip("창고를 거친 상자에 더 받는 비율")] float annexBonus = 0.5f;
        [SerializeField, Tooltip("냉동 상자 (분류 전, 파란 띠)")] GameObject coldBox;
        [SerializeField, Tooltip("온실 상자 (분류 전, 초록 띠)")] GameObject greenBox;

        [SerializeField, Tooltip("성 맵: 냉동 창고에서 나오는 상자 (비우면 4색 그대로)")] ItemDefinition coldItem;
        [SerializeField, Tooltip("성 맵: 온실에서 나오는 상자")] ItemDefinition warmItem;

        /// <summary>그 창고에서 나오는 한 가지 상자. 메인 분류기거나 4색 그대로인 맵은 null.</summary>
        public ItemDefinition AnnexItem(CargoBranch branch)
        {
            var item = branch switch { CargoBranch.Cold => coldItem, CargoBranch.Green => warmItem, _ => null };
            return item != null ? item : null; // 비운 직렬화 필드는 C# null이 아니다
        }

        public float AnnexBonus => annexBonus;
        public GameObject BoxModel(CargoBranch branch) => branch == CargoBranch.Cold ? coldBox : greenBox;

        /// <summary>분류 전 상자가 갈 분류기 (roll 0 ~ 1). 안 열린 창고 몫은 메인.</summary>
        public CargoBranch BranchFor(float roll, bool cold, bool green)
            => cold && roll < annexShare ? CargoBranch.Cold : green && roll >= annexShare && roll < annexShare * 2f ? CargoBranch.Green : CargoBranch.Main;
    }
}
