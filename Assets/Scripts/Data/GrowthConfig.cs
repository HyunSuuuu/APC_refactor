using System;
using System.Collections.Generic;
using UnityEngine;

namespace APC.Data
{
    /// <summary>성장 카드가 올리는 것. 숫자 고정 — 끝에만 더한다.</summary>
    public enum PerkKind
    {
        StationSpeed = 1, // 작업대 속도
        StaffWalk = 2,    // 알바 이동 속도
        StaffCarry = 3,   // 알바가 드는 상자
        FreshPrice = 4,   // 조합 완성품 값
        BoxPrice = 5,     // 일반 상자 값
        Training = 6,     // 교육 시간 단축
        RushTime = 7,     // 급한 주문 제한 시간
        Rest = 8,         // 스트레스가 덜 오름
        Cash = 9,         // 바로 현금
    }

    /// <summary>성장 카드 1장 (레벨업마다 3장 중 1장).</summary>
    [Serializable]
    public sealed class PerkDefinition
    {
        public PerkKind kind;
        public string displayName;
        [Tooltip("{0} = 값 (비율은 %)")] public string description;
        public string badge;
        public Color color = Color.white;
        [Tooltip("한 장의 효과 (0.15 = +15%, 드는 상자는 개수, 현금은 ₩ × 레벨)")] public float value = 0.1f;
        [Tooltip("모을 수 있는 최대 장 수"), Min(1)] public int maxStack = 3;

        /// <summary>카드 글 — 비율은 %로 ({0} = 15), 1 이상은 그대로.</summary>
        public string Describe() => string.Format(description, value < 1f ? value * 100f : value);
    }

    /// <summary>레벨업마다 셋 중 하나 고르기 (IdeaProposal 5장 추가안, 수치 `임시`). GameDatabase.Growth가 비면 없음.</summary>
    [CreateAssetMenu(menuName = "APC/Data/Growth Config", fileName = "GrowthConfig")]
    public sealed class GrowthConfig : ScriptableObject
    {
        [SerializeField] List<PerkDefinition> perks = new();
        [SerializeField, Min(2), Tooltip("한 번에 보여 주는 장 수")] int choices = 3;

        public IReadOnlyList<PerkDefinition> Perks => perks;
        public int Choices => choices;
    }
}
