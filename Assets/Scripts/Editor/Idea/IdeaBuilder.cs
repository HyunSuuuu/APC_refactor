using System.Collections.Generic;
using System.IO;
using System.Reflection;
using APC.App;
using APC.Data;
using APC.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 아이디어 시연 만들기 (IdeaProposal): 모델 · 아이콘 · 프리팹(`Prefabs/Idea`) · 데이터(`Data/Idea`) · 시연 씬(`Scenes/IdeaDemo`).
    /// 기존 데이터는 고치지 않는다 — 목록(ObjectCatalog · GameDatabase)은 사본을 만들어 더한다. 다시 돌리면 `Data/Idea` 값이 여기 값으로 돌아간다.
    /// 메뉴: APC > Idea.
    /// </summary>
    public static class IdeaBuilder
    {
        const string DataFolder = "Assets/Data/Idea";
        const string IconFolder = IdeaShapes.Folder + "/Icons";
        const string ScenePath = "Assets/Scenes/IdeaDemo.unity";

        [MenuItem("APC/Idea/Build All (모델 · 데이터 · 씬 다시 만들기)")]
        public static void BuildAll()
        {
            var parts = BuildModels();
            BuildData(parts);
            BuildScene();
            AssetDatabase.SaveAssets();
            Debug.Log($"[IdeaBuilder] 끝 — 물건 {parts.Items.Count} · 작업대 {parts.Stations.Count} · 씬 {ScenePath}");
        }

        sealed class Parts
        {
            public Material Material;
            public Dictionary<string, GameObject> Items;
            public readonly Dictionary<StationKind, GameObject> Stations = new();
            public readonly Dictionary<string, GameObject> Prefabs = new();
            public Dictionary<string, Sprite> Icons;
        }

        static Parts BuildModels()
        {
            var parts = new Parts { Material = IdeaShapes.Material() };
            parts.Items = IdeaModels.Items(parts.Material);
            foreach (var spec in IdeaModels.Stations())
            {
                var prefab = IdeaModels.Station(spec, parts.Material);
                parts.Stations[spec.Kind] = prefab;
                parts.Prefabs[spec.Id] = prefab;
            }
            parts.Prefabs["TrainingRoom"] = IdeaModels.Training(parts.Material);
            foreach (var id in new[] { "LoadFresh", "LoadWarm", "LoadGift" }) parts.Prefabs[id] = IdeaModels.Dock(id);
            const string shark = "Assets/Prefabs/Trucks/Truck_Shark.prefab", capybara = "Assets/Prefabs/Trucks/Truck_Capybara.prefab";
            parts.Prefabs["Truck_Fresh"] = IdeaModels.Truck("Truck_Fresh", shark, Color.white);
            parts.Prefabs["Truck_Warm"] = IdeaModels.Truck("Truck_Warm", capybara, Color.white);
            parts.Prefabs["Truck_Gift"] = IdeaModels.Truck("Truck_Gift", capybara, new Color(0.86f, 0.7f, 1f));
            var shown = new Dictionary<string, GameObject>(parts.Items);
            foreach (var (name, prefab) in parts.Prefabs) if (!name.StartsWith("Truck_") && !name.StartsWith("Load")) shown[name] = prefab;
            parts.Icons = BakeIcons(shown);
            AssetDatabase.SaveAssets();
            return parts;
        }

        // ── 아이콘: 투명 바탕 (검정 · 하양 바탕으로 두 번 찍어 알파를 구한다) ─────────────────────────────

        const int IconSize = 256;

        internal static Dictionary<string, Sprite> BakeIcons(Dictionary<string, GameObject> prefabs)
        {
            var icons = new Dictionary<string, Sprite>();
            Directory.CreateDirectory(IconFolder);
            var preview = new PreviewRenderUtility();
            try
            {
                preview.camera.fieldOfView = 25f;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                (preview.camera.nearClipPlane, preview.camera.farClipPlane) = (0.1f, 100f);
                (preview.lights[0].intensity, preview.lights[1].intensity) = (1.2f, 0.6f);
                preview.lights[0].transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                preview.ambientColor = new Color(0.45f, 0.45f, 0.45f);
                foreach (var (name, prefab) in prefabs) icons[name] = Bake(preview, name, prefab);
            }
            finally
            {
                preview.Cleanup();
            }
            return icons;
        }

        static Sprite Bake(PreviewRenderUtility preview, string name, GameObject prefab)
        {
            var path = $"{IconFolder}/{name}.png";
            var go = preview.InstantiatePrefabInScene(prefab);
            foreach (var text in go.GetComponentsInChildren<TMPro.TMP_Text>(true)) text.gameObject.SetActive(false);
            var bounds = new Bounds();
            var any = false;
            foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
            {
                if (!any) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                any = true;
            }
            var turn = Quaternion.Euler(30f, -25f, 0f);
            // 화면에 꽉 차게: 상자 꼭짓점 8개를 화면 방향으로 잰다
            var half = 0f;
            for (var i = 0; i < 8; i++)
            {
                var corner = Quaternion.Inverse(turn) * Vector3.Scale(bounds.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1));
                half = Mathf.Max(half, Mathf.Abs(corner.x), Mathf.Abs(corner.y));
            }
            var distance = half * 1.06f / Mathf.Tan(preview.camera.fieldOfView * 0.5f * Mathf.Deg2Rad) + bounds.extents.magnitude * 0.6f;
            preview.camera.transform.SetPositionAndRotation(bounds.center - turn * Vector3.forward * distance, turn);
            var black = Shot(Color.black);
            var white = Shot(Color.white);
            Object.DestroyImmediate(go);

            var a = black.GetPixels();
            var b = white.GetPixels();
            for (var i = 0; i < a.Length; i++)
            {
                var alpha = Mathf.Clamp01(1f - Mathf.Max(b[i].r - a[i].r, Mathf.Max(b[i].g - a[i].g, b[i].b - a[i].b)));
                a[i] = alpha > 0.004f ? new Color(Mathf.Clamp01(a[i].r / alpha), Mathf.Clamp01(a[i].g / alpha), Mathf.Clamp01(a[i].b / alpha), alpha) : Color.clear;
            }
            var icon = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            icon.SetPixels(a);
            File.WriteAllBytes(path, icon.EncodeToPNG());
            Object.DestroyImmediate(black);
            Object.DestroyImmediate(white);
            Object.DestroyImmediate(icon);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true; // 작업대 위 그림은 멀리서 작게 보인다
            importer.maxTextureSize = 256;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);

            Texture2D Shot(Color back)
            {
                preview.camera.backgroundColor = back;
                preview.BeginStaticPreview(new Rect(0, 0, IconSize, IconSize));
                preview.camera.Render();
                return preview.EndStaticPreview();
            }
        }

        // ── 데이터 (수치 모두 `임시`) ─────────────────────────────

        static T Load<T>(string name) where T : ScriptableObject
        {
            Directory.CreateDirectory(DataFolder);
            var path = $"{DataFolder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        internal static T Set<T>(T target, params (string field, object value)[] values) where T : Object
        {
            foreach (var (field, value) in values)
            {
                var info = typeof(T).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (info == null) throw new System.MissingFieldException(typeof(T).Name, field);
                info.SetValue(target, value);
            }
            EditorUtility.SetDirty(target);
            return target;
        }

        static void BuildData(Parts parts)
        {
            ItemDefinition Item(string id, string name, string model, Color color, int price, bool material) => Set(Load<ItemDefinition>($"Item_{id}"),
                ("id", id), ("displayName", name), ("tapeColor", color), ("icon", parts.Icons[model]), ("unitPrice", price), ("material", material),
                ("modelScale", 1f), ("boxModel", parts.Items[model]), ("boxMaterial", parts.Material));

            Color cold = new Color32(82, 170, 240, 255), hot = new Color32(240, 122, 44, 255), gift = new Color32(126, 88, 190, 255);
            var coldBox = Item("ColdPackBox", "냉팩 상자", "PackBox_Cold", cold, 0, true);
            var hotBox = Item("HotPackBox", "온팩 상자", "PackBox_Hot", hot, 0, true);
            var coldPack = Item("ColdPack", "냉팩", "Pack_Cold", cold, 0, true);
            var frozen = Item("FrozenPack", "얼린 냉팩", "Pack_Frozen", cold, 0, true);
            var hotPack = Item("HotPack", "온팩", "Pack_Hot", hot, 0, true);
            var heated = Item("HeatedPack", "데운 온팩", "Pack_Heated", hot, 0, true);
            var fish = Item("Fish", "생선 바구니", "Goods_Fish", cold, 0, true);
            var iceCream = Item("IceCream", "아이스크림 통", "Goods_IceCream", cold, 0, true);
            var bun = Item("Bun", "찐빵 찜기", "Goods_Bun", hot, 0, true);
            var lunch = Item("Lunch", "도시락", "Goods_Lunch", hot, 0, true);
            var fresh = Item("BoxFresh", "신선 상자", "Box_Fresh", cold, 45, false);
            var warm = Item("BoxWarm", "온기 상자", "Box_Warm", hot, 60, false);
            var set = Item("BoxGift", "선물 세트", "Box_Gift", gift, 140, false);

            CompanyDefinition Company(string id, string name, int level, ItemDefinition item, int price, string truck, int[] capacity, float[] back) => Set(Load<CompanyDefinition>($"Company_{id}"),
                ("id", id), ("displayName", name), ("unlockLevel", level), ("weight", 0), ("items", new List<ItemDefinition> { item }), // 비중 0 = 하차 트럭으로는 안 온다
                ("contractUnitPrice", price), ("truckModels", new[] { parts.Prefabs[truck], parts.Prefabs[truck], parts.Prefabs[truck], parts.Prefabs[truck] }),
                ("outboundCapacity", capacity), ("outboundReturnSeconds", back), ("shelfAreaId", ""));

            var freshCompany = Company("Fresh", "신선", 5, fresh, 45, "Truck_Fresh", new[] { 12, 16, 24, 32 }, new[] { 20f, 16f, 12f, 10f });
            var warmCompany = Company("Warm", "온기", 9, warm, 60, "Truck_Warm", new[] { 12, 16, 24, 32 }, new[] { 20f, 16f, 12f, 10f });
            var giftCompany = Company("Gift", "선물", 13, set, 140, "Truck_Gift", new[] { 6, 8, 12, 16 }, new[] { 20f, 16f, 12f, 10f });

            var workshop = Set(Load<WorkshopConfig>("WorkshopConfig"),
                ("stations", new List<StationInfo>
                {
                    new() { kind = StationKind.Open, displayName = "개봉대", objectId = "StationOpen", needsWorker = true, staffOrder = 2 },
                    new() { kind = StationKind.Chill, displayName = "냉장고", objectId = "StationChill", needsWorker = false, staffOrder = 9 },
                    new() { kind = StationKind.Pack, displayName = "조합대", objectId = "StationPack", needsWorker = true, staffOrder = 0 },
                    new() { kind = StationKind.Heat, displayName = "온장고", objectId = "StationHeat", needsWorker = false, staffOrder = 9 },
                    new() { kind = StationKind.Gift, displayName = "선물 포장대", objectId = "StationGift", needsWorker = true, staffOrder = 1 },
                }),
                ("recipes", new List<StationRecipe>
                {
                    Recipe("OpenCold", StationKind.Open, 4f, 5, coldPack, 4, 16, false, In("냉팩 상자", 1, 4, coldBox)),
                    Recipe("OpenHot", StationKind.Open, 4f, 9, hotPack, 4, 16, false, In("온팩 상자", 1, 4, hotBox)),
                    Recipe("Chill", StationKind.Chill, 8f, 5, frozen, 4, 12, true, In("냉팩", 4, 12, coldPack)),
                    Recipe("Heat", StationKind.Heat, 8f, 9, heated, 4, 12, true, In("온팩", 4, 12, hotPack)),
                    Recipe("PackFresh", StationKind.Pack, 3f, 5, fresh, 1, 8, false, In("얼린 냉팩", 1, 8, frozen), In("냉동 상품", 1, 8, fish, iceCream)),
                    Recipe("PackWarm", StationKind.Pack, 3f, 9, warm, 1, 8, false, In("데운 온팩", 1, 8, heated), In("온기 상품", 1, 8, bun, lunch)),
                    Recipe("Gift", StationKind.Gift, 5f, 13, set, 1, 6, false, In("신선 상자", 1, 4, fresh), In("온기 상자", 1, 4, warm)),
                }),
                ("lines", new List<MaterialLine>
                {
                    new() { displayName = "신선 라인", packBox = coldBox, packPerBox = 4, packs = new[] { coldPack, frozen }, goods = new[] { fish, iceCream }, product = fresh, stations = new[] { StationKind.Open, StationKind.Chill, StationKind.Pack } },
                    new() { displayName = "온기 라인", packBox = hotBox, packPerBox = 4, packs = new[] { hotPack, heated }, goods = new[] { bun, lunch }, product = warm, stations = new[] { StationKind.Open, StationKind.Heat, StationKind.Pack } },
                }),
                ("weathers", new List<WeatherDefinition>
                {
                    new() { displayName = "맑은 날", weight = 1f, color = new Color32(70, 156, 92, 255), message = "오늘은 맑은 날. 값은 그대로예요" },
                    new() { displayName = "더운 날", weight = 2f, color = new Color32(232, 112, 48, 255), favored = new[] { fresh }, bonus = 0.5f, message = "오늘은 더운 날! 신선 상자가 비싸요" },
                    new() { displayName = "추운 날", weight = 2f, color = new Color32(60, 116, 190, 255), favored = new[] { warm }, bonus = 0.5f, message = "오늘은 추운 날! 온기 상자가 비싸요" },
                    new() { displayName = "선물하는 날", weight = 1f, color = gift, favored = new[] { set }, bonus = 0.3f, message = "오늘은 선물하는 날! 선물 세트가 비싸요" },
                }));

            var traits = Set(Load<TraitConfig>("TraitConfig"),
                ("traits", new List<TraitDefinition>
                {
                    Trait(TraitId.Muscle, "근육맨", "한 번에 {0}개 더 든다", "근", "하차 · 상차", 1f, 2f, 4f),
                    Trait(TraitId.SwiftFoot, "빠른 발", "이동 속도 +{0}%", "발", "모든 장소", 10f, 20f, 35f),
                    Trait(TraitId.IronMental, "강철 멘탈", "스트레스 한도 +{0}", "멘", "모든 장소", 20f, 40f, 80f),
                    Trait(TraitId.Mindless, "무념무상", "일해도 {0}% 확률로 스트레스가 안 쌓인다", "무", "모든 장소", 10f, 20f, 35f),
                    Trait(TraitId.LastSpurt, "막판 스퍼트", "트럭이 80% 넘게 차면 이동 속도 +{0}%", "막", "상차", 20f, 35f, 50f, 0.8f),
                    Trait(TraitId.Alert, "위기 감지", "하차 팔레트가 90% 넘게 차면 이동 속도 +{0}%", "위", "하차", 20f, 35f, 50f, 0.9f),
                    Trait(TraitId.FreshHand, "신선 담당", "개봉 · 조합 속도 +{0}%", "신", "신선 작업장", 20f, 40f, 70f, 0f, true),
                    Trait(TraitId.Lecturer, "명강사", "가르칠 때 새 특성이 골드 이상일 확률 +{0}%", "강", "교육장", 5f, 10f, 20f, 0f, true),
                    Trait(TraitId.Thrifty, "짠돌이", "일급 -{0}%", "짠", "모든 장소", 10f, 20f, 30f),
                    Trait(TraitId.Handy, "뚝딱이", "고장 난 것을 직접 {0}초 만에 고친다", "뚝", "모든 장소", 45f, 30f, 15f, 0f, true),
                }),
                ("personalities", new List<PersonalityDefinition>
                {
                    new() { id = Personality.Hasty, displayName = "성급함", description = "이동 단계 +2 / 정확도 -5%", moveSteps = 2, accuracy = -5 },
                    new() { id = Personality.Relaxed, displayName = "느긋함", description = "스트레스 한도 +20 / 이동 단계 -1", stressMax = 20, moveSteps = -1 },
                    new() { id = Personality.MachineInept, displayName = "기계치", description = "일급 -15% / 분류 · 지게차 정확도 -10%", machineAccuracy = -10, wageRate = -0.15f },
                    new() { id = Personality.Nocturnal, displayName = "야행성", description = "새벽 이동 단계 +3 / 오전 · 오후 -1", nightSteps = 3, daySteps = -1 },
                    new() { id = Personality.Kleptomaniac, displayName = "도벽", description = "이동 단계 +1 · 일급 -20% / 2% 확률로 슬쩍 (상자 값 절반)", moveSteps = 1, wageRate = -0.2f, theftChance = 0.02f },
                }));

            var growth = Set(Load<GrowthConfig>("GrowthConfig"),
                ("perks", new List<PerkDefinition>
                {
                    Perk(PerkKind.StationSpeed, "손발 척척", "모든 작업대 속도 +{0}%", "작업", new Color32(40, 140, 142, 255), 0.15f, 3),
                    Perk(PerkKind.StaffWalk, "새 운동화", "모든 알바 이동 속도 +{0}%", "이동", new Color32(82, 150, 220, 255), 0.1f, 3),
                    Perk(PerkKind.StaffCarry, "큰 앞치마", "모든 알바가 {0}개 더 든다", "적재", new Color32(196, 120, 60, 255), 1f, 2),
                    Perk(PerkKind.FreshPrice, "단골 식당", "작업장 완성품 값 +{0}%", "신선", new Color32(60, 116, 190, 255), 0.1f, 3),
                    Perk(PerkKind.BoxPrice, "계약 갱신", "일반 상자 값 +{0}%", "상자", new Color32(214, 70, 66, 255), 0.1f, 3),
                    Perk(PerkKind.Training, "속성 과정", "교육 시간 -{0}%", "교육", new Color32(126, 88, 190, 255), 0.25f, 2),
                    Perk(PerkKind.RushTime, "여유 있는 손님", "급한 주문 시간 +{0}%", "주문", new Color32(232, 112, 48, 255), 0.25f, 2),
                    Perk(PerkKind.Rest, "간식 상자", "스트레스가 {0}% 덜 쌓인다", "휴식", new Color32(70, 156, 92, 255), 0.1f, 3),
                    Perk(PerkKind.Cash, "투자 유치", "바로 현금 (₩{0} × 레벨)", "현금", new Color32(200, 150, 30, 255), 60f, 99),
                }));

            Database(parts, workshop, traits, growth, freshCompany, warmCompany, giftCompany);
        }

        internal static RecipeInput In(string label, int count, int capacity, params ItemDefinition[] items) => new() { label = label, count = count, capacity = capacity, items = items };

        internal static StationRecipe Recipe(string id, StationKind kind, float seconds, int level, ItemDefinition output, int count, int capacity, bool partial, params RecipeInput[] inputs)
            => new() { id = id, kind = kind, seconds = seconds, unlockLevel = level, output = output, outputCount = count, outputCapacity = capacity, partialBatch = partial, inputs = inputs };

        internal static TraitDefinition Trait(TraitId id, string name, string text, string badge, string place, float silver, float gold, float platinum, float threshold = 0f, bool conditional = false)
            => new() { id = id, displayName = name, description = text, badge = badge, bestPlace = place, values = new[] { silver, gold, platinum }, threshold = threshold, conditional = conditional || threshold > 0f };

        internal static PerkDefinition Perk(PerkKind kind, string name, string text, string badge, Color color, float value, int max)
            => new() { kind = kind, displayName = name, description = text, badge = badge, color = color, value = value, maxStack = max };

        // 기존 목록은 사본에 더한다 — 원본 에셋은 그대로 (RulesTests가 원본을 검사)
        static void Database(Parts parts, WorkshopConfig workshop, TraitConfig traits, GrowthConfig growth, CompanyDefinition fresh, CompanyDefinition warm, CompanyDefinition gift)
        {
            var catalog = Copy(BuildKit.Database.Objects, "ObjectCatalog_Idea");
            var objects = (List<ObjectDefinition>)typeof(ObjectCatalog).GetField("objects", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(catalog);
            catalog.Get("SortStation").unlockLevel = 1; // 추가 아이디어: 꺼 둔 분류 작업대를 연다
            Station("StationOpen", "개봉대", 250, 5, new Vector2(3f, 1.5f));
            Station("StationChill", "냉장고", 250, 5, new Vector2(3f, 1.5f));
            Station("StationPack", "조합대", 300, 5, new Vector2(4f, 1.5f));
            Station("StationHeat", "온장고", 250, 9, new Vector2(3f, 1.5f));
            Station("StationGift", "선물 포장대", 400, 13, new Vector2(3f, 1.5f));
            Add("TrainingRoom", "교육장", 600, 5, new Vector2(6f, 5f), BodyWalk.Colliders, 3);
            Dock("LoadFresh", "상차 신선", fresh);
            Dock("LoadWarm", "상차 온기", warm);
            Dock("LoadGift", "상차 선물", gift);
            EditorUtility.SetDirty(catalog);

            var database = Copy(BuildKit.Database, "GameDatabase_Idea");
            Set(database, ("objects", catalog), ("workshop", workshop), ("traits", traits), ("growth", growth));
            foreach (var company in new[] { fresh, warm, gift }) database.Companies.Add(company);

            void Station(string id, string name, int price, int level, Vector2 body) => Add(id, name, price, level, body, BodyWalk.Block, 100);

            void Add(string id, string name, int price, int level, Vector2 body, BodyWalk walk, int max) => objects.Add(new ObjectDefinition
            {
                id = id, displayName = name, kind = ObjectKind.Function, body = body, walk = walk, zones = ObjectZone.Empty, price = price, priceRate = 1.25f,
                unlockLevel = level, maxCount = max, prefab = parts.Prefabs[id], icon = parts.Icons[id],
            });

            void Dock(string id, string name, CompanyDefinition company)
            {
                var copy = JsonUtility.FromJson<ObjectDefinition>(JsonUtility.ToJson(catalog.Get("LoadBlue")));
                (copy.id, copy.displayName, copy.company, copy.prefab, copy.unlockLevel, copy.startCount) = (id, name, company, parts.Prefabs[id], company.UnlockLevel, 0);
                objects.Add(copy);
            }
        }

        static T Copy<T>(T source, string name) where T : ScriptableObject
        {
            var copy = Load<T>(name);
            EditorUtility.CopySerialized(source, copy);
            copy.name = name;
            EditorUtility.SetDirty(copy);
            return copy;
        }

        // ── 시연 씬: Game 씬 사본 ─────────────────────────────

        [MenuItem("APC/Idea/Build Scene (데이터는 그대로, 씬만)")]
        static void BuildScene()
        {
            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
            EditorSceneManager.SaveScene(scene, ScenePath, true);
            scene = EditorSceneManager.OpenScene(ScenePath);

            var scope = new SerializedObject(Object.FindFirstObjectByType<GameLifetimeScope>());
            var holder = new GameObject("Holder").AddComponent<IdeaLifetimeScope>();
            scope.FindProperty("m_Script").objectReferenceValue = MonoScript.FromMonoBehaviour(holder); // 값은 그대로 두고 종류만
            scope.ApplyModifiedPropertiesWithoutUndo();
            Object.DestroyImmediate(holder.gameObject);

            BuildKit.SetRef(Object.FindFirstObjectByType<Core.GameManager>(), "database", AssetDatabase.LoadAssetAtPath<GameDatabase>($"{DataFolder}/GameDatabase_Idea.asset")); // 씬을 연 뒤에 — 여는 동안 안 쓰는 에셋이 내려간다
            var save = new SerializedObject(Object.FindFirstObjectByType<Core.GameSave>());
            save.FindProperty("loadOnStart").boolValue = false;
            save.FindProperty("writeSave").boolValue = false;
            save.ApplyModifiedPropertiesWithoutUndo();

            PlaceHud(new GameObject("IdeaDemo").AddComponent<IdeaDemo>());
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>아이디어 화면을 그 씬 규칙(`stage`) 밑에 놓는다.</summary>
        internal static void PlaceHud(IdeaStage stage)
        {
            var hud = new GameObject("IdeaHud").AddComponent<IdeaHud>();
            hud.transform.SetParent(stage.transform, false);
            BuildKit.SetRef(hud, "demo", stage);
            BuildKit.SetRef(hud, "titleFont", AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/TmoneyRoundWindExtraBold SDF.asset"));
            BuildKit.SetRef(hud, "bodyFont", AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/SUITE-Medium SDF.asset"));
        }
    }
}
