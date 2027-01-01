using UnityEngine;

namespace APC.Data
{
    /// <summary>레일 · 기차 모델과 속도, 분류기 부품 값 · 속도. 에셋 = `Assets/Data/Castle/FullMapConfig_Castle`.</summary>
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
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("zonePrices"), Tooltip("분류기 강화 값 — 톱니바퀴(공짜) · 2단계 · 3단계")] int[] sorterPartPrices = { 400, 900, 1800 };
        public int[] SorterPartPrices => sorterPartPrices;
        [SerializeField, Tooltip("분류기 속도 배율 — 부품 0 · 1 · 2 · 3개 (`LandmarkSorter.perSecond`에 곱함)")] float[] sorterSteps = { 0.15f, 0.35f, 0.85f, 2f };
        public float[] SorterSteps => sorterSteps;
    }
}
