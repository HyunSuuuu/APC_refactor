using System.Collections.Generic;
using System.Reflection;
using APC.App;
using APC.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static APC.EditorTools.IdeaBuilder;

namespace APC.EditorTools
{
    /// <summary>
    /// 성 맵 작업장 만들기 (2026-12-25 사용자): 큰 냉장고 · 온장고 · 둘레에 놓는 작업대 · 교육장 프리팹(`Prefabs/Castle`), 레시피 · 특성 · 성장 카드 설정(`Data/Castle`), `NewGame` 씬 컨테이너.
    /// 재료 물건 · 상자 모습은 `Data/Idea`의 것을 같이 쓴다. 다시 돌리면 값이 여기 값으로 돌아간다. 메뉴: APC > Idea.
    /// </summary>
    public static class WebBuilder
    {
        const string DataFolder = "Assets/Data/Castle", ItemFolder = "Assets/Data/Idea", ScenePath = "Assets/Scenes/NewGame.unity";

        [MenuItem("APC/Idea/Build Castle Web (성 맵 냉장고 · 온장고 · 교육장)")]
        public static void BuildAll()
        {
            var material = IdeaShapes.Material();
            var hubs = WebModels.Hubs(material);
            var benches = WebModels.Benches(material);
            var academy = WebModels.Academy(material);
            BuildData();
            Catalog(hubs[0], hubs[1], benches, academy);
            AssetDatabase.SaveAssets();
            BuildScene();
            FullMapSelfTest.Run(); // 배치가 안 겹치는지
            Debug.Log("[WebBuilder] 끝 — 큰 냉장고 · 큰 온장고 · 작업대 · 교육장 · 데이터 · NewGame 씬");
        }

        static T Load<T>(string name) where T : ScriptableObject
        {
            var path = $"{DataFolder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static T Find<T>(string folder, string name) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>($"{folder}/{name}.asset");
            return asset != null ? asset : throw new System.IO.FileNotFoundException($"{folder}/{name}");
        }

        // ── 데이터 (수치 모두 `임시`) ─────────────────────────────

        static void BuildData()
        {
            ItemDefinition Item(string id) => Find<ItemDefinition>(ItemFolder, $"Item_{id}");
            ItemDefinition coldBox = Item("ColdPackBox"), hotBox = Item("HotPackBox"), coldPack = Item("ColdPack"), frozen = Item("FrozenPack"), hotPack = Item("HotPack"), heated = Item("HeatedPack");
            ItemDefinition fish = Item("Fish"), iceCream = Item("IceCream"), bun = Item("Bun"), lunch = Item("Lunch");
            ItemDefinition fresh = Find<ItemDefinition>(DataFolder, "Item_E"), warm = Find<ItemDefinition>(DataFolder, "Item_F");
            // 갓 만든 것을 바로 싣는다 — 적재함이 없으므로 트럭 한 대가 받는 수를 줄인다
            foreach (var (company, price) in new[] { ("Company_E", 40), ("Company_F", 48) })
                Set(Find<CompanyDefinition>(DataFolder, company), ("contractUnitPrice", price), ("outboundCapacity", new[] { 10, 16, 24, 32 }), ("outboundReturnSeconds", new[] { 24f, 18f, 14f, 10f }));

            // 재료 없는 레시피 = 가운데의 공급칸 (`Workstation.Supply`). 순서 = 진열대 왼쪽부터 (`WebModels.Hub`)
            StationRecipe Supply(StationKind hub, ItemDefinition item, int capacity) => Recipe($"Supply{item.Id}", hub, 1f, 1, item, 1, capacity, false);
            var workshop = Set(Load<WorkshopConfig>("WorkshopConfig_Castle"),
                ("stations", new List<StationInfo>
                {
                    new() { kind = StationKind.Open, displayName = "개봉대", needsWorker = true, staffOrder = 2 },
                    new() { kind = StationKind.Chill, displayName = "큰 냉장고", needsWorker = false, staffOrder = 9 },
                    new() { kind = StationKind.Pack, displayName = "조합대", needsWorker = true, staffOrder = 0 },
                    new() { kind = StationKind.Heat, displayName = "큰 온장고", needsWorker = false, staffOrder = 9 },
                }),
                ("recipes", new List<StationRecipe>
                {
                    Supply(StationKind.Chill, coldBox, 8), Supply(StationKind.Chill, fish, 10), Supply(StationKind.Chill, iceCream, 10),
                    Recipe("Chill", StationKind.Chill, 3f, 1, frozen, 4, 20, true, In("냉팩", 4, 20, coldPack)),
                    Supply(StationKind.Heat, hotBox, 8), Supply(StationKind.Heat, bun, 10), Supply(StationKind.Heat, lunch, 10),
                    Recipe("Heat", StationKind.Heat, 3f, 1, heated, 4, 20, true, In("온팩", 4, 20, hotPack)),
                    Recipe("OpenCold", StationKind.Open, 4f, 1, coldPack, 4, 16, false, In("냉팩 상자", 1, 4, coldBox)),
                    Recipe("OpenHot", StationKind.Open, 4f, 1, hotPack, 4, 16, false, In("온팩 상자", 1, 4, hotBox)),
                    Recipe("PackCold", StationKind.Pack, 3f, 1, fresh, 1, 10, false, In("냉동 상품", 1, 6, fish, iceCream), In("얼린 냉팩", 1, 6, frozen)),
                    Recipe("PackWarm", StationKind.Pack, 3f, 1, warm, 1, 10, false, In("온기 상품", 1, 6, bun, lunch), In("데운 온팩", 1, 6, heated)),
                }),
                ("lines", new List<MaterialLine>
                {
                    new() { displayName = "냉동 라인", packBox = coldBox, packPerBox = 4, packs = new[] { coldPack, frozen }, goods = new[] { fish, iceCream }, product = fresh, stations = new[] { StationKind.Open, StationKind.Chill, StationKind.Pack } },
                    new() { displayName = "온기 라인", packBox = hotBox, packPerBox = 4, packs = new[] { hotPack, heated }, goods = new[] { bun, lunch }, product = warm, stations = new[] { StationKind.Open, StationKind.Heat, StationKind.Pack } },
                }),
                ("materialShare", 0f), // 재료는 트럭에 섞이지 않고 큰 냉장고 · 온장고가 상자를 뜯어 내놓는다
                ("rushInterval", 0f),  // 급한 주문은 성 맵의 큰 주문(`BigOrder`)이 대신한다
                ("weathers", new List<WeatherDefinition>
                {
                    new() { displayName = "맑은 날", weight = 1f, color = new Color32(70, 156, 92, 255), message = "오늘은 맑은 날. 값은 그대로예요" },
                    new() { displayName = "더운 날", weight = 2f, color = new Color32(232, 112, 48, 255), favored = new[] { fresh }, bonus = 0.5f, message = "오늘은 더운 날! 냉동 상자가 비싸요" },
                    new() { displayName = "추운 날", weight = 2f, color = new Color32(60, 116, 190, 255), favored = new[] { warm }, bonus = 0.5f, message = "오늘은 추운 날! 온기 상자가 비싸요" },
                }));

            // 성 맵에는 스트레스 · 고장이 없다 → 강철 멘탈 · 무념무상 · 뚝딱이를 빼고 덤 장인 · 길잡이 · 빠른 손을 넣는다
            var traits = Set(Load<TraitConfig>("TraitConfig_Castle"),
                ("traits", new List<TraitDefinition>
                {
                    Trait(TraitId.Muscle, "근육맨", "한 번에 {0}개 더 든다", "근", "하차 · 상차", 1f, 2f, 3f),
                    Trait(TraitId.SwiftFoot, "빠른 발", "이동 속도 +{0}%", "발", "모든 장소", 10f, 20f, 35f),
                    Trait(TraitId.Guide, "길잡이", "빈손일 때 이동 속도 +{0}%", "길", "하차 · 보관", 20f, 35f, 55f),
                    Trait(TraitId.QuickHands, "빠른 손", "싣고 내리는 속도 +{0}%", "손", "하차 · 상차", 25f, 50f, 90f),
                    Trait(TraitId.LastSpurt, "막판 스퍼트", "트럭이 80% 넘게 차면 이동 속도 +{0}%", "막", "상차", 20f, 35f, 50f, 0.8f),
                    Trait(TraitId.Alert, "위기 감지", "분류기 입구가 90% 넘게 차면 이동 속도 +{0}%", "위", "하차 · 보관", 20f, 35f, 50f, 0.9f),
                    Trait(TraitId.FreshHand, "신선 담당", "개봉 · 조합 속도 +{0}%", "신", "냉장고 · 온장고", 20f, 40f, 70f, 0f, true),
                    Trait(TraitId.Extra, "덤 장인", "조합할 때 {0}% 확률로 하나 더 만든다", "덤", "냉장고 · 온장고", 8f, 15f, 25f, 0f, true),
                    Trait(TraitId.Lecturer, "명강사", "가르칠 때 새 특성이 골드 이상일 확률 +{0}%", "강", "교육장", 5f, 10f, 20f, 0f, true),
                    Trait(TraitId.Thrifty, "짠돌이", "일급 -{0}%", "짠", "모든 장소", 10f, 20f, 30f),
                }),
                ("personalities", new List<PersonalityDefinition>
                {
                    new() { id = Personality.Hasty, displayName = "성급함", description = "이동 단계 +2 / 작업대에서 가끔 실수", moveSteps = 2, accuracy = -5 },
                    new() { id = Personality.Relaxed, displayName = "느긋함", description = "일급 -15% / 이동 단계 -1", moveSteps = -1, wageRate = -0.15f },
                    new() { id = Personality.MachineInept, displayName = "기계치", description = "일급 -20% / 작업대에서 자주 실수", accuracy = -15, wageRate = -0.2f },
                    new() { id = Personality.Nocturnal, displayName = "야행성", description = "새벽 이동 단계 +3 / 오전 · 오후 -1", nightSteps = 3, daySteps = -1 },
                    new() { id = Personality.Kleptomaniac, displayName = "도벽", description = "이동 단계 +1 · 일급 -20% / 2% 확률로 슬쩍 (상자 값 절반)", moveSteps = 1, wageRate = -0.2f, theftChance = 0.02f },
                }));

            var growth = Set(Load<GrowthConfig>("GrowthConfig_Castle"),
                ("perks", new List<PerkDefinition>
                {
                    Perk(PerkKind.StationSpeed, "손발 척척", "모든 작업대 속도 +{0}%", "작업", new Color32(40, 140, 142, 255), 0.15f, 3),
                    Perk(PerkKind.StaffWalk, "새 운동화", "모든 알바 이동 속도 +{0}%", "이동", new Color32(82, 150, 220, 255), 0.1f, 3),
                    Perk(PerkKind.StaffCarry, "큰 앞치마", "모든 알바가 {0}개 더 든다", "적재", new Color32(196, 120, 60, 255), 1f, 2),
                    Perk(PerkKind.FreshPrice, "단골 식당", "냉동 · 온기 상자 값 +{0}%", "신선", new Color32(60, 116, 190, 255), 0.1f, 3),
                    Perk(PerkKind.BoxPrice, "계약 갱신", "일반 상자 값 +{0}%", "상자", new Color32(214, 70, 66, 255), 0.1f, 3),
                    Perk(PerkKind.Training, "속성 과정", "교육 시간 -{0}%", "교육", new Color32(126, 88, 190, 255), 0.25f, 2),
                    Perk(PerkKind.Cash, "투자 유치", "바로 현금 (₩{0} × 레벨)", "현금", new Color32(200, 150, 30, 255), 60f, 99),
                }));

            Set(Find<FullMapConfig>(DataFolder, "FullMapConfig_Castle"), ("webStaff", 8));
            Set(Find<GameDatabase>(DataFolder, "GameDatabase_Castle"), ("workshop", workshop), ("traits", traits), ("growth", growth));
        }

        /// <summary>성 카탈로그의 두 창고 · 교육장 프리팹을 바꿔 끼우고, 그 둘레에 놓는 작업대를 더한다 (`home` = 놓을 수 있는 작업장).</summary>
        static void Catalog(GameObject cold, GameObject warm, (string id, string home, StationKind kind, GameObject prefab)[] benches, GameObject academy)
        {
            var catalog = Find<ObjectCatalog>(DataFolder, "ObjectCatalog_Castle");
            var hub = new Vector2(8f, 9.6f); // 건물 + 앞 진열대
            Swap(Site.CastleStages.Cold, "큰 냉장고", cold, hub, BodyWalk.Colliders);
            Swap(Site.CastleStages.Warm, "큰 온장고", warm, hub, BodyWalk.Colliders);
            Swap(Site.CastleStages.Training, "교육장", academy, new Vector2(12f, 12f), BodyWalk.Block);

            var prefabs = new Dictionary<string, GameObject>();
            foreach (var bench in benches) prefabs[bench.id] = bench.prefab;
            var icons = BakeIcons(prefabs);
            var objects = (List<ObjectDefinition>)typeof(ObjectCatalog).GetField("objects", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(catalog);
            objects.RemoveAll(definition => prefabs.ContainsKey(definition.id));
            foreach (var (id, home, kind, prefab) in benches)
                objects.Add(new ObjectDefinition
                {
                    id = id, displayName = kind == StationKind.Open ? "개봉대" : "조합대", kind = ObjectKind.Function, body = new Vector2(kind == StationKind.Open ? 3f : 4f, 1.5f),
                    walk = BodyWalk.Block, zones = ObjectZone.Empty, home = home, maxCount = 9, prefab = prefab, icon = icons[id],
                });
            EditorUtility.SetDirty(catalog);

            void Swap(string id, string name, GameObject prefab, Vector2 body, BodyWalk walk)
            {
                var definition = catalog.Get(id);
                (definition.displayName, definition.prefab, definition.body, definition.walk) = (name, prefab, body, walk);
            }
        }

        [MenuItem("APC/Idea/Build Castle Scene (씬 컨테이너만)")]
        static void BuildScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var scope = Object.FindFirstObjectByType<FullMapLifetimeScope>();
            if (scope is not CastleLifetimeScope)
            {
                var so = new SerializedObject(scope);
                var holder = new GameObject("Holder").AddComponent<CastleLifetimeScope>();
                so.FindProperty("m_Script").objectReferenceValue = MonoScript.FromMonoBehaviour(holder); // 값은 그대로 두고 종류만
                so.ApplyModifiedPropertiesWithoutUndo();
                Object.DestroyImmediate(holder.gameObject);
            }
            var old = GameObject.Find("CastleIdea");
            if (old != null) Object.DestroyImmediate(old);
            IdeaBuilder.PlaceHud(new GameObject("CastleIdea").AddComponent<UI.CastleIdea>());
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
