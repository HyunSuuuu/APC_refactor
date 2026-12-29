using System;
using UnityEngine;

namespace APC.Data
{
    /// <summary>인스펙터에 한국어 이름 + 배율 슬라이더로 보인다 (`SizeDrawer`).</summary>
    public sealed class SizeAttribute : PropertyAttribute
    {
        public const float Max = 2f;
        public readonly string Label;
        public readonly float Min;
        public SizeAttribute(string label, float min = 0.3f) => (Label, Min) = (label, min);
    }

    /// <summary>
    /// 새 물류센터(`NewGame`) 겉모습 크기 (2026-12-29 사용자 요청). 1 = 프리팹 그대로. `CenterConfig.Sizes`로 읽고 `Visuals.SizedModel`이 모델에만 건다 —
    /// 부딪히는 크기 · 작업 자리 · 차지하는 땅은 그대로다.
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Center Size Config", fileName = "CenterSizeConfig")]
    public sealed class CenterSizeConfig : ScriptableObject
    {
        [Header("주요 건물")]
        [SerializeField, Size("센터 확장 건물"), Tooltip("땅 한가운데 있는 건물입니다. 센터 레벨이 올라 모습이 바뀌어도 같은 배율이 적용됩니다.")] float castle = 1f;
        [SerializeField, Size("사장실 입구"), Tooltip("사장실로 들어가는 건물입니다. 건물 안의 사장실 방 크기는 바뀌지 않습니다.")] float office = 1f;
        [SerializeField, Size("곰돌이 젠가"), Tooltip("선반을 둘레에 놓는 보관 건물입니다. 선반 크기는 아래 [선반]에서 따로 조절합니다.")] float storage = 1f;
        [SerializeField, Size("분류기"), Tooltip("상자를 색깔별로 나누는 뽑기 기계입니다. 기계에 붙는 부품도 같이 커집니다. 색깔별로 상자가 나오는 자리는 그대로라, 너무 키우면 상자를 가릴 수 있습니다.")] float sorter = 1f;
        [SerializeField, Size("휴게실"), Tooltip("알바가 쉬는 풀장과 파라솔입니다. 쉬는 자리는 그대로라, 키우면 알바가 풀장 안에 서 있는 것처럼 보일 수 있습니다.")] float rest = 1f;
        [SerializeField, Size("수리소"), Tooltip("고장 난 선반과 팔레트를 고치는 알바의 건물입니다.")] float workshop = 1f;
        [SerializeField, Size("랩핑 건물"), Tooltip("상자를 래핑 박스로 묶는 건물입니다. 묶을 상자와 완성품이 쌓이는 자리는 그대로라, 너무 키우면 상자를 가릴 수 있습니다.")] float wrap = 1f;
        [SerializeField, Size("알바 교육장"), Tooltip("알바의 능력치를 올리는 칠판과 무대입니다.")] float training = 1f;
        [SerializeField, Size("기차역"), Tooltip("기찻길과 기차를 여는 건물입니다. 기차가 서는 승강장은 아래 [정차 지점]에서 따로 조절합니다.")] float trainHouse = 1f;

        [Header("하위 건물")]
        [SerializeField, Size("카페"), Tooltip("휴게실 옆에 놓는 건물입니다.")] float cafe = 1f;
        [SerializeField, Size("놀이터"), Tooltip("휴게실 옆에 놓는 건물입니다.")] float playground = 1f;
        [SerializeField, Size("작업대"), Tooltip("수리소 옆에 놓는 건물입니다.")] float workbench = 1f;
        [SerializeField, Size("크레인"), Tooltip("수리소 옆에 놓는 건물입니다.")] float crane = 1f;
        [SerializeField, Size("랩핑재 보관대"), Tooltip("랩핑 건물 옆에 놓는 건물입니다.")] float wrapRack = 1f;
        [SerializeField, Size("헬스장"), Tooltip("알바 교육장 옆에 놓는 건물입니다.")] float gym = 1f;
        [SerializeField, Size("상담소"), Tooltip("알바 교육장 옆에 놓는 건물입니다.")] float counsel = 1f;

        [Header("선반 · 게이트 · 정차 지점")]
        [SerializeField, Size("선반"), Tooltip("네 가지 색 선반에 모두 적용됩니다. 상자는 크기는 그대로이고 선반 판 위로 자리만 따라갑니다. 줄이면 상자끼리 겹치고, 키우면 옆 선반과 겹칠 수 있습니다.")] float shelf = 1f;
        [SerializeField, Size("하차 게이트"), Tooltip("하차한 상자를 받는 통입니다. 쌓이는 상자 크기와 벽에 난 문은 그대로라, 줄이면 상자가 통 밖으로 나와 보입니다.")] float unloadGate = 1f;
        [SerializeField, Size("상차 게이트"), Tooltip("고양이 모양 상차 문입니다. 네 가지 색에 모두 적용됩니다. 벽에 난 문틀은 그대로라, 크기를 바꾸면 고양이가 문틀과 어긋나 보일 수 있습니다.")] float loadGate = 1f;
        [SerializeField, Size("정차 지점"), Tooltip("기차가 서는 승강장 발판입니다. 알바가 서는 자리는 그대로입니다.")] float railStation = 1f;

        [Header("대포")]
        [SerializeField, Size("대포 전체"), Tooltip("대포 전체 크기입니다. 알바가 날아오는 시작 위치도 포신을 따라갑니다. 줄일수록 화면을 덜 가립니다.")] float cannon = 1f;
        [SerializeField, Size("대포 기둥 높이", 0f), Tooltip("기둥만 늘이거나 줄입니다. 포신 크기는 그대로입니다. 0이면 기둥과 빨간 띠가 사라지고, 포신이 노란 받침판째 바닥으로 내려옵니다. 대포 자리는 계속 막혀 있습니다. [대포 전체]와 곱해져서, 둘 다 0.5면 높이는 약 4분의 1이 됩니다.")] float cannonPillar = 1f;

        [Header("캐릭터")]
        [SerializeField, Size("사장 (플레이어)"), Tooltip("플레이어 캐릭터입니다. 드는 상자의 크기는 그대로이고 손 높이는 따라갑니다. 이동 속도와 지나갈 수 있는 폭은 바뀌지 않습니다.")] float player = 1f;
        [SerializeField, Size("알바"), Tooltip("모든 알바와 코스튬에 적용됩니다. 드는 상자의 크기는 그대로이고 손 높이는 따라갑니다. 이동 속도와 지나갈 수 있는 폭은 바뀌지 않습니다.")] float staff = 1f;

        [Header("트럭 · 기차")]
        [SerializeField, Size("하차 트럭"), Tooltip("상자를 싣고 오는 트럭입니다. 황금 트럭도 포함합니다. 짐칸 문 위치는 그대로이고 앞쪽으로 길어지거나 짧아집니다. 실은 상자 수는 바뀌지 않습니다.")] float unloadTruck = 1f;
        [SerializeField, Size("상차 트럭"), Tooltip("주문 상자를 싣고 떠나는 트럭입니다. 짐칸 문 위치는 그대로이고 앞쪽으로 길어지거나 짧아집니다. 실을 수 있는 상자 수는 바뀌지 않습니다.")] float loadTruck = 1f;
        [SerializeField, Size("기차"), Tooltip("기관차와 짐칸에 모두 적용됩니다. 칸 사이 간격과 실은 상자는 그대로라, 키우면 칸끼리 겹치고 줄이면 상자가 떠 보일 수 있습니다.")] float train = 1f;

        public float UnloadGate => unloadGate;
        public float Cannon => cannon;
        public float CannonPillar => cannonPillar;
        public float Player => player;
        public float Staff => staff;
        public float UnloadTruck => unloadTruck;
        public float LoadTruck => loadTruck;
        public float Train => train;

        /// <summary>건물 id(`CenterBuilding.csv`)의 배율. 모르는 id = 1.</summary>
        public float Of(string id) => id switch
        {
            "LandmarkCastle" => castle,
            "Office" => office,
            "Storage" => storage,
            "LandmarkMain" => sorter,
            "LandmarkRest" => rest,
            "LandmarkWorkshop" => workshop,
            "LandmarkWrap" => wrap,
            "LandmarkTraining" => training,
            "LandmarkTrain" => trainHouse,
            "Cafe" => cafe,
            "Playground" => playground,
            "Workbench" => workbench,
            "Crane" => crane,
            "WrapRack" => wrapRack,
            "Gym" => gym,
            "Counsel" => counsel,
            "ShelfBrown" or "ShelfBlue" or "ShelfPurple" or "ShelfGreen" => shelf,
            "Unload" => unloadGate,
            "LoadBrown" or "LoadBlue" or "LoadPurple" or "LoadGreen" => loadGate,
            "RailStation" => railStation,
            _ => 1f,
        };

        /// <summary>인스펙터에서 값을 바꿨다 — Play 중이면 놓인 것들이 바로 다시 맞춘다 (빌드에서는 불리지 않음).</summary>
        public event Action EditorValuesChanged;

        void OnValidate() => EditorValuesChanged?.Invoke();
    }
}
