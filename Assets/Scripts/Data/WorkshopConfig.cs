using System;
using System.Collections.Generic;
using UnityEngine;

namespace APC.Data
{
    /// <summary>작업대 종류 (IdeaProposal 3.4). 숫자 고정 — 끝에만 더한다.</summary>
    public enum StationKind { Open = 0, Chill = 1, Pack = 2, Heat = 3, Gift = 4 }

    /// <summary>작업대 재료 한 칸: items 중 아무거나 count개 (냉동 상품 = 생선 · 아이스크림).</summary>
    [Serializable]
    public sealed class RecipeInput
    {
        [Tooltip("막힘 표시 · 안내에 쓰는 이름")] public string label;
        [Tooltip("이 칸이 받는 물건 (아무거나 하나)")] public ItemDefinition[] items = Array.Empty<ItemDefinition>();
        [Tooltip("한 번 만들 때 드는 수"), Min(1)] public int count = 1;
        [Tooltip("입력칸 최대"), Min(1)] public int capacity = 8;

        public bool Accepts(ItemDefinition item) => item != null && Array.IndexOf(items, item) >= 0;
    }

    /// <summary>만들기 하나. 작업대는 놓인 재료에 맞는 것을 알아서 고른다 (고르기 화면 없음).</summary>
    [Serializable]
    public sealed class StationRecipe
    {
        public string id;
        public StationKind kind;
        [Tooltip("만드는 시간 (초)"), Min(0.1f)] public float seconds = 3f;
        [Min(1)] public int unlockLevel = 1;
        public RecipeInput[] inputs = Array.Empty<RecipeInput>();
        public ItemDefinition output;
        [Min(1)] public int outputCount = 1;
        [Tooltip("출력칸 최대 — 차면 멈춘다 (터지지 않음)"), Min(1)] public int outputCapacity = 12;
        [Tooltip("재료가 count보다 적게 있어도 있는 만큼 만든다 (냉장고 — 1:1 레시피만)")] public bool partialBatch;
    }

    /// <summary>작업대 종류별 모습 · 규칙.</summary>
    [Serializable]
    public sealed class StationInfo
    {
        public StationKind kind;
        public string displayName;
        [Tooltip("ObjectCatalog id")] public string objectId;
        [Tooltip("서 있는 사람이 있어야 진행 (냉장고 · 온장고는 끔)")] public bool needsWorker = true;
        [Tooltip("알바가 고르는 순서 — 작을수록 먼저 (완성에 가까운 일부터)")] public int staffOrder;
    }

    /// <summary>재료 → 완성품 한 줄 (냉동 라인 · 온기 라인). 트럭에 무엇을 섞을지 정할 때 쓴다.</summary>
    [Serializable]
    public sealed class MaterialLine
    {
        public string displayName;
        [Min(1)] public int unlockLevel = 1;
        [Tooltip("트럭에 섞여 오는 팩 상자")] public ItemDefinition packBox;
        [Tooltip("팩 상자 1개에서 나오는 팩 수"), Min(1)] public int packPerBox = 4;
        [Tooltip("팩 · 준비된 팩 (얼린 냉팩 …) — 재고를 셀 때")] public ItemDefinition[] packs = Array.Empty<ItemDefinition>();
        [Tooltip("트럭에 섞여 오는 상품")] public ItemDefinition[] goods = Array.Empty<ItemDefinition>();
        public ItemDefinition product;
        public StationKind[] stations = Array.Empty<StationKind>();
    }

    /// <summary>오늘의 날씨 한 종류 (IdeaProposal 3.7).</summary>
    [Serializable]
    public sealed class WeatherDefinition
    {
        public string displayName;
        [Min(0f)] public float weight = 1f;
        public Color color = Color.white;
        [Tooltip("값이 오르는 완성품")] public ItemDefinition[] favored = Array.Empty<ItemDefinition>();
        [Tooltip("오르는 비율 (0.5 = +50%)"), Min(0f)] public float bonus;
        [TextArea] public string message;
    }

    /// <summary>
    /// 신선 작업장 설정 (IdeaProposal 3장, 수치 모두 `임시`). GameDatabase.Workshop이 비어 있는 씬은 이 기능이 없다.
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Workshop Config", fileName = "WorkshopConfig")]
    public sealed class WorkshopConfig : ScriptableObject
    {
        [SerializeField] List<StationInfo> stations = new();
        [SerializeField] List<StationRecipe> recipes = new();
        [SerializeField] List<MaterialLine> lines = new();

        [Header("재료 유입 (필요한 만큼만)")]
        [SerializeField, Range(0f, 1f), Tooltip("재료가 모자랄 때 하차 상자 1개가 재료로 바뀔 확률")] float materialShare = 0.6f;
        [SerializeField, Min(1), Tooltip("조합대 1대마다 유지할 상품 · 팩 재고 (개)")] int stockPerPack = 14;

        [Header("작업")]
        [SerializeField, Min(0f), Tooltip("멈춘 뒤 작업이 시작되기까지 (초)")] float startDelay = 0.3f;
        [SerializeField, Min(1), Tooltip("알바는 이만큼 만들 재료가 모여야 작업대로 간다 (다른 할 일이 없으면 1개라도)")] int staffMinBatch = 3;
        [SerializeField, Range(0f, 1f), Tooltip("정확도가 낮은 알바가 실수하면 게이지가 이만큼 남는다 (재료는 안 잃음)")] float mistakeKeeps = 0.5f;

        [Header("갓 만든 보너스 (추가 아이디어)")]
        [SerializeField, Min(0f), Tooltip("완성 뒤 이 시간(초) 안에 실으면 값이 더 붙는다. 0 = 끔")] float justMadeSeconds = 45f;
        [SerializeField, Min(0f), Tooltip("더 붙는 비율")] float justMadeBonus = 0.2f;

        [Header("오늘의 날씨")]
        [SerializeField] List<WeatherDefinition> weathers = new();

        [Header("급한 신선 주문")]
        [SerializeField, Min(0f), Tooltip("다음 급한 주문까지 (초)")] float rushInterval = 100f;
        [SerializeField, Min(1f), Tooltip("제한 시간 (초)")] float rushSeconds = 75f;
        [SerializeField, Min(1), Tooltip("실어야 하는 수")] int rushCount = 8;
        [SerializeField, Min(0f), Tooltip("성공 보너스 = 단가 × 수 × 이 값. 실패해도 벌 없음")] float rushBonus = 1f;

        [Header("작업대 사이 벨트")]
        [SerializeField, Min(0.05f), Tooltip("1개를 보내는 간격 (초)")] float beltInterval = 0.8f;
        [SerializeField, Min(0.1f), Tooltip("벨트 위 속도 (m/s)")] float beltSpeed = 2.5f;
        [SerializeField, Min(0), Tooltip("이을 때 값 (₩)")] int beltPrice = 250;
        [SerializeField, Min(1f), Tooltip("이을 수 있는 최대 거리 (m)")] float beltMaxLength = 14f;

        public IReadOnlyList<StationInfo> Stations => stations;
        public IReadOnlyList<StationRecipe> Recipes => recipes;
        public IReadOnlyList<MaterialLine> Lines => lines;
        public float MaterialShare => materialShare;
        public int StockPerPack => stockPerPack;
        public float StartDelay => startDelay;
        public int StaffMinBatch => staffMinBatch;
        public float MistakeKeeps => mistakeKeeps;
        public float JustMadeSeconds => justMadeSeconds;
        public float JustMadeBonus => justMadeBonus;
        public IReadOnlyList<WeatherDefinition> Weathers => weathers;
        public float RushInterval => rushInterval;
        public float RushSeconds => rushSeconds;
        public int RushCount => rushCount;
        public float RushBonus => rushBonus;
        public float BeltInterval => beltInterval;
        public float BeltSpeed => beltSpeed;
        public int BeltPrice => beltPrice;
        public float BeltMaxLength => beltMaxLength;

        public StationInfo Info(StationKind kind)
        {
            foreach (var info in stations) if (info.kind == kind) return info;
            return null;
        }
    }
}
