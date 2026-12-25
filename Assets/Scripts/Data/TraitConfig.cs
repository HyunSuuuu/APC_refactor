using System;
using System.Collections.Generic;
using UnityEngine;

namespace APC.Data
{
    /// <summary>배우는 특성 (IdeaProposal 4.4 표). 숫자 고정 — 끝에만 더한다.</summary>
    public enum TraitId
    {
        Muscle = 1,      // 근육맨: 드는 상자 +n
        SwiftFoot = 2,   // 빠른 발: 이동 +%
        IronMental = 3,  // 강철 멘탈: 스트레스 최대 +n
        Mindless = 4,    // 무념무상: n% 확률로 스트레스 안 오름
        LastSpurt = 5,   // 막판 스퍼트: 트럭이 80% 넘게 차면 이동 +%
        Alert = 6,       // 위기 감지: 하차 팔레트가 90% 넘게 차면 이동 +%
        FreshHand = 7,   // 신선 담당: 개봉 · 조합 속도 +%
        Lecturer = 8,    // 명강사: 가르칠 때 골드 이상 확률 +%
        Thrifty = 9,     // 짠돌이: 일급 −%
        Handy = 10,      // 뚝딱이: 직접 수리 n초
        Extra = 11,      // 덤 장인: 조합할 때 n% 확률로 하나 더
        Guide = 12,      // 길잡이: 빈손일 때 이동 +%
        QuickHands = 13, // 빠른 손: 싣고 내리는 속도 +%
    }

    /// <summary>특성 등급 (테두리 색). 숫자가 클수록 높다.</summary>
    public enum TraitGrade { Silver = 1, Gold = 2, Platinum = 3 }

    /// <summary>특성 한 종류. 값은 등급 순서(실버 · 골드 · 플래티넘).</summary>
    [Serializable]
    public sealed class TraitDefinition
    {
        public TraitId id;
        public string displayName;
        [Tooltip("{0} = 그 등급의 값")] public string description;
        [Tooltip("머리 위 · 카드에 쓰는 짧은 표시 (한 글자)")] public string badge;
        public float[] values = { 0f, 0f, 0f };
        [Tooltip("조건이 맞을 때만 켜지는 특성 — 켜지면 머리 위에 표시")] public bool conditional;
        [Tooltip("켜지는 조건 (차 있는 비율 0 ~ 1)"), Range(0f, 1f)] public float threshold;
        [Tooltip("어울리는 장소")] public string bestPlace;

        public float Value(TraitGrade grade) => values[Mathf.Clamp((int)grade - 1, 0, values.Length - 1)];
        public string Describe(TraitGrade grade) => string.Format(description, Value(grade));
    }

    /// <summary>타고난 성격 한 종류 — 장점과 단점이 함께, 바꾸거나 물려줄 수 없다.</summary>
    [Serializable]
    public sealed class PersonalityDefinition
    {
        public Personality id;
        public string displayName;
        public string description;
        [Tooltip("이동 단계에 더함 (2 = 이동 스탯 +2)")] public int moveSteps;
        [Tooltip("정확도(%)에 더함")] public int accuracy;
        [Tooltip("지게차를 탔을 때 · 분류할 때 정확도(%)에 더함")] public int machineAccuracy;
        [Tooltip("스트레스 최대에 더함")] public int stressMax;
        [Tooltip("새벽 파트에 이동 단계에 더함")] public int nightSteps;
        [Tooltip("오전 · 오후 파트에 이동 단계에 더함")] public int daySteps;
        [Tooltip("물건 1개를 실을 때 슬쩍할 확률 (값의 절반이 사라짐)"), Range(0f, 1f)] public float theftChance;
        [Tooltip("일급에 더하는 비율 (−0.2 = 20% 싸다)")] public float wageRate;
    }

    /// <summary>
    /// 알바 성격 · 특성 · 교육 설정 (IdeaProposal 4장, 수치 모두 `임시`). GameDatabase.Traits가 비어 있는 씬은 이 기능이 없다.
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Trait Config", fileName = "TraitConfig")]
    public sealed class TraitConfig : ScriptableObject
    {
        /// <summary>배우는 특성 칸 수.</summary>
        public const int Slots = 3;

        [SerializeField] List<TraitDefinition> traits = new();
        [SerializeField] List<PersonalityDefinition> personalities = new();

        [Header("물려받기 (IdeaProposal 4.4)")]
        [SerializeField, Tooltip("받을 개수 확률: 1 · 2 · 3 · 4개 (빈칸까지만)")] float[] countWeights = { 0.4f, 0.3f, 0.2f, 0.1f };
        [SerializeField, Range(0f, 1f), Tooltip("칸마다 교육자의 특성이 나올 확률 (나머지는 무작위 새 특성)")] float teacherChance = 0.75f;
        [SerializeField, Range(0f, 1f), Tooltip("두 교육자가 같은 특성이면 이 확률로 한 등급 위")] float gradeUpChance = 0.1f;
        [SerializeField, Range(0f, 1f), Tooltip("무작위 특성이 골드 이상일 기본 확률 (명강사가 더함)")] float randomGoldChance = 0.1f;

        [Header("교육")]
        [SerializeField, Min(1f), Tooltip("교육 시간 (초). 본 게임 제안 = 파트 1개(180), 시연 = 30")] float trainSeconds = 30f;
        [SerializeField, Min(0), Tooltip("교육비 — 교육생 1명마다 (₩)")] int trainPrice = 60;
        [SerializeField, Min(0), Tooltip("특성 하나 잊기 (₩, 등급마다 × 1 · 2 · 4)")] int forgetPrice = 80;
        [SerializeField, Min(1f), Tooltip("사수 따라다니기 (초) — 끝나면 사수 특성 하나를 실버로")] float shadowSeconds = 60f;

        [Header("고용 후보")]
        [SerializeField, Range(0f, 1f), Tooltip("후보가 특성 1개(실버)를 갖고 나올 확률")] float hireTraitChance = 0.35f;

        [Header("일급 · 도망")]
        [SerializeField, Tooltip("등급마다 일급에 더함 (₩)")] int[] wageByGrade = { 1, 3, 6 };
        [SerializeField, Min(0f), Tooltip("도망까지 이만큼(초) 남으면 붙잡을 기회를 준다 — 알바마다 한 번")] float holdWarningSeconds = 15f;
        [SerializeField, Min(0), Tooltip("붙잡는 값 (₩)")] int holdPrice = 40;

        [Header("등급 색 (테두리)")]
        [SerializeField] Color silver = new(0.75f, 0.8f, 0.86f);
        [SerializeField] Color gold = new(1f, 0.78f, 0.2f);
        [SerializeField] Color platinum = new(0.55f, 0.95f, 0.95f);

        public IReadOnlyList<TraitDefinition> Traits => traits;
        public IReadOnlyList<PersonalityDefinition> Personalities => personalities;
        public float[] CountWeights => countWeights;
        public float TeacherChance => teacherChance;
        public float GradeUpChance => gradeUpChance;
        public float RandomGoldChance => randomGoldChance;
        public float TrainSeconds => trainSeconds;
        public int TrainPrice => trainPrice;
        public float ShadowSeconds => shadowSeconds;
        public float HireTraitChance => hireTraitChance;
        public float HoldWarningSeconds => holdWarningSeconds;
        public int HoldPrice => holdPrice;

        public int ForgetPrice(TraitGrade grade) => forgetPrice << ((int)grade - 1);
        public int WageFor(TraitGrade grade) => wageByGrade[Mathf.Clamp((int)grade - 1, 0, wageByGrade.Length - 1)];

        public Color GradeColor(TraitGrade grade) => grade switch
        {
            TraitGrade.Platinum => platinum,
            TraitGrade.Gold => gold,
            _ => silver,
        };

        public static string GradeName(TraitGrade grade) => grade switch
        {
            TraitGrade.Platinum => "플래티넘",
            TraitGrade.Gold => "골드",
            _ => "실버",
        };

        public TraitDefinition Get(TraitId id)
        {
            foreach (var trait in traits) if (trait.id == id) return trait;
            return null;
        }

        public PersonalityDefinition Get(Personality id)
        {
            foreach (var personality in personalities) if (personality.id == id) return personality;
            return null;
        }
    }
}
