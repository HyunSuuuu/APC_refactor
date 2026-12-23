using APC.Logistics;
using UnityEngine;

namespace APC.Data
{
    /// <summary>전체 맵 프로토타입(NewGame) 값: 6 × 6 → 8 × 8 → 10 × 10, 상하차 상한. 설계 = `Document/Full_설계.md`.</summary>
    [CreateAssetMenu(menuName = "APC/Data/Full Map Config", fileName = "FullMapConfig")]
    public sealed class FullMapConfig : ScriptableObject
    {
        /// <summary>가장 넓을 때 한 변 (칸).</summary>
        public const int Size = 10;
        /// <summary>전체 맵의 레벨 (해금은 땅 단계와 돈으로만 — 옛 15레벨 것이 모두 열린 상태).</summary>
        public const int Level = 15;

        [SerializeField, Tooltip("하차 최대 개수 (땅 단계마다)")] int[] unloadCaps = { 2, 4, 6 };
        [SerializeField, Tooltip("상차 최대 개수 — 4색 합 (땅 단계마다)")] int[] loadCaps = { 4, 6, 8 };

        [SerializeField, Tooltip("메인 직무(하차 · 보관 · 상차)마다 최대 알바")] int mainStaff = 10;
        [SerializeField, Tooltip("냉동 · 온실이 열리면 창고마다 보관 · 상차에 더해지는 알바")] int annexStaff = 10;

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
        [SerializeField, Min(1f), Tooltip("역원이 나르는 동안 기차가 기다려 주는 최대 시간 (초)")] float stationWait = 12f;
        [SerializeField, Tooltip("역원 · 감시원 프리팹")] GameObject stationCrew;
        [SerializeField, Min(1), Tooltip("역마다 역원 수 (감시원 1명은 따로)")] int crewPerStation = 3;
        [SerializeField, Min(1), Tooltip("분류기 옆 역의 역원 수 — 분류기까지 나르는 몫")] int crewAtSorter = 8;
        [SerializeField, Min(1), Tooltip("알바 · 역원이 한 번에 드는 최대 상자 수 (지게차 제외)")] int staffCarry = 5;
        [SerializeField, Tooltip("역의 싣는 자리 · 내리는 자리 각각")] int stationCapacity = 60;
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
        public int CrewPerStation => crewPerStation;
        public int CrewAtSorter => crewAtSorter;
        public int StaffCarry => staffCarry;
        public int StationCapacity => stationCapacity;
        public int[] CarPrices => carPrices;
        public int[] TrainPrices => trainPrices;
        public int[] SpeedPrices => speedPrices;
        public Vector2Int[] DefaultRail => defaultRail;
        public StationSpot[] DefaultStations => defaultStations;

        [Header("냉동 · 온실 창고 `임시`")]
        [SerializeField] int coldPrice = 6000;
        [SerializeField] int greenPrice = 12000;
        [SerializeField, Range(0f, 0.5f), Tooltip("열린 창고마다 그 상자가 나오는 비율")] float annexShare = 0.2f;
        [SerializeField, Tooltip("창고를 거친 상자에 더 받는 비율")] float annexBonus = 0.5f;
        [SerializeField, Tooltip("창고 알바가 일감을 찾는 거리 (m, 창고 가운데에서)")] float annexWorkRange = 24f;
        [SerializeField, Tooltip("냉동 상자 (분류 전, 파란 띠)")] GameObject coldBox;
        [SerializeField, Tooltip("온실 상자 (분류 전, 초록 띠)")] GameObject greenBox;

        public float AnnexBonus => annexBonus;
        public float AnnexWorkRange => annexWorkRange;
        public int AnnexPrice(CargoBranch branch) => branch == CargoBranch.Cold ? coldPrice : greenPrice;
        public GameObject BoxModel(CargoBranch branch) => branch == CargoBranch.Cold ? coldBox : greenBox;

        /// <summary>분류 전 상자가 갈 분류기 (roll 0 ~ 1). 안 열린 창고 몫은 메인.</summary>
        public CargoBranch BranchFor(float roll, bool cold, bool green)
            => cold && roll < annexShare ? CargoBranch.Cold : green && roll >= annexShare && roll < annexShare * 2f ? CargoBranch.Green : CargoBranch.Main;

        /// <summary>같은 직무 중 rank번째(0부터) 알바가 맡는 곳: 메인 자리를 채우고 냉동 → 온실. 하차는 늘 메인.</summary>
        public CargoBranch StaffBranch(StaffRole role, int rank)
            => role is not (StaffRole.Sort or StaffRole.Pick) || rank < mainStaff ? CargoBranch.Main : rank < mainStaff + annexStaff ? CargoBranch.Cold : CargoBranch.Green;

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

        /// <summary>그 벽에 붙는 것의 최대 개수 (북 = 하차, 남 = 상차).</summary>
        public int DockCap(WallMount mount, int stage)
        {
            var caps = mount == WallMount.North ? unloadCaps : loadCaps;
            return caps[Mathf.Clamp(stage - 1, 0, caps.Length - 1)];
        }

        /// <summary>그 직무의 최대 알바. 냉동 · 온실이 열리면 보관 · 상차가 늘어난다. 분류는 랜드마크가 하므로 0.</summary>
        public int StaffCap(StaffRole role, bool cold, bool green) => role switch
        {
            StaffRole.Unload => mainStaff,
            StaffRole.Sort or StaffRole.Pick => mainStaff + (cold ? annexStaff : 0) + (green ? annexStaff : 0),
            _ => 0,
        };
    }
}
