using UnityEngine;

namespace APC.Data
{
    /// <summary>
    /// 새 물류센터(`NewGame`) 설정 (N0-4, GDD v0.5). `GameDatabase_Castle`만 가리킨다 — 옛 Game · 시안 씬은 null.
    /// 건물 · 센터 레벨은 CSV 표, 나머지 값은 여기.
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Center Config", fileName = "CenterConfig")]
    public sealed class CenterConfig : ScriptableObject
    {
        [Header("표 (CSV에서 고친다)")]
        [SerializeField] CenterBuildingTable buildings;
        [SerializeField] CenterLevelTable levels;
        [SerializeField, Tooltip("가득 찬 센터 배치 ([최종 형태])")] CenterLayoutTable layout;

        [Header("크기")]
        [SerializeField, Tooltip("건물 · 대포 · 캐릭터 · 차량의 겉모습 크기. 이 에셋을 더블클릭해서 고친다")] CenterSizeConfig sizes;

        [Header("시작 화면 (GDD 12.1 · 15.2)")]
        [SerializeField, Tooltip("켤 때 시작 화면(로그인 · 다운로드 모양)을 보인다. 끄면 바로 게임")] bool startScreen = true;
        [SerializeField, Min(1), Tooltip("다운로드 확인창에 적는 크기 (MB, 진짜로 받지는 않는다) `임시`")] int downloadMegabytes = 120;
        [SerializeField, Tooltip("[로그인] 뒤에 다운로드 확인창을 띄운다. 받을 리소스가 생기면 켠다 (2026-12-29 사용자: 안 씀)")] bool askDownload;

        [Header("시작 (GDD 4.5 · 8.1)")]
        [SerializeField, Min(0), Tooltip("바닥에 놓인 시작 돈 (₩)")] int startingCash = 1200;
        [SerializeField, Range(0, 23), Tooltip("첫날이 시작하는 시각 (시, 0 ~ 23) `임시`")] int firstDayHour = 6;
        [SerializeField, Tooltip("바닥에 떨어진 돈 다발 1개 모형 (재질은 GPU Instancing을 켜 둔다)")] GameObject cashBundle;
        [SerializeField, Tooltip("잠긴 구역 위에 떠서 도는 자물쇠 모형")] GameObject lockModel;
        [SerializeField, Min(0), Tooltip("잠긴 구역을 여는 값 (₩, 나눠 낸다)")] int lockedAreaPrice = 400;

        [Header("판매 (GDD 4.4)")]
        [SerializeField, Range(0f, 1f), Tooltip("팔 때 돌려받는 비율 (마지막에 산 값 기준)")] float sellRate = 0.5f;

        [Header("알바 (GDD 10.1)")]
        [SerializeField, Min(1), Tooltip("고용할 수 있는 최대 인원 `임시`")] int staffMax = 100;

        [Header("스트레스 (GDD 10.5)")]
        [SerializeField, Range(0.1f, 1f), Tooltip("지쳤는데 쉴 자리가 없을 때 걷기 · 일 속도 배율 `임시`")] float tiredPace = 0.5f;
        [SerializeField, Min(0f), Tooltip("카페가 있으면 쉴 때 회복 +비율 `임시`")] float cafeRecover = 0.5f;
        [SerializeField, Range(0f, 1f), Tooltip("놀이터가 있으면 스트레스가 쌓이는 속도 −비율 `임시`")] float playgroundRelief = 0.3f;

        [Header("수리소 (GDD 7.6)")]
        [SerializeField, Min(0f), Tooltip("작업대가 있으면 수리 속도 +비율 `임시`")] float workbenchRepair = 0.5f;
        [SerializeField, Min(0f), Tooltip("크레인이 있으면 수리 속도 +비율 (작업대와 더한다) `임시`")] float craneRepair = 1f;

        [Header("교육 (GDD 10.6)")]
        [SerializeField, Min(0f), Tooltip("한 번 교육하는 시간 (초)")] float trainingSeconds = 30f;
        [SerializeField, Min(0), Tooltip("교육비 = 이 값 × 지금 단계 (₩)")] int trainingPricePerStep = 200;

        [Header("랩핑 (GDD 7.7)")]
        [SerializeField, Min(1), Tooltip("래핑 박스 1개에 묶는 상자 수")] int wrapBoxes = 4;
        [SerializeField, Min(1), Tooltip("래핑 박스 1개가 손에서 차지하는 칸")] int wrapHandSlots = 2;
        [SerializeField, Min(0f), Tooltip("래핑 박스 1개를 묶는 시간 (초)")] float wrapSeconds = 2f;
        [SerializeField, Tooltip("래핑 박스 모형 — 이름에 bottom이 든 조각이 상자 색")] GameObject wrapBoxModel;
        [SerializeField, Min(1), Tooltip("완성 자리에 색마다 쌓는 수")] int wrapDoneMax = 10;

        [Header("화면")]
        [SerializeField, Tooltip("잔디 바닥(`M_Lawn`) 끝 바깥 색 — 10 × 10을 멀리서 보면 화면 구석에 나온다. 잔디가 화면에 찍히는 색과 같아야 이음매가 안 보인다 `임시`")] Color lawnColor = new Color32(193, 219, 127, 255);
        [SerializeField, Tooltip("곡면 렌더링 시험 (땅이 둥글게 휘어 보임). 이 에셋을 더블클릭해서 고친다. 비우면 안 씀")] CurvedWorldConfig curved;

        public CenterBuildingTable Buildings => buildings;
        public CenterLevelTable Levels => levels;
        public CenterLayoutTable Layout => layout;
        public CenterSizeConfig Sizes => sizes;
        public CurvedWorldConfig Curved => curved;
        public bool StartScreen => startScreen;
        public int DownloadMegabytes => downloadMegabytes;
        public bool AskDownload => askDownload;
        public int StartingCash => startingCash;
        public int FirstDayHour => firstDayHour;
        public GameObject CashBundle => cashBundle;
        public GameObject LockModel => lockModel;
        public int LockedAreaPrice => lockedAreaPrice;
        public float SellRate => sellRate;
        public int StaffMax => staffMax;
        public float TiredPace => tiredPace;
        public float CafeRecover => cafeRecover;
        public float PlaygroundRelief => playgroundRelief;
        public float WorkbenchRepair => workbenchRepair;
        public float CraneRepair => craneRepair;
        public float TrainingSeconds => trainingSeconds;
        public int TrainingPricePerStep => trainingPricePerStep;
        public int WrapBoxes => wrapBoxes;
        public int WrapHandSlots => wrapHandSlots;
        public float WrapSeconds => wrapSeconds;
        public GameObject WrapBoxModel => wrapBoxModel;
        public int WrapDoneMax => wrapDoneMax;
        public Color LawnColor => lawnColor;
    }
}
