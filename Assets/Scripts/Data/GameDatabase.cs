using System.Collections.Generic;
using UnityEngine;

namespace APC.Data
{
    /// <summary>모든 데이터 테이블의 진입점. GameManager가 이 에셋 하나만 참조한다.</summary>
    [CreateAssetMenu(menuName = "APC/Data/Game Database", fileName = "GameDatabase")]
    public sealed class GameDatabase : ScriptableObject
    {
        [Header("설정 파일 목차 — 연결만, 바꾸지 않음")]
        [SerializeField] List<CompanyDefinition> companies = new();
        [SerializeField] LevelTable levels;
        [SerializeField] EconomyConfig economy;
        [SerializeField] OrderRules orders;
        [SerializeField] SiteLayout site;
        [SerializeField] StaffRules staff;
        [SerializeField, Tooltip("알바 메시지 표 (M50-16)")] AlbaMessageTable albaMessages;
        [SerializeField, Tooltip("튜토리얼 · 열림 안내 단계 표 (R7)")] TutorialStepTable tutorialSteps;
        [SerializeField, Tooltip("열림 안내 목록 (R7-3)")] TutorialGuideTable tutorialGuides;
        [SerializeField] PlayerConfig player;
        [SerializeField] ControlsConfig controls;
        [SerializeField] CarryConfig carry;
        [SerializeField] LogisticsConfig logistics;
        [SerializeField, Tooltip("황금 트럭 확률 · 값 · 연출. 비면 기본값")] GoldenTruckConfig goldenTruck;
        [SerializeField, Tooltip("벽 반투명 (플레이어를 가린 벽 · 주차장). 비면 안 함")] WallFadeConfig wallFade;
        [SerializeField, Tooltip("알바 A* 길찾기 격자 (DEBUG `Path A*`일 때). 비면 기본값")] NavGridConfig navGrid;
        [SerializeField, Tooltip("오브젝트 목록 (M31-1 — 기능 · 꾸미기)")] ObjectCatalog objects;
        [SerializeField, Tooltip("배치 화면 카메라 (M31-1). 비면 기본값")] PlacementCameraConfig placementCamera;

        [Header("아이디어 시연 (IdeaProposal) — 비면 기능 없음")]
        [SerializeField, Tooltip("신선 작업장: 작업대 레시피 · 라인 · 날씨 · 급한 주문")] WorkshopConfig workshop;
        [SerializeField, Tooltip("알바 성격 · 특성 · 교육")] TraitConfig traits;
        [SerializeField, Tooltip("레벨업마다 고르는 성장 카드")] GrowthConfig growth;
        [SerializeField, Tooltip("재미 기능 묶음: 경력 · 팀워크 · 오늘의 방침 · 의뢰 · 황금 택배 · 너구리 · 콤보 · 알바왕 (성 맵)")] FunConfig fun;

        public List<CompanyDefinition> Companies => companies; // 읽기만 한다 — 구체 타입은 foreach 박싱 방지 (스캔 색 찾기, 2026-11-26)

        public LogisticsConfig Logistics => logistics;
        public GoldenTruckConfig GoldenTruck => GoldenTruckConfig.OrDefault(goldenTruck);
        public PlayerConfig Player => player;
        public ControlsConfig Controls => controls;
        public CarryConfig Carry => carry;
        public WallFadeConfig WallFade => wallFade;
        public NavGridConfig NavGrid => NavGridConfig.OrDefault(navGrid);
        public ObjectCatalog Objects => objects;

        /// <summary>신선 작업장 설정 (시연 씬만). 없으면 null.</summary>
        public WorkshopConfig Workshop => workshop != null ? workshop : null;

        /// <summary>알바 성격 · 특성 설정 (시연 씬만). 없으면 null.</summary>
        public TraitConfig Traits => traits != null ? traits : null;

        /// <summary>레벨업 카드 (IdeaProposal 5장). 비어 있으면 기능 없음.</summary>
        public GrowthConfig Growth => growth != null ? growth : null;

        /// <summary>재미 기능 묶음 (성 맵만). 없으면 null.</summary>
        public FunConfig Fun => fun != null ? fun : null;
        public PlacementCameraConfig PlacementCamera => PlacementCameraConfig.OrDefault(placementCamera);

        /// <summary>품목이 속한 회사. 없으면 null.</summary>
        public CompanyDefinition GetCompanyOf(ItemDefinition item)
        {
            foreach (var company in companies)
            {
                if (company == null) continue;
                foreach (var candidate in company.Items)
                {
                    if (candidate == item) return company;
                }
            }
            return null;
        }
        public LevelTable Levels => levels;
        /// <summary>열림 안내 목록 (R7-3, 파일 순서 = 같이 열릴 때 순서). 표가 없으면 빈 목록.</summary>
        public IReadOnlyList<TutorialGuideRow> TutorialGuides => tutorialGuides != null ? tutorialGuides.Rows : System.Array.Empty<TutorialGuideRow>();

        /// <summary>그 안내의 단계 (R7, brief = 해 본 뒤 짧은 단계 — 없으면 처음 단계). 표가 없으면 빈 목록.</summary>
        public IReadOnlyList<TutorialStepRow> TutorialSteps(string guide, bool brief)
        {
            if (tutorialSteps == null) return System.Array.Empty<TutorialStepRow>();
            var rows = tutorialSteps.Steps(guide, brief);
            return brief && rows.Count == 0 ? tutorialSteps.Steps(guide, false) : rows;
        }
        public EconomyConfig Economy => economy;
        public OrderRules Orders => orders;
        public SiteLayout Site => site;
        public StaffRules Staff => staff;

        /// <summary>알바 메시지 글 (M50-16). 표가 없으면 키 그대로.</summary>
        public string AlbaMessage(string key, params object[] args) => albaMessages != null ? albaMessages.Get(key, args) : key;

        /// <summary>비어 있는 참조를 찾는다. 문제가 없으면 true.</summary>
        public bool Validate(out string error)
        {
            error = levels == null ? nameof(levels)
                : economy == null ? nameof(economy)
                : orders == null ? nameof(orders)
                : site == null ? nameof(site)
                : staff == null ? nameof(staff)
                : player == null ? nameof(player)
                : controls == null ? nameof(controls)
                : carry == null ? nameof(carry)
                : logistics == null ? nameof(logistics)
                : tutorialSteps == null ? nameof(tutorialSteps)
                : tutorialGuides == null ? nameof(tutorialGuides)
                : companies.Count == 0 || companies.Contains(null) ? nameof(companies)
                : null;
            return error == null;
        }
    }
}
