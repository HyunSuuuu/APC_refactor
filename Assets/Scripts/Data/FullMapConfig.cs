using UnityEngine;

namespace APC.Data
{
    /// <summary>큰 냉장고 · 온장고 둘레에 놓는 작업대 한 종류.</summary>
    [System.Serializable]
    public sealed class WebBench
    {
        public StationKind kind;
        [Tooltip("하나 더 사는 값 (공짜 하나 다음부터 차례로, 넘으면 마지막 값)")] public int[] prices;
        [Tooltip("성 단계(1 ~ 3)마다 최대 대수, 공짜 하나 포함")] public int[] most;

        public int PriceAfter(int owned) => prices[Mathf.Clamp(owned - 1, 0, prices.Length - 1)];
        public int Most(int stage) => most[Mathf.Clamp(stage - 1, 0, most.Length - 1)];
    }

    /// <summary>전체 맵 프로토타입(NewGame) 값: 6 × 6 → 8 × 8 → 10 × 10, 상하차 상한. GDD 13.1.</summary>
    [CreateAssetMenu(menuName = "APC/Data/Full Map Config", fileName = "FullMapConfig")]
    public sealed class FullMapConfig : ScriptableObject
    {
        /// <summary>가장 넓을 때 한 변 (칸).</summary>
        public const int Size = 10;
        /// <summary>전체 맵의 레벨 (해금은 땅 단계와 돈으로만 — 옛 15레벨 것이 모두 열린 상태).</summary>
        public const int Level = 15;

        [SerializeField, Tooltip("성이 땅을 키우는 맵 (NewGame, 2026-12-23): 3 × 4 → 6 × 6 → 10 × 10, 단계마다 정해진 배치(`CastleStages`). 끄면 옛 6 × 6 시작 (NewGame_Teams)")] bool castle;
        public bool Castle => castle;

        [SerializeField, Tooltip("하차 최대 개수 (땅 단계마다)")] int[] unloadCaps = { 2, 4, 6 };
        [SerializeField, Tooltip("상차 최대 개수 — 4색 합 (땅 단계마다)")] int[] loadCaps = { 4, 6, 8 };

        [SerializeField, Tooltip("메인 직무(하차 · 보관 · 상차)마다 최대 알바")] int mainStaff = 10;
        [SerializeField, Tooltip("냉동 · 온실이 열리면 창고마다 보관 · 상차에 더해지는 알바")] int annexStaff = 10;
        [SerializeField, Tooltip("온실이 열리면 하차에 더해지는 알바 (성 맵 하차 20명, Full_설계 2.1)")] int lateUnloadStaff;

        [Header("레일 · 기차 모델 (나중에 이 칸만 바꿔 끼운다)")]
        [SerializeField, Tooltip("직선 1m: 원점 = 시작, +z로 뻗음")] GameObject railStraight;
        [SerializeField, Tooltip("90° 오른쪽 곡선, 반지름 3m: 원점 = 시작, +z로 들어가 +x로 나옴")] GameObject railCurve;

        public GameObject RailStraight => railStraight;
        public GameObject RailCurve => railCurve;

        [SerializeField, Tooltip("기관차: 원점 = 가운데 바닥, +z가 앞, 길이 2.2m")] GameObject trainEngine;
        [SerializeField, Tooltip("짐칸: 원점 = 가운데 바닥, 길이 2.2m, 바닥 높이 0.55m")] GameObject trainCar;

        public GameObject TrainEngine => trainEngine;
        public GameObject TrainCar => trainCar;

        [SerializeField, Tooltip("[최종 형태] 적재함 가운데 랜드마크 (모습과 충돌체만): 원점 = 가운데 바닥")] GameObject shelfLandmark;

        public GameObject ShelfLandmark => shelfLandmark;

        [SerializeField, Tooltip("성 팔레트 재질 (구역 테두리 띠도 이 색을 쓴다)")] Material paletteMaterial;
        public Material PaletteMaterial => paletteMaterial;

        /// <summary>기차가 열릴 때 놓이는 역 자리.</summary>
        [System.Serializable]
        public struct StationSpot
        {
            public Vector3 at;
            public float yaw;
        }

        [Header("기차 `임시`")]
        [SerializeField] int trainUnlockPrice = 2000;
        [SerializeField, Tooltip("처음 짐칸 수 (칸마다 상자 8개)")] int trainCars = 4;
        [SerializeField, Tooltip("처음 속도 (m/s)")] float trainSpeed = 8f;
        [SerializeField, Min(1f), Tooltip("사람이 싣고 내리는 동안 기차가 기다려 주는 최대 시간 (초)")] float stationWait = 20f;
        [SerializeField, Tooltip("역원 프리팹 (깃발)")] GameObject stationCrew;
        [SerializeField, Min(1), Tooltip("알바가 한 번에 드는 최대 상자 수 (지게차 제외)")] int staffCarry = 5;
        [SerializeField, Tooltip("짐칸 +1 값 (최대 6칸)")] int[] carPrices = { 500, 900 };
        [SerializeField, Tooltip("기차 +1 값 (최대 4대)")] int[] trainPrices = { 1500, 3000, 5000 };
        [SerializeField, Tooltip("속도 +1m/s 값 (최대 11)")] int[] speedPrices = { 600, 1000, 1600 };
        [SerializeField, Tooltip("열릴 때 깔리는 고리 모서리 (x, z)")] Vector2Int[] defaultRail = { new(40, -28), new(75, -28), new(75, -65), new(82, -65), new(82, -80), new(46, -80), new(46, -72), new(40, -72) };
        [SerializeField, Tooltip("열릴 때 놓이는 역 (북 · 분류기 · 남)")] StationSpot[] defaultStations;

        public int TrainUnlockPrice => trainUnlockPrice;
        public int TrainCars => trainCars;
        public float TrainSpeed => trainSpeed;
        public float StationWait => stationWait;
        public GameObject StationCrew => stationCrew;
        /// <summary>알바가 한 번에 드는 수. 성 맵은 교육장 단계(trained)만큼 는다 — 단계는 `Site.CastleWorks`가 지닌다 (R15: 데이터 층이 게임 층을 읽지 않게, 원본 ZoneBuilding 정적 단계).</summary>
        public int StaffCarryAt(int trained) => castle ? Mathf.Min(staffCarry, untrainedCarry + trained) : staffCarry;
        public int[] CarPrices => carPrices;

        [Header("휴식 공간 · 알바 교육장 · 설비 수리소 `임시`")]
        [SerializeField, Tooltip("건물 강화 값 (단계마다)")] int[] zonePrices = { 400, 900, 1800 };
        [SerializeField, Min(1), Tooltip("교육 전 알바가 한 번에 드는 수 (교육 1단계마다 +1)")] int untrainedCarry = 2;
        [SerializeField, Tooltip("휴식 1단계마다 알바 이동 속도")] float restSpeed = 0.15f;
        [SerializeField, Tooltip("수리 1단계마다 분류 속도")] float workshopSpeed = 0.25f;
        public int[] ZonePrices => zonePrices;
        public int UntrainedCarry => untrainedCarry;
        public float RestSpeed => restSpeed;
        public float WorkshopSpeed => workshopSpeed;
        [SerializeField, Tooltip("성 맵: 분류기 속도 배율 — 부품 0 · 1 · 2 · 3개 (`LandmarkSorter.perSecond`에 곱함)")] float[] sorterSteps = { 0.15f, 0.35f, 0.85f, 2f };
        [SerializeField, Tooltip("기차 부품 1개마다 속도 (m/s)")] float trainSpeedStep = 1f;
        public float[] SorterSteps => sorterSteps;
        public float TrainSpeedStep => trainSpeedStep;
        public int[] TrainPrices => trainPrices;
        public int[] SpeedPrices => speedPrices;
        public Vector2Int[] DefaultRail => defaultRail;
        public StationSpot[] DefaultStations => defaultStations;

        [Header("냉동 · 온실 창고 `임시`")]
        [SerializeField] int coldPrice = 6000;
        [SerializeField] int greenPrice = 12000;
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

        [Header("큰 냉장고 · 온장고 작업장 (성 맵) `임시`")]
        [SerializeField, Min(0), Tooltip("작업장마다 작업대 알바 최대 (0 = 작업장이 없는 맵)")] int webStaff;
        [SerializeField, Tooltip("작업장마다 두는 작업대 — 종류마다 하나는 건물을 열 때 공짜, 더는 건물 앞 발판에서 산다")] WebBench[] webBenches =
        {
            new() { kind = StationKind.Open, prices = new[] { 1500 }, most = new[] { 1, 2, 2 } },
            new() { kind = StationKind.Pack, prices = new[] { 600, 1000, 2200, 3000 }, most = new[] { 1, 3, 5 } },
        };
        [SerializeField, Tooltip("작업대 하나를 건물과 벨트로 잇는 값")] int webBeltPrice = 800;
        public int WebStaff => webStaff;
        public WebBench[] WebBenches => webBenches;
        public int WebBeltPrice => webBeltPrice;

        public float AnnexBonus => annexBonus;
        public int AnnexPrice(CargoBranch branch) => branch == CargoBranch.Cold ? coldPrice : greenPrice;
        public GameObject BoxModel(CargoBranch branch) => branch == CargoBranch.Cold ? coldBox : greenBox;

        /// <summary>분류 전 상자가 갈 분류기 (roll 0 ~ 1). 안 열린 창고 몫은 메인.</summary>
        public CargoBranch BranchFor(float roll, bool cold, bool green)
            => cold && roll < annexShare ? CargoBranch.Cold : green && roll >= annexShare && roll < annexShare * 2f ? CargoBranch.Green : CargoBranch.Main;

        /// <summary>칸(1 ~ 10)이 열리는 땅 단계: 3 ~ 8 = 1, 2 · 9 = 2, 1 · 10 = 3.</summary>
        public static int StageOfCell(int row, int column)
        {
            var edge = Mathf.Min(Mathf.Min(row, column), Size + 1 - Mathf.Max(row, column)); // 바깥 끝에서 몇 번째 줄 (1 = 맨 끝)
            return Mathf.Clamp(4 - edge, 1, 3);
        }

        /// <summary>몸체가 구역에 일부만 들어와 있다 — 그 구역을 옮기면 겹치거나 따로 논다.</summary>
        public static bool StraddlesZone(Rect body, Rect zone)
            => body.xMin < zone.xMax - 0.01f && body.xMax > zone.xMin + 0.01f && body.yMin < zone.yMax - 0.01f && body.yMax > zone.yMin + 0.01f
               && (body.xMin < zone.xMin - 0.01f || body.xMax > zone.xMax + 0.01f || body.yMin < zone.yMin - 0.01f || body.yMax > zone.yMax + 0.01f);

        /// <summary>그 벽에 붙는 것의 최대 개수 (북 · 서 = 하차, 남 · 동 = 상차).</summary>
        public int DockCap(WallMount mount, int stage)
        {
            var caps = mount is WallMount.North or WallMount.Left ? unloadCaps : loadCaps;
            return caps[Mathf.Clamp(stage - 1, 0, caps.Length - 1)];
        }

        /// <summary>그 직무의 최대 알바. 냉동 · 온실이 열리면 보관 · 상차가 늘어난다. 분류는 랜드마크가 하므로 0.</summary>
        public int StaffCap(StaffRole role, bool cold, bool green) => role switch
        {
            StaffRole.Unload => mainStaff + (green ? lateUnloadStaff : 0),
            StaffRole.Sort or StaffRole.Pick => mainStaff + (cold ? annexStaff : 0) + (green ? annexStaff : 0),
            StaffRole.Fresh => (cold ? webStaff : 0) + (green ? webStaff : 0), // 작업장마다
            _ => 0,
        };
    }
}
