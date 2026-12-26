using System.Collections.Generic;
using APC.Data;
using UnityEditor;
using UnityEngine;
using static APC.EditorTools.IdeaBuilder;

namespace APC.EditorTools
{
    /// <summary>
    /// 재미 기능 설정(`Data/Castle/FunConfig_Castle`)을 만들고 성 맵 데이터베이스에 잇는다 (2026-12-27). 다시 돌리면 목록(방침 · 팀워크 · 의뢰 · 효과)이 여기 값으로 돌아간다 — 스위치 · 숫자는 그대로.
    /// </summary>
    public static class FunBuilder
    {
        const string Folder = "Assets/Data/Castle";

        [MenuItem("APC/Idea/Build Fun Config (성 맵 재미 기능)")]
        public static void Build()
        {
            var path = $"{Folder}/FunConfig_Castle.asset";
            var config = AssetDatabase.LoadAssetAtPath<FunConfig>(path);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<FunConfig>();
                AssetDatabase.CreateAsset(config, path);
            }
            Set(config, ("teams", Teams()), ("policies", Policies()), ("questList", Quests()), ("boosts", Boosts()));
            Set(AssetDatabase.LoadAssetAtPath<GameDatabase>($"{Folder}/GameDatabase_Castle.asset"), ("fun", config));
            AssetDatabase.SaveAssets();
            Debug.Log("[FunBuilder] 끝 — FunConfig_Castle · GameDatabase_Castle");
        }

        // ── 수치 모두 `임시` ─────────────────────────────

        static List<TeamDefinition> Teams() => new()
        {
            new() { personality = Personality.Hasty, displayName = "번개조", description = "이동 +{0:0}%", effect = TeamEffect.Walk, small = 0.1f, big = 0.2f },
            new() { personality = Personality.Relaxed, displayName = "꼼꼼조", description = "손 빠르기 +{0:0}%", effect = TeamEffect.Hand, small = 0.15f, big = 0.3f },
            new() { personality = Personality.MachineInept, displayName = "맨손조", description = "드는 상자 +{0:0}", effect = TeamEffect.Carry, small = 1f, big = 2f },
            new() { personality = Personality.Nocturnal, displayName = "올빼미조", description = "새벽 이동 +{0:0}%", effect = TeamEffect.NightWalk, small = 0.25f, big = 0.5f },
            new() { personality = Personality.Kleptomaniac, displayName = "눈썰미조", description = "경험치 +{0:0}%", effect = TeamEffect.Experience, small = 0.3f, big = 0.6f },
        };

        static List<PolicyDefinition> Policies() => new()
        {
            new() { displayName = "로켓 출근", badge = "이동", good = "알바 이동 속도 +30%", bad = "오늘 일급 2배", color = new(0.93f, 0.4f, 0.3f), walk = 0.3f, wage = 1f },
            new() { displayName = "짐 많이 들기", badge = "힘", good = "드는 상자 +2", bad = "이동 속도 -15%", color = new(0.75f, 0.5f, 0.25f), carry = 2, walk = -0.15f },
            new() { displayName = "꼼꼼 포장", badge = "값", good = "모든 상자 값 +20%", bad = "싣고 내리는 속도 -25%", color = new(0.35f, 0.65f, 0.4f), price = 0.2f, craftedPrice = 0.2f, hand = -0.25f },
            new() { displayName = "알뜰 운영", badge = "절약", good = "오늘 일급 -80%", bad = "이동 속도 -10%", color = new(0.3f, 0.6f, 0.6f), wage = -0.8f, walk = -0.1f },
            new() { displayName = "작업장의 날", badge = "작업대", good = "작업대 속도 +50% · 만든 상자 값 +20%", bad = "보통 상자 값 -20%", color = new(0.3f, 0.55f, 0.9f), station = 0.5f, craftedPrice = 0.2f, price = -0.2f, needsWorkshop = true },
            new() { displayName = "배움의 날", badge = "경력", good = "알바 경험치 2배", bad = "모든 상자 값 -10%", color = new(0.5f, 0.42f, 0.8f), experience = 1f, price = -0.1f, craftedPrice = -0.1f },
            new() { displayName = "손이 안 보여", badge = "손", good = "싣고 내리는 속도 +50%", bad = "드는 상자 -1", color = new(0.92f, 0.62f, 0.2f), hand = 0.5f, carry = -1 },
            new() { displayName = "간식 파티", badge = "기분", good = "이동 · 손 · 작업대 모두 +12%", bad = "오늘 일급 +60%", color = new(0.9f, 0.45f, 0.6f), walk = 0.12f, hand = 0.12f, station = 0.12f, wage = 0.6f },
            new() { displayName = "별난 하루", badge = "운", good = "황금 택배가 2배 자주", bad = "너구리도 2배 자주", color = new(0.95f, 0.72f, 0.15f), luck = 1f },
        };

        static List<QuestDefinition> Quests() => new()
        {
            new() { kind = QuestKind.Ship, text = "상자 {0}개 내보내기", amount = 40, reward = 120, weight = 1.2f },
            new() { kind = QuestKind.Color, text = "{1} 상자 {0}개 내보내기", amount = 16, reward = 100, weight = 1.2f },
            new() { kind = QuestKind.Trucks, text = "트럭 {0}대 꽉 채우기", amount = 5, reward = 110 },
            new() { kind = QuestKind.Crafted, text = "작업장 상자 {0}개 만들기", amount = 12, reward = 160, weight = 1.2f },
            new() { kind = QuestKind.Combo, text = "출고 콤보 {0}번 잇기", amount = 4, reward = 130, grows = false },
            new() { kind = QuestKind.RankUp, text = "알바 승급 {0}번", amount = 3, reward = 120 },
            new() { kind = QuestKind.Golden, text = "황금 택배 {0}개 열기", amount = 1, reward = 90, grows = false },
            new() { kind = QuestKind.Catch, text = "너구리 {0}마리 잡기", amount = 1, reward = 130, grows = false },
            new() { kind = QuestKind.BigOrder, text = "큰 주문 {0}개 성공", amount = 1, reward = 250, grows = false, weight = 0.6f },
            new() { kind = QuestKind.Train, text = "교육 {0}번 마치기", amount = 1, reward = 150, grows = false, weight = 0.5f },
            new() { kind = QuestKind.Hire, text = "알바 {0}명 더 뽑기", amount = 2, reward = 90, grows = false, weight = 0.7f },
        };

        static List<BoostDefinition> Boosts() => new()
        {
            new() { kind = BoostKind.Walk, displayName = "신바람", description = "이동 +50%", color = new(0.45f, 0.85f, 1f), value = 0.5f, seconds = 20f },
            new() { kind = BoostKind.Carry, displayName = "천하장사", description = "드는 상자 +2", color = new(1f, 0.6f, 0.35f), value = 2f, seconds = 25f },
            new() { kind = BoostKind.Hand, displayName = "번개손", description = "손 빠르기 2배", color = new(1f, 0.85f, 0.3f), value = 1f, seconds = 20f },
            new() { kind = BoostKind.Cash, displayName = "용돈", description = "돈 받기", color = new(0.55f, 0.9f, 0.5f), value = 80f, weight = 0.7f },
            new() { kind = BoostKind.Study, displayName = "열공", description = "경험치 +15", color = new(0.8f, 0.7f, 1f), value = 15f, weight = 0.7f },
        };
    }
}
