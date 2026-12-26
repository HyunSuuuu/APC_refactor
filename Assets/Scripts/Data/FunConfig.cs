using System;
using System.Collections.Generic;
using UnityEngine;

namespace APC.Data
{
    /// <summary>알바 능력치 하나 (시상식에서 올려 준다). 숫자 고정 — 끝에만 더한다.</summary>
    public enum StaffStat { Move = 1, Strength = 2, Accuracy = 3 }

    /// <summary>오늘의 방침 카드 1장 — 하루 동안 좋은 점과 나쁜 점이 함께 온다. 비율은 더하는 값 (0.3 = +30%).</summary>
    [Serializable]
    public sealed class PolicyDefinition
    {
        public string displayName;
        public string badge;
        public string good;
        public string bad;
        public Color color = Color.white;
        [Tooltip("알바 이동 속도")] public float walk;
        [Tooltip("알바가 싣고 내리는 속도")] public float hand;
        [Tooltip("개봉대 · 조합대 속도")] public float station;
        [Tooltip("알바가 드는 상자 (개)")] public int carry;
        [Tooltip("보통 상자 값")] public float price;
        [Tooltip("작업장에서 만든 상자 값")] public float craftedPrice;
        [Tooltip("일급")] public float wage;
        [Tooltip("알바 경험치")] public float experience;
        [Tooltip("황금 택배 · 너구리가 오는 빠르기")] public float luck;
        [Tooltip("냉장고 · 온장고 작업장이 돌아갈 때만 나온다")] public bool needsWorkshop;
    }

    /// <summary>팀워크가 올리는 것. 숫자 고정 — 끝에만 더한다.</summary>
    public enum TeamEffect { Walk = 1, Hand = 2, Carry = 3, NightWalk = 4, Experience = 5 }

    /// <summary>같은 구역에 같은 성격이 모이면 생기는 효과 (작은 무리 · 큰 무리).</summary>
    [Serializable]
    public sealed class TeamDefinition
    {
        public Personality personality;
        public string displayName;
        [Tooltip("{0} = 값 (비율은 %)")] public string description;
        public TeamEffect effect;
        public float small;
        public float big;

        public string Describe(bool isBig)
        {
            var value = isBig ? big : small;
            return string.Format(description, effect == TeamEffect.Carry ? value : value * 100f);
        }
    }

    /// <summary>의뢰가 세는 것. 숫자 고정 — 끝에만 더한다.</summary>
    public enum QuestKind { Ship = 1, Color = 2, Crafted = 3, Trucks = 4, Combo = 5, Golden = 6, Catch = 7, RankUp = 8, BigOrder = 9, Train = 10, Hire = 11 }

    /// <summary>의뢰 한 종류. 끝낼 때마다 다음 것의 수와 보상이 함께 커진다.</summary>
    [Serializable]
    public sealed class QuestDefinition
    {
        public QuestKind kind;
        [Tooltip("{0} = 수, {1} = 상자 이름")] public string text;
        [Min(1)] public int amount = 1;
        [Min(0), Tooltip("₩")] public int reward = 50;
        [Tooltip("끝낼수록 수가 늘어나나 (한 번짜리는 끔)")] public bool grows = true;
        [Min(0f)] public float weight = 1f;
    }

    /// <summary>황금 택배에서 나오는 것. 숫자 고정 — 끝에만 더한다.</summary>
    public enum BoostKind { Walk = 1, Carry = 2, Hand = 3, Cash = 4, Study = 5 }

    [Serializable]
    public sealed class BoostDefinition
    {
        public BoostKind kind;
        public string displayName;
        public string description;
        public Color color = Color.white;
        [Tooltip("비율(이동 · 손) · 개수(힘) · ₩(용돈) · 경험치(열공)")] public float value;
        [Min(0f), Tooltip("0 = 바로 끝나는 것")] public float seconds;
        [Min(0f)] public float weight = 1f;
    }

    /// <summary>
    /// 재미 기능 묶음 (2026-12-27, 수치 모두 `임시`) — 성 맵에만. GameDatabase.Fun이 비면 모두 없음.
    /// 기능마다 스위치가 있어 하나씩 끌 수 있다. 효과는 모두 알바의 이동 · 힘 · 손을 거친다 (기계가 대신하지 않는다).
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Fun Config", fileName = "FunConfig")]
    public sealed class FunConfig : ScriptableObject
    {
        [Header("스위치 — 끄면 그 기능만 사라진다")]
        [SerializeField, Tooltip("알바마다 능력치가 다르고, 힘이 하차 · 보관 · 상차에서도 드는 수를 바꾼다")] bool variety = true;
        [SerializeField, Tooltip("경력: 일할수록 등급이 오른다")] bool career = true;
        [SerializeField, Tooltip("구역 팀워크: 같은 구역의 성격 조합")] bool teamwork = true;
        [SerializeField, Tooltip("오늘의 방침: 아침마다 카드 3장 중 1장")] bool policy = true;
        [SerializeField, Tooltip("의뢰 3칸")] bool quests = true;
        [SerializeField, Tooltip("황금 택배")] bool golden = true;
        [SerializeField, Tooltip("택배 도둑 너구리")] bool thief = true;
        [SerializeField, Tooltip("출고 콤보")] bool combo = true;
        [SerializeField, Tooltip("오늘의 알바왕")] bool awards = true;

        [Header("알바마다 다름")]
        [SerializeField, Range(0f, 1f), Tooltip("타고난 알바(능력치 하나가 5)가 나올 확률")] float giftedChance = 0.07f;
        [SerializeField, Range(0f, 1f), Tooltip("나머지 알바의 능력치가 3에서 한 단계 벗어날 확률 (오르고 내리는 것이 짝을 이뤄 합은 그대로)")] float spreadChance = 0.8f;
        [SerializeField, Tooltip("정확도가 3에서 한 단계 벗어날 때마다 싣고 내리기 · 작업대 속도 (성 맵에는 분류 실수가 없어 손 빠르기로 쓴다)")] float handPerAccuracy = 0.08f;

        [Header("경력")]
        [SerializeField, Tooltip("등급이 오르는 데 필요한 경험치 (누적) — 상자 하나 집기 · 내려놓기 · 만들기 = 1")] int[] experience = { 40, 130, 300, 600 };
        [SerializeField] string[] rankNames = { "수습", "일꾼", "숙련", "고수", "달인" };
        [SerializeField, Tooltip("등급 색 (머리띠)")] Color[] rankColors = { Color.white, new(1f, 0.85f, 0.25f), new(0.35f, 0.75f, 0.35f), new(0.25f, 0.5f, 0.95f), new(0.95f, 0.65f, 0.1f) };
        [SerializeField, Tooltip("한 등급마다 이동 속도")] float walkPerRank = 0.05f;
        [SerializeField, Tooltip("한 등급마다 싣고 내리기 · 작업대 속도")] float handPerRank = 0.06f;
        [SerializeField, Tooltip("이 등급부터 드는 상자 +1 (여러 개면 하나씩 더)")] int[] carryRanks = { 3, 5 };
        [SerializeField, Min(0), Tooltip("한 등급마다 일급 (₩)")] int wagePerRank = 2;

        [Header("구역 팀워크")]
        [SerializeField, Min(2), Tooltip("작은 무리 인원 (적어도)")] int smallTeam = 3;
        [SerializeField, Min(3), Tooltip("큰 무리 인원 (적어도)")] int bigTeam = 5;
        [SerializeField, Range(0f, 1f), Tooltip("구역 인원이 많으면 이 비율은 되어야 작은 무리 — 안 그러면 30명 구역은 저절로 다 켜진다")] float smallShare = 0.3f;
        [SerializeField, Range(0f, 1f), Tooltip("큰 무리 비율")] float bigShare = 0.45f;
        [SerializeField] List<TeamDefinition> teams = new();
        [SerializeField, Tooltip("다섯 성격이 모두 있는 구역: 이동 · 손 속도")] float dreamBonus = 0.1f;

        [Header("오늘의 방침")]
        [SerializeField] List<PolicyDefinition> policies = new();
        [SerializeField, Min(0), Tooltip("첫날은 알바가 이만큼 모인 뒤에 묻는다")] int policyStaff = 4;

        [Header("의뢰")]
        [SerializeField] List<QuestDefinition> questList = new();
        [SerializeField, Min(1), Tooltip("한 번에 떠 있는 수")] int questSlots = 3;
        [SerializeField, Min(1), Tooltip("도장을 이만큼 모으면 성장 카드 1장")] int stampsPerCard = 5;
        [SerializeField, Tooltip("의뢰 하나를 끝낼 때마다 다음 의뢰의 수 · 보상이 이만큼 는다")] float questGrowth = 0.12f;
        [SerializeField, Min(1f), Tooltip("그렇게 커지는 최대 배율")] float questMaxScale = 6f;

        [Header("황금 택배")]
        [SerializeField] List<BoostDefinition> boosts = new();
        [SerializeField, Tooltip("다음 것이 올 때까지 (초, 최소 · 최대)")] Vector2 goldenEvery = new(70f, 120f);
        [SerializeField, Min(1f), Tooltip("바닥에 놓여 기다리는 시간 (초)")] float goldenStay = 18f;

        [Header("택배 도둑 너구리")]
        [SerializeField, Tooltip("다음 도둑까지 (초, 최소 · 최대)")] Vector2 thiefEvery = new(130f, 210f);
        [SerializeField, Min(0), Tooltip("알바가 이만큼은 있어야 온다")] int thiefStaff = 4;
        [SerializeField, Min(0.5f), Tooltip("상자를 안고 달아나는 속도 (m/s). 보통 알바의 달리기 = 3 × 1.3 = 3.9")] float thiefSpeed = 4f;
        [SerializeField, Tooltip("날마다 도둑이 빨라지는 비율")] float thiefSpeedPerDay = 0.04f;
        [SerializeField, Min(1f), Tooltip("쫓는 알바의 달리기 = 걷기 × 이 값")] float sprint = 1.3f;
        [SerializeField, Min(1), Tooltip("한꺼번에 쫓는 알바 최대 수")] int chasers = 3;
        [SerializeField, Min(0), Tooltip("잡으면 받는 돈 = 상자 값 × 이 값")] int thiefReward = 6;
        [SerializeField, Min(0), Tooltip("잡은 알바가 받는 경험치")] int thiefExperience = 25;

        [Header("출고 콤보")]
        [SerializeField, Tooltip("이 시간(초) 안에 다음 트럭이 떠나면 이어진다 — 성 단계마다 (트럭이 적은 1단계는 약 75초마다 떠난다)")] float[] comboSeconds = { 100f, 50f, 25f };
        [SerializeField, Tooltip("한 번 이어질 때마다 그 트럭 값의 비율")] float comboStep = 0.05f;
        [SerializeField, Tooltip("최대 비율")] float comboMax = 0.3f;

        [Header("오늘의 알바왕")]
        [SerializeField, Tooltip("왕관을 쓴 하루 동안 이동 · 손 속도")] float crownBonus = 0.15f;
        [SerializeField, Min(0), Tooltip("그 능력치가 이미 5면 대신 받는 경험치")] int crownExperience = 80;

        public bool Variety => variety;
        public bool Career => career;
        public bool Teamwork => teamwork;
        public bool Policy => policy;
        public bool Quests => quests;
        public bool Golden => golden;
        public bool Thief => thief;
        public bool Combo => combo;
        public bool Awards => awards;

        public float GiftedChance => giftedChance;
        public float SpreadChance => spreadChance;
        /// <summary>정확도 단계 → 손 빠르기에 더하는 비율 (3 = 0).</summary>
        public float HandAt(int accuracy) => variety ? handPerAccuracy * (accuracy - 3) : 0f;

        public int MaxRank => experience.Length + 1;
        /// <summary>그 등급에서 다음 등급까지 쌓아야 하는 경험치 (누적). 최고 등급이면 0.</summary>
        public int ExperienceFor(int rank) => rank >= 1 && rank <= experience.Length ? experience[rank - 1] : 0;
        public string RankName(int rank) => rankNames[Mathf.Clamp(rank - 1, 0, rankNames.Length - 1)];
        public Color RankColor(int rank) => rankColors[Mathf.Clamp(rank - 1, 0, rankColors.Length - 1)];
        public float WalkPerRank => walkPerRank;
        public float HandPerRank => handPerRank;
        public int WagePerRank => wagePerRank;
        public int CarryAt(int rank)
        {
            var n = 0;
            foreach (var from in carryRanks) if (rank >= from) n++;
            return n;
        }

        /// <summary>구역 인원이 이만큼일 때 작은 무리 · 큰 무리가 되는 수.</summary>
        public int SmallTeam(int people) => Mathf.Max(smallTeam, Mathf.CeilToInt(smallShare * people));
        public int BigTeam(int people) => Mathf.Max(bigTeam, Mathf.CeilToInt(bigShare * people));
        public IReadOnlyList<TeamDefinition> Teams => teams;
        public float DreamBonus => dreamBonus;

        public IReadOnlyList<PolicyDefinition> Policies => policies;
        public int PolicyStaff => policyStaff;

        public IReadOnlyList<QuestDefinition> QuestList => questList;
        public int QuestSlots => questSlots;
        public int StampsPerCard => stampsPerCard;
        public float QuestScale(int done) => Mathf.Min(questMaxScale, 1f + questGrowth * done);

        public IReadOnlyList<BoostDefinition> Boosts => boosts;
        public Vector2 GoldenEvery => goldenEvery;
        public float GoldenStay => goldenStay;

        public Vector2 ThiefEvery => thiefEvery;
        public int ThiefStaff => thiefStaff;
        public float ThiefSpeed(int day) => thiefSpeed * (1f + thiefSpeedPerDay * Mathf.Min(10, Mathf.Max(0, day - 1)));
        public float Sprint => sprint;
        public int Chasers => chasers;
        public int ThiefReward => thiefReward;
        public int ThiefExperience => thiefExperience;

        public float ComboSeconds(int stage) => comboSeconds[Mathf.Clamp(stage - 1, 0, comboSeconds.Length - 1)];
        public float ComboBonus(int combo) => Mathf.Clamp(comboStep * (combo - 1), 0f, comboMax);

        public float CrownBonus => crownBonus;
        public int CrownExperience => crownExperience;
    }
}
