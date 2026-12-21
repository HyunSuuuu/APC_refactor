using System.Collections.Generic;
using APC.Contracts;
using APC.Data;
using APC.Logistics;
using APC.Orders;
using APC.Site;
using APC.UI;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static APC.EditorTools.BuildKit;
using APC.Visuals;

namespace APC.EditorTools
{
    /// <summary>
    /// SiteLayout(config)대로 부지를 씬에 굽는다: 시작 모듈은 프리팹 인스턴스로. 잠긴 칸은 비워 두고, 해금 · 울타리는 실행 중 SiteUnlocker가 한다.
    /// 해금은 실행 중 SiteGrid.Unlock이 모듈 프리팹을 붙인다. "Site" 오브젝트를 지우고 다시 만들므로 여러 번 실행해도 같다.
    /// 모듈 내용(존 · 시설)을 바꾸려면 씬이 아니라 모듈 프리팹(Assets/Prefabs/Modules)을 고친다.
    /// </summary>
    public static class SiteBuilder
    {
        [MenuItem("APC/Setup/Build Site")]
        static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildInternal();
        }

        /// <summary>대화상자 없이 실행 (MCP · 자동화용).</summary>
        public static void BuildInternal()
        {
            var database = Database;
            var layout = database.Site;
            var size = layout.CellSize;

            StandardModules.ShelfPrefab();
            StandardModules.TruckPrefab();
            StandardModules.OutboundTruckPrefab();
            StandardModules.CashBundlePrefab();
            var fencePrefab = StandardModules.ConstructionFencePrefab();
            StandardModules.EnsureAll(overwrite: false);
            AssignDefaultModules(layout);

            DestroyIfExists(GameObject.Find("Site"));
            DestroyIfExists(GameObject.Find("Ground (임시)"));
            var site = new GameObject("Site").transform;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(site, false);
            ground.transform.localPosition = new Vector3(3.5f * size, -0.05f, -1.5f * size); // 6 × 4 부지 + 바깥 주차장
            ground.transform.localScale = new Vector3(10f * size / 10f, 1f, 8f * size / 10f);
            ground.GetComponent<Renderer>().sharedMaterial = Mat("M_Ground", new Color(0.36f, 0.42f, 0.36f));
            ground.AddComponent<NavMeshModifier>().ignoreFromBuild = true; // 임시 바닥은 네비메시에서 뺀다

            // 네비메시 표면: 게임은 쓰지 않는다 (2026-11-26 알바 = A*만, SiteNavMesh 삭제). 길찾기 비교 측정(NavBenchmark)만 직접 굽는다
            var surface = site.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;

            var services = new GameObject("Logistics").transform;
            services.SetParent(site, false);
            services.gameObject.AddComponent<Warehouse>();
            services.gameObject.AddComponent<ContractService>();
            services.gameObject.AddComponent<OrderService>();
            services.gameObject.AddComponent<APC.Economy.PartService>(); // 파트 타이머 · 정산 (GDD 9.5)
            SetRef(services.gameObject.AddComponent<APC.Staff.StaffService>(), "workerPrefab", StandardModules.StaffWorkerPrefab()); // 알바 (M6)

            var grid = BakeGrid(site, layout);
            var unlocker = grid.gameObject.AddComponent<SiteUnlocker>(); // 다음 구역 울타리 + 레벨이 되면 해금 발판
            SetRef(unlocker, "fencePrefab", fencePrefab);
            SetRef(unlocker, "padPrefab", StandardModules.ExpansionPadPrefab());
            BuildLevelHud();
            BuildCashHud();
            BuildLevelUpBanner();
            var oldQueue = GameObject.Find("HUD Canvas").transform.Find("OrderQueue"); // 주문서 큐 삭제 (GDD 12.2, 2026-11-16) — 옛 씬에 남은 것 (꺼져 있어도 찾음)
            if (oldQueue != null) DestroyIfExists(oldQueue.gameObject);
            BuildGuideArrow();
            BuildContractPopup();
            BuildSettlementPopup();
            FixCameraButton();
            DisableHudForBootstrap();
            RemoveTestZones();
            SetupPlayer(layout.CellCenter(2, 1) + new Vector3(-1f, 0f, -1f)); // 사무실 (2,1)

            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SiteBuilder] 부지 생성 완료 — 사무실 계약 PC에서 회사 A를 계약해 보세요.");
        }

        /// <summary>config에 모듈 참조가 비어 있는 배치만 기본 모듈로 채운다 (디자이너가 바꾼 값은 유지).</summary>
        static void AssignDefaultModules(SiteLayout layout)
        {
            var so = new SerializedObject(layout);
            var list = so.FindProperty("modules");
            for (var i = 0; i < list.arraySize; i++)
            {
                var element = list.GetArrayElementAtIndex(i);
                var module = element.FindPropertyRelative("module");
                if (module.objectReferenceValue != null) continue;

                var id = element.FindPropertyRelative("id").stringValue;
                if (!StandardModules.DefaultAssignments.TryGetValue(id, out var assignment)) continue;
                module.objectReferenceValue = ModuleFactory.Load(assignment.asset);
                element.FindPropertyRelative("rotation").intValue = assignment.rotation;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(layout);
            AssetDatabase.SaveAssets();
        }

        /// <summary>열린 칸 바깥 테두리 벽 (M14-2). 조각은 `Art/Model/Prop` fbx.</summary>
        static void AddWalls(GameObject gridGo)
        {
            var walls = gridGo.AddComponent<SiteWalls>();
            // 외벽 모두 P4 Wall · 볼록 모서리 Wall_curve, 기둥 없음 (2026-12-11 사용자)
            SetRef(walls, "wall", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/P4/Wall.fbx"));
            SetRef(walls, "corner", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/P4/Wall_curve.fbx"));
            SetRef(walls, "material", AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Prop.mat"));
            SetRef(walls, "wallMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_P4Wall.mat"));
        }

        static SiteGrid BakeGrid(Transform site, SiteLayout layout)
        {
            var gridGo = new GameObject("SiteGrid");
            gridGo.transform.SetParent(site, false);
            var grid = gridGo.AddComponent<SiteGrid>();
            AddWalls(gridGo); // M14-2 바깥 벽
            gridGo.AddComponent<SiteBackground>(); // M14-7 배경 (주차장 바닥)
            BuildKit.SetRef(gridGo.AddComponent<APC.Logistics.InboundQueue>(), "truckPrefab", StandardModules.TruckPrefab()); // M13-9 트럭 도착 · 대기열
            var entries = new List<SiteGrid.Entry>();

            foreach (var placement in layout.Modules)
            {
                var entry = new SiteGrid.Entry { id = placement.id };
                var moduleSize = placement.module != null ? placement.module.Size : Vector2Int.one;
                var center = layout.GetModuleCenter(placement, moduleSize);

                var startOpen = layout.IsStartOpen(placement); // 묶인 배치는 대표를 따른다
                if (startOpen && placement.module != null)
                {
                    var instance = (SiteModule)PrefabUtility.InstantiatePrefab(placement.module, gridGo.transform);
                    instance.transform.SetPositionAndRotation(center, SiteLayout.GetRotation(placement));
                    instance.name = $"Module_{placement.id}";
                    entry.instance = instance;
                }
                else if (startOpen)
                {
                    Debug.LogWarning($"[SiteBuilder] 시작 칸 '{placement.id}'에 모듈이 없습니다.");
                }
                // 잠긴 칸은 아무것도 두지 않는다 (보이지 않음 · 들어갈 수 없음). 해금하면 SiteGrid가 모듈을 붙인다.
                entries.Add(entry);
            }

            grid.SetEntries(entries);
            EditorUtility.SetDirty(grid);
            return grid;
        }

        /// <summary>
        /// HUD Canvas 아래 UI를 모두 꺼진 채로 저장하고, 실행하면 UiBootstrap이 차례대로 켠다
        /// (켜 둔 채 저장된 팝업 · 딤이 클릭을 가로채지 않게).
        /// </summary>
        static void DisableHudForBootstrap()
        {
            var canvas = GameObject.Find("HUD Canvas");
            if (canvas == null) return;
            if (canvas.GetComponent<APC.UI.UiBootstrap>() == null) canvas.AddComponent<APC.UI.UiBootstrap>();
            foreach (Transform child in canvas.transform) child.gameObject.SetActive(false);
        }

        /// <summary>M2 손맛 테스트 존 정리 (부지 밖이라 이제 들어갈 수 없다).</summary>
        static void RemoveTestZones()
        {
            foreach (var name in new[] { "Test_Source", "Test_SinkAll", "Test_SinkRed", "Test_GaugePad" })
                DestroyIfExists(GameObject.Find(name));
        }

        /// <summary>플레이어 위치 + 현금 흡수 대상 등록.</summary>
        static void SetupPlayer(Vector3 position)
        {
            var player = GameObject.Find("Player");
            if (player == null) return;
            player.transform.position = position;
            if (player.GetComponent<CashCollector>() == null) player.AddComponent<CashCollector>();
        }

        // ── HUD: 레벨 · 경험치 (좌상단) ──────────────────────────────────

        static void BuildLevelHud()
        {
            var canvas = GameObject.Find("HUD Canvas").transform;
            var old = canvas.Find("LevelHud");
            if (old != null) DestroyIfExists(old.gameObject);

            var sprite = BuiltinSprite("UI/Skin/UISprite.psd");
            var panel = UIImage("LevelHud", canvas, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(330f, 84f),
                new Color(0f, 0f, 0f, 0.45f), sprite);
            panel.type = Image.Type.Sliced;
            var rect = panel.rectTransform;
            rect.pivot = new Vector2(0f, 1f);

            var level = UIText("Level", rect, new Vector2(0f, 0.5f), new Vector2(60f, 0f), new Vector2(104f, 84f), "Lv.1", 40f, TitleFont, Color.white);
            level.textWrappingMode = TMPro.TextWrappingModes.NoWrap; // `Lv.11`이 두 줄로 꺾이지 않게 줄여서 맞춘다
            level.enableAutoSizing = true;
            level.fontSizeMin = 26f;
            level.fontSizeMax = 40f;
            // 경험치 아이콘 (Art/Temp/Star)
            var star = UIImage("XpIcon", rect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(134f, 0f), new Vector2(40f, 40f),
                Color.white, LoadSprite("Assets/Art/Temp/Star.png", makeSprite: true));
            star.preserveAspect = true;
            var barBack = UIImage("XpBack", rect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(240f, 8f), new Vector2(160f, 22f),
                new Color(1f, 1f, 1f, 0.2f), sprite);
            barBack.type = Image.Type.Sliced;
            var fill = UIImage("XpFill", barBack.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1f, 0.82f, 0.3f), sprite);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;
            var xp = UIText("Xp", rect, new Vector2(0f, 0.5f), new Vector2(240f, -22f), new Vector2(160f, 26f), "0/30", 22f, BodyFont, new Color(1f, 1f, 1f, 0.85f));

            var view = panel.gameObject.AddComponent<LevelView>();
            SetRef(view, "levelLabel", level);
            SetRef(view, "xpFill", fill);
            SetRef(view, "xpLabel", xp);
            SetRef(view, "xpIcon", star.rectTransform);
            SetRef(view, "punchTarget", rect);
        }

        // ── 가이드 화살표 (들고 있는 화물의 목적지) ───────────────────────

        static void BuildGuideArrow()
        {
            var canvas = GameObject.Find("HUD Canvas").transform;
            var old = canvas.Find("GuideArrow");
            if (old != null) DestroyIfExists(old.gameObject);

            var root = UIRect("GuideArrow", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var arrow = UIImage("Arrow", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72f, 64f), new Color(1f, 0.8f, 0.15f), null);
            var outline = arrow.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.2f, 0.12f, 0f, 0.9f);
            outline.effectDistance = new Vector2(3f, -3f);

            var guide = root.gameObject.AddComponent<GuideArrow>();
            SetRef(guide, "arrow", arrow.rectTransform);
            SetRef(guide, "image", arrow);
            var player = GameObject.Find("Player");
            if (player != null) SetRef(guide, "stack", player.GetComponent<CarryStack>());
        }

        // ── 레벨업 배너 (중앙) + 플레이어 위 파티클 ───────────────────────

        /// <summary>
        /// 자물쇠 해금 연출 배너 (2026-11-25). 그림은 전부 정점 도형(UIShape · LevelUpKeyGraphic · LevelUpShackleGraphic · LevelUpBurst)이고
        /// 루트에 하위 Canvas를 둬서, 연출 중 매 프레임 바뀌는 열쇠 · 파티클 메시가 HUD 전체를 다시 묶지 않게 한다.
        /// 뱃지 좌표는 설계 단위(뱃지 지름 100, 아래로 +y) × U.
        /// </summary>
        static void BuildLevelUpBanner()
        {
            const float U = 1.5f;              // 설계 단위 → px (뱃지 150px)
            const float BannerWidth = 760f;
            const int ChipSlots = 8;
            var cream = new Color32(0xFE, 0xE4, 0xA0, 0xFF);
            var brown = new Color32(0xBF, 0x7B, 0x33, 0xFF);
            var dark = new Color32(0x1A, 0x0D, 0x00, 0xFF);

            var canvas = GameObject.Find("HUD Canvas").transform;
            var old = canvas.Find("LevelUpBanner");
            int sibling = old != null ? old.GetSiblingIndex() : -1;
            if (old != null) DestroyIfExists(old.gameObject);

            var root = UIRect("LevelUpBanner", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            if (sibling >= 0) root.SetSiblingIndex(sibling);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            root.gameObject.AddComponent<Canvas>(); // 하위 Canvas: 연출 중 메시 갱신이 HUD를 다시 묶지 않게

            var center = new Vector2(0.5f, 0.5f);
            var popup = UIRect("Popup", root, center, center, new Vector2(0f, 290f), new Vector2(BannerWidth, 0f));

            // ── 배너 (피벗 위쪽 가운데 = 뱃지 중심, 높이는 해금 칩 줄 수에 맞춰 실행 중에 바뀜)
            var banner = UIRect("Banner", popup, center, center, Vector2.zero, new Vector2(BannerWidth, 250f));
            banner.pivot = new Vector2(0.5f, 1f);
            Shape("Shadow", banner, UIShape.Kind.RoundRect, new Color(0f, 0f, 0f, 0.28f), default, 0f, 24f, stretch: new Vector4(-6f, -16f, 6f, -4f));
            Shape("Frame", banner, UIShape.Kind.RoundRect, new Color32(0xFF, 0xF9, 0xD7, 0xFF), default, 0f, 22f, stretch: new Vector4(-5f, -5f, 5f, 5f));
            Shape("Panel", banner, UIShape.Kind.RoundRect, cream, brown, 4f, 18f, stretch: Vector4.zero);
            var stripLine = Shape("StripLine", banner, UIShape.Kind.RoundRect, new Color32(0xD9, 0xA2, 0x57, 0xFF), default, 0f, 14f, topOnly: true);
            TopStrip(stripLine.rectTransform, 4f, 32f);
            var strip = Shape("Strip", banner, UIShape.Kind.RoundRect, new Color32(0xE4, 0xB2, 0x68, 0xFF), default, 0f, 14f, topOnly: true);
            TopStrip(strip.rectTransform, 4f, 29f);

            var title = UIText("Title", banner, new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(720f, 72f), "LEVEL UP! <color=#CD6100>Lv.5</color>", 64f, TitleFont, new Color32(0x5A, 0x2D, 0x00, 0xFF));
            title.richText = true;

            var chipRoot = UIRect("Chips", banner, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            var chips = new RectTransform[ChipSlots];
            for (int i = 0; i < ChipSlots; i++)
            {
                var chip = Shape($"Chip{i}", chipRoot, UIShape.Kind.RoundRect, new Color32(0xFF, 0xF3, 0xCF, 0xFF), brown, 3f, 19f, size: new Vector2(120f, 38f));
                chip.gameObject.AddComponent<CanvasGroup>();
                var label = UIText("Label", chip.rectTransform, center, Vector2.zero, Vector2.zero, "해금", 21f, BodyFont, new Color32(0x5A, 0x2D, 0x00, 0xFF));
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.fontStyle = TMPro.FontStyles.Bold;
                label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                label.overflowMode = TMPro.TextOverflowModes.Truncate; // 본문 폰트에 말줄임표(…) 글자가 없음
                chips[i] = chip.rectTransform;
            }

            // ── 뱃지 (배너 위 가장자리 가운데)
            var badge = UIRect("Badge", popup, center, center, Vector2.zero, new Vector2(100f * U, 100f * U));
            Shape("Outer", badge, UIShape.Kind.Circle, new Color32(0xCD, 0x61, 0x00, 0xFF), dark, 2.5f * U, 0f, size: Vector2.one * 96.5f * U);
            Shape("Inner", badge, UIShape.Kind.Circle, new Color32(0x3B, 0x20, 0x00, 0xFF), dark, 1.5f * U, 0f, size: Vector2.one * 81.5f * U);

            // 자물쇠: 피벗 = 설계 (50, 62) = 흔들림 축. 고리 → 열쇠 → 몸통 순 (열쇠 끝은 몸통 뒤로 숨음)
            var lockPivot = UIRect("Lock", badge, center, center, new Vector2(0f, (50f - 62f) * U), Vector2.zero);
            var shackleRect = UIRect("Shackle", lockPivot, center, center, Vector2.zero, new Vector2(40f * U, 50f * U));
            shackleRect.gameObject.AddComponent<LevelUpShackleGraphic>().raycastTarget = false;
            var keyPos = UIRect("KeyPos", lockPivot, center, center, new Vector2(0f, (62f - 52f) * U), Vector2.zero);
            var keyRect = UIRect("Key", keyPos, center, center, Vector2.zero, new Vector2(28f * U, 76f * U));
            keyRect.pivot = new Vector2(0.5f, 1f);
            var key = keyRect.gameObject.AddComponent<LevelUpKeyGraphic>();
            key.raycastTarget = false;
            var body = Shape("Body", lockPivot, UIShape.Kind.RoundRect, new Color32(0xFE, 0xF3, 0xE4, 0xFF), Color.black, 2.6f * U, 4.8f * U, size: new Vector2(42.6f * U, 31.6f * U));
            body.rectTransform.anchoredPosition = new Vector2(0f, (62f - 60.5f) * U);
            var shine = Shape("Shine", lockPivot, UIShape.Kind.RoundRect, new Color(1f, 1f, 1f, 0.7f), default, 0f, 2f * U, size: new Vector2(37f * U, 5f * U));
            shine.rectTransform.anchoredPosition = new Vector2(0f, (62f - 50f) * U);

            var flash = Shape("Flash", badge, UIShape.Kind.Circle, Color.white, default, 0f, 0f, size: Vector2.one * 96.5f * U);

            // ── 해금 순간 효과 (뱃지 위)
            var rings = new UIShape[2];
            for (int i = 0; i < rings.Length; i++)
            {
                rings[i] = Shape($"Ring{i + 1}", popup, UIShape.Kind.Ring, Color.white, default, 0f, 0f, size: Vector2.one * 100f * U);
                var so = new SerializedObject(rings[i]);
                so.FindProperty("ringWidth").floatValue = 5f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var starsRect = UIRect("Stars", popup, center, center, new Vector2(0f, (50f - 60.7f) * U), new Vector2(10f, 10f));
            var stars = starsRect.gameObject.AddComponent<LevelUpBurst>();
            stars.raycastTarget = false;

            var banner2 = root.gameObject.AddComponent<LevelUpBanner>();
            SetRef(banner2, "group", group);
            SetRef(banner2, "popup", popup);
            SetRef(banner2, "banner", banner);
            SetRef(banner2, "titleLabel", title);
            var so2 = new SerializedObject(banner2);
            var chipProp = so2.FindProperty("chips");
            chipProp.arraySize = chips.Length;
            for (int i = 0; i < chips.Length; i++) chipProp.GetArrayElementAtIndex(i).objectReferenceValue = chips[i];
            var ringProp = so2.FindProperty("rings");
            ringProp.arraySize = rings.Length;
            for (int i = 0; i < rings.Length; i++) ringProp.GetArrayElementAtIndex(i).objectReferenceValue = rings[i];
            so2.ApplyModifiedPropertiesWithoutUndo();
            SetRef(banner2, "badge", badge);
            SetRef(banner2, "flash", flash);
            SetRef(banner2, "lockPivot", lockPivot);
            SetRef(banner2, "shackle", shackleRect);
            SetRef(banner2, "keyPos", keyPos);
            SetRef(banner2, "key", key);
            SetRef(banner2, "stars", stars);
            SetRef(banner2, "confetti", BuildConfetti());
        }

        /// <summary>레벨업 배너용 도형. stretch = (왼, 아래, 오른, 위) 여백으로 부모를 꽉 채움, 아니면 size 크기로 가운데.</summary>
        static UIShape Shape(string name, Transform parent, UIShape.Kind kind, Color fill, Color outline, float outlineWidth, float radius,
            Vector2 size = default, Vector4? stretch = null, bool topOnly = false)
        {
            var center = new Vector2(0.5f, 0.5f);
            var rect = UIRect(name, parent, center, center, Vector2.zero, size);
            if (stretch is Vector4 m)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(m.x, m.y);
                rect.offsetMax = new Vector2(m.z, m.w);
            }
            var shape = rect.gameObject.AddComponent<UIShape>();
            shape.Setup(kind, fill, outline, outlineWidth, radius, topOnly);
            return shape;
        }

        /// <summary>배너 안쪽 맨 위 띠 (테두리 inset만큼 안으로, 높이 h).</summary>
        static void TopStrip(RectTransform rect, float inset, float h)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(inset, -inset - h);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>플레이어 머리 위 축하 파티클 (색종이 조각이 위로 터졌다가 떨어짐).</summary>
        static ParticleSystem BuildConfetti()
        {
            var player = GameObject.Find("Player");
            if (player == null) return null;
            var old = player.transform.Find("LevelUpConfetti");
            if (old != null) DestroyIfExists(old.gameObject);

            var go = new GameObject("LevelUpConfetti");
            go.transform.SetParent(player.transform, false);
            go.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            var colors = new Gradient();
            colors.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.3f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.85f, 0.2f), 0.33f),
                        new GradientColorKey(new Color(0.3f, 0.8f, 1f), 0.66f), new GradientColorKey(new Color(0.4f, 0.9f, 0.4f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.2f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // 위로

            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ParticleMat("M_Confetti");
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        // ── HUD: 현금 (좌상단) ───────────────────────────────────────────

        static void BuildCashHud()
        {
            var canvas = GameObject.Find("HUD Canvas").transform;
            var old = canvas.Find("CashHud");
            if (old != null) DestroyIfExists(old.gameObject);

            // 레벨 패널(330) 오른쪽 — GDD 12.1: **지갑 한 칸** + 패널 바로 오른쪽에 작은 저금통 아이콘 · `+N` (이번 파트 주운 돈, 달러가 날아가는 곳, 2026-11-16)
            var sprite = BuiltinSprite("UI/Skin/UISprite.psd");
            var panel = UIImage("CashHud", canvas, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(370f, -20f), new Vector2(300f, 76f),
                new Color(0f, 0f, 0f, 0.45f), sprite);
            panel.type = Image.Type.Sliced;
            var rect = panel.rectTransform;
            rect.pivot = new Vector2(0f, 1f);

            // 지갑
            UIImage("Icon", rect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(72f, 50f),
                Color.white, LoadSprite("Assets/Art/Temp/money.png", makeSprite: false)).preserveAspect = true; // 돈 다발 (Art/Temp 잘라 둔 스프라이트)
            var label = UIText("Amount", rect, new Vector2(0f, 0.5f), new Vector2(190f, 0f), new Vector2(200f, 64f), "0", 50f, TitleFont, Color.white);
            label.alignment = TMPro.TextAlignmentOptions.Left;

            // 작은 저금통 (분홍 동그라미 = 돼지 저금통 자리)
            var piggyIcon = UIImage("PiggyIcon", rect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(30f, 0f), new Vector2(34f, 34f),
                new Color(1f, 0.6f, 0.7f), BuiltinSprite("UI/Skin/Knob.psd"));
            var piggy = UIText("Piggy", rect, new Vector2(1f, 0.5f), new Vector2(132f, 0f), new Vector2(160f, 40f), "+0", 32f, TitleFont, new Color(1f, 0.82f, 0.86f));
            piggy.alignment = TMPro.TextAlignmentOptions.Left;

            var view = panel.gameObject.AddComponent<CashView>();
            SetRef(view, "label", label);
            SetRef(view, "punchTarget", rect);
            SetRef(view, "piggyLabel", piggy);

            // 주운 현금 → HUD 저금통 아이콘으로 날아가는 달러 (화면 전체 층, 클릭은 막지 않음)
            var oldFly = canvas.Find("CashFly");
            if (oldFly != null) DestroyIfExists(oldFly.gameObject);
            var flyLayer = UIRect("CashFly", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dollar = UIImage("DollarTemplate", flyLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f),
                Color.white, LoadSprite("Assets/Art/Temp/Dollor.png", makeSprite: true));
            dollar.preserveAspect = true;
            var fly = flyLayer.gameObject.AddComponent<CashFlyEffect>();
            SetRef(fly, "iconTemplate", dollar);
            SetRef(fly, "target", piggyIcon.rectTransform);
            SetRef(fly, "config", ConfigAsset<CashFlyConfig>("Assets/Data/CashFlyConfig.asset"));
            SetRef(fly, "amountTemplate", CashAmountTemplate(flyLayer));

            BuildPartClock(canvas);
        }

        /// <summary>머리 위 +금액 글자 원본 (M41-9). 저금통 줄과 같은 글꼴 · 색, 바깥선으로 바닥 위에서도 읽히게.</summary>
        internal static TMPro.TMP_Text CashAmountTemplate(RectTransform layer)
        {
            var text = UIText("AmountTemplate", layer, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 80f), "+0", 64f, TitleFont, new Color(1f, 0.86f, 0.3f));
            text.fontStyle = TMPro.FontStyles.Bold;
            text.fontSharedMaterial = BuildKit.OutlineMaterial(TitleFont); // 공유 외곽선 재질 (outlineWidth를 바꾸면 복사본이 생김)
            text.gameObject.SetActive(false);
            return text;
        }

        /// <summary>파트 시계 (레벨 패널 아래): `3파트 · 01:42`.</summary>
        static void BuildPartClock(Transform canvas)
        {
            var old = canvas.Find("PartClock");
            if (old != null) DestroyIfExists(old.gameObject);

            var panel = UIImage("PartClock", canvas, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -112f), new Vector2(330f, 50f),
                new Color(0f, 0f, 0f, 0.45f), BuiltinSprite("UI/Skin/UISprite.psd"));
            panel.type = Image.Type.Sliced;
            panel.rectTransform.pivot = new Vector2(0f, 1f);
            var label = UIText("Label", panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(310f, 50f), "1파트 · 01:30", 32f, TitleFont, Color.white);

            // 계약 전(파트 0)에는 스스로 숨는다. 구독은 컴포넌트 수명이라 숨어 있어도 다시 켜진다.
            var clock = panel.gameObject.AddComponent<PartClockView>();
            SetRef(clock, "root", panel.gameObject);
            SetRef(clock, "label", label);
        }

        // ── 정산 팝업 (파트 종료) ─────────────────────────────────────────

        static void BuildSettlementPopup()
        {
            var canvas = GameObject.Find("HUD Canvas").transform;
            var old = canvas.Find("SettlementPopup");
            if (old != null) DestroyIfExists(old.gameObject);

            var dark = new Color(0.25f, 0.22f, 0.2f);
            var sprite = BuiltinSprite("UI/Skin/UISprite.psd");
            var root = UIRect("SettlementPopup", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var body = UIRect("Body", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var group = body.gameObject.AddComponent<CanvasGroup>();
            UIImage("Dim", body, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f), null).raycastTarget = true;

            var panel = UIImage("Panel", body, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 760f), new Color(0.97f, 0.96f, 0.93f), sprite);
            panel.type = Image.Type.Sliced;
            var p = panel.rectTransform;
            var title = UIText("Title", p, new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(700f, 90f), "1파트 정산", 56f, TitleFont, dark);

            // 번 돈 · 알바 월급 · 합계 (GDD 9.5, 할당량 보너스 삭제 2026-11-15). 반품은 재포장 후 일반 화물로 출고되므로 따로 수입 줄이 없다 (GDD 7.7)
            string[] names = { "번 돈", "알바 월급" };
            var values = new TMPro.TMP_Text[3];
            for (var i = 0; i < 3; i++)
            {
                var y = -150f - i * 72f - (i == 2 ? 24f : 0f);
                var isTotal = i == 2;
                var name = UIText($"Row{i}Name", p, new Vector2(0f, 1f), new Vector2(230f, y), new Vector2(380f, 60f), isTotal ? "합계" : names[i], isTotal ? 40f : 34f, isTotal ? TitleFont : BodyFont, dark);
                name.alignment = TMPro.TextAlignmentOptions.Left;
                var value = UIText($"Row{i}Value", p, new Vector2(1f, 1f), new Vector2(-190f, y), new Vector2(300f, 60f), "0", isTotal ? 46f : 36f, TitleFont, isTotal ? new Color(0.2f, 0.55f, 0.3f) : dark);
                value.alignment = TMPro.TextAlignmentOptions.Right;
                values[i] = value;
            }
            UIImage("Line", p, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -294f), new Vector2(620f, 4f), new Color(0.25f, 0.22f, 0.2f, 0.3f), null);
            // 미지급 · 퇴사 알바 명단 + 경고 (GDD 11.7)
            var staff = UIText("Staff", p, new Vector2(0.5f, 1f), new Vector2(0f, -490f), new Vector2(680f, 100f), "", 26f, BodyFont, new Color(0.8f, 0.2f, 0.15f));
            staff.enableAutoSizing = true;
            staff.fontSizeMin = 18f;
            staff.fontSizeMax = 26f;

            var buttonImage = UIImage("Confirm", p, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(300f, 96f), new Color(0.3f, 0.75f, 0.4f), sprite);
            buttonImage.type = Image.Type.Sliced;
            buttonImage.raycastTarget = true;
            var button = buttonImage.gameObject.AddComponent<Button>();
            UIText("Label", buttonImage.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 96f), "확인", 42f, TitleFont, Color.white);

            var popup = root.gameObject.AddComponent<SettlementPopup>();
            SetRef(popup, "body", body.gameObject);
            SetRef(popup, "group", group);
            SetRef(popup, "panel", p);
            SetRef(popup, "titleLabel", title);
            SetRef(popup, "outboundValue", values[0]);
            SetRef(popup, "wageValue", values[1]);
            SetRef(popup, "totalValue", values[2]);
            SetRef(popup, "staffLabel", staff);
            SetRef(popup, "confirmButton", button);
            root.SetAsLastSibling();
        }

        // ── 계약 PC 팝업 업그레이드 탭 (GDD 5.1, M11-3) ─────────────────────

        static UpgradePanel BuildUpgradePage(RectTransform panelRect)
        {
            var dark = new Color(0.25f, 0.22f, 0.2f);
            var p = UIRect("UpgradePage", panelRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var popup = p.gameObject.AddComponent<UpgradePanel>();
            string[] names = { "적재 도구", "이동 속도" };
            string[] rows = { "carryRow", "speedRow" };
            var so = new SerializedObject(popup);
            for (var i = 0; i < 2; i++)
            {
                var y = -240f - i * 150f;
                var name = UIText($"Row{i}Name", p, new Vector2(0f, 1f), new Vector2(170f, y), new Vector2(240f, 70f), names[i], 40f, TitleFont, dark);
                name.alignment = TMPro.TextAlignmentOptions.Left;
                var value = UIText($"Row{i}Value", p, new Vector2(0f, 1f), new Vector2(570f, y), new Vector2(560f, 70f), "", 32f, BodyFont, dark);
                value.alignment = TMPro.TextAlignmentOptions.Left;
                value.enableAutoSizing = true;
                value.fontSizeMin = 20f;
                value.fontSizeMax = 32f;
                var buy = DialogButton($"Row{i}Buy", p, new Vector2(500f, 450f + y), "₩0", new Color(0.3f, 0.75f, 0.4f));
                var row = so.FindProperty(rows[i]);
                row.FindPropertyRelative("valueLabel").objectReferenceValue = value;
                row.FindPropertyRelative("buyButton").objectReferenceValue = buy;
                row.FindPropertyRelative("buyLabel").objectReferenceValue = buy.GetComponentInChildren<TMPro.TMP_Text>();
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return popup;
        }

        // ── 계약 PC 팝업 모듈 탭 (GDD 4.4, M12-2) ───────────────────────

        /// <summary>6 × 4 미니맵 (칸 200 × 150, 간격 10 — 칸은 실행 때 템플릿에서 만듦) + 안내 · 사유 글자 + [되돌리기].</summary>
        static ModulePanel BuildModulePage(RectTransform panelRect)
        {
            var dark = new Color(0.25f, 0.22f, 0.2f);
            var page = UIRect("ModulePage", panelRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var cellImage = UIImage("CellTemplate", page, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(225f, -215f), new Vector2(200f, 150f),
                Color.white, BuiltinSprite("UI/Skin/UISprite.psd"));
            cellImage.type = Image.Type.Sliced;
            cellImage.raycastTarget = true; // 끌기 · 놓을 곳
            cellImage.gameObject.AddComponent<CanvasGroup>();
            var label = UIText("Label", cellImage.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(184f, 130f), "", 34f, TitleFont, dark);
            label.enableAutoSizing = true;
            label.fontSizeMin = 20f;
            label.fontSizeMax = 34f;
            var cell = cellImage.gameObject.AddComponent<ModuleCell>();
            SetRef(cell, "background", cellImage);
            SetRef(cell, "label", label);
            cellImage.gameObject.SetActive(false);

            var hint = UIText("Hint", page, new Vector2(0.5f, 0.5f), new Vector2(-420f, -385f), new Vector2(560f, 50f), "보관 · 반품 칸을 끌어다 놓기 · 닫으면 적용", 28f, BodyFont, dark);
            hint.alignment = TMPro.TextAlignmentOptions.Left;
            var reason = UIText("Reason", page, new Vector2(0.5f, 0.5f), new Vector2(150f, -385f), new Vector2(520f, 50f), "", 32f, TitleFont, new Color(0.85f, 0.15f, 0.15f));
            reason.gameObject.SetActive(false);
            var reset = DialogButton("Reset", page, new Vector2(560f, -385f), "되돌리기", new Color(0.6f, 0.58f, 0.55f));

            var panel = page.gameObject.AddComponent<ModulePanel>();
            SetRef(panel, "cellTemplate", cell);
            SetRef(panel, "resetButton", reset);
            SetRef(panel, "reasonLabel", reason);
            return panel;
        }

        /// <summary>카메라 버튼 글자를 한글이 나오는 TMP로 바꾼다 (M1에서 만든 버튼은 기본 Text).</summary>
        static void FixCameraButton()
        {
            var button = Object.FindFirstObjectByType<CameraModeButton>(FindObjectsInactive.Include); // HUD는 꺼진 채 저장됨
            if (button == null) return;
            var labelTransform = button.transform.Find("Label");
            if (labelTransform == null && button.transform.childCount > 0) labelTransform = button.transform.GetChild(0);
            if (labelTransform == null) return;

            var legacy = labelTransform.GetComponent<Text>();
            if (legacy != null) Object.DestroyImmediate(legacy);
            var tmp = labelTransform.GetComponent<TMPro.TextMeshProUGUI>();
            if (tmp == null) tmp = labelTransform.gameObject.AddComponent<TMPro.TextMeshProUGUI>();
            tmp.font = TitleFont;
            tmp.fontSize = 36f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 20f;
            tmp.fontSizeMax = 40f;
            tmp.margin = new Vector4(10f, 0f, 10f, 0f);
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = new Color(0.2f, 0.2f, 0.2f);
            tmp.text = "카메라";
            tmp.raycastTarget = false;
            SetRef(button, "label", tmp);
            var so = new SerializedObject(button);
            so.FindProperty("followLabel").stringValue = "카메라";
            so.FindProperty("freeLabel").stringValue = "내 캐릭터로";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ── 계약 팝업 UI ────────────────────────────────────────────────

        static void BuildContractPopup()
        {
            var canvas = GameObject.Find("HUD Canvas").transform;
            var old = canvas.Find("ContractPopup");
            if (old != null) DestroyIfExists(old.gameObject);
            var oldUpgrade = canvas.Find("UpgradePopup"); // M11-3 전 따로 있던 업그레이드 팝업
            if (oldUpgrade != null) DestroyIfExists(oldUpgrade.gameObject);

            var root = UIRect("ContractPopup", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var body = UIRect("Body", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var group = body.gameObject.AddComponent<CanvasGroup>();
            var dim = UIImage("Dim", body, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f), null);
            dim.raycastTarget = true;

            // 계약 PC 팝업: 고용 | 배치 | 업그레이드 탭 (GDD 11.1, 계약 탭은 2026-11-13 삭제)
            var panel = UIImage("Panel", body, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 900f),
                new Color(0.97f, 0.96f, 0.93f), BuiltinSprite("UI/Skin/UISprite.psd"));
            panel.type = Image.Type.Sliced;
            var panelRect = panel.rectTransform;
            var hireTab = TabButton("HireTab", panelRect, new Vector2(150f, -60f), "고용");
            var rosterTab = TabButton("RosterTab", panelRect, new Vector2(390f, -60f), "배치");
            var upgradeTab = TabButton("UpgradeTab", panelRect, new Vector2(630f, -60f), "업그레이드");
            var moduleTab = TabButton("ModuleTab", panelRect, new Vector2(870f, -60f), "모듈");

            var close = UIImage("Close", panelRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-60f, -60f), new Vector2(90f, 90f),
                new Color(0.85f, 0.4f, 0.35f), BuiltinSprite("UI/Skin/UISprite.psd"));
            close.type = Image.Type.Sliced;
            close.raycastTarget = true; // 버튼은 클릭을 받아야 한다
            var closeButton = close.gameObject.AddComponent<Button>();
            UIText("X", close.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90f, 90f), "X", 48f, TitleFont, Color.white);

            var popup = root.gameObject.AddComponent<ContractPopup>();
            SetRef(popup, "body", body.gameObject);
            SetRef(popup, "group", group);
            SetRef(popup, "panel", panelRect);
            SetRef(popup, "closeButton", closeButton);
            SetRef(popup, "hireTab", hireTab);
            SetRef(popup, "hirePage", BuildHirePage(panelRect).gameObject);
            SetRef(popup, "rosterTab", rosterTab);
            SetRef(popup, "rosterPage", BuildRosterPage(panelRect).gameObject);
            SetRef(popup, "upgradeTab", upgradeTab);
            SetRef(popup, "upgradePage", BuildUpgradePage(panelRect).gameObject);
            SetRef(popup, "moduleTab", moduleTab);
            SetRef(popup, "modulePage", BuildModulePage(panelRect));
            SetRef(popup, "stampArea", BuildStamp(panelRect)); // 고용 탭 도장 (카드보다 위에 그려지게 마지막에)
            root.SetAsLastSibling();
        }

        /// <summary>도장 카드(StampCard) 공통: 회색 필터 + 붉은 도장 자국(25° 기울임) + 사유 글자. 모두 꺼진 채로 만든다.</summary>
        static void StampOverlay(StampCard target, RectTransform card, string markText, Vector2 reasonPosition)
        {
            var filter = UIImage("StampFilter", card, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.35f, 0.35f, 0.35f, 0.65f), BuiltinSprite("UI/Skin/UISprite.psd"));
            filter.type = Image.Type.Sliced;
            filter.gameObject.SetActive(false);
            var mark = UIText("StampMark", card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 160f), markText, 96f, TitleFont, new Color(0.85f, 0.15f, 0.15f));
            mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 25f);
            mark.gameObject.SetActive(false);
            var reason = UIText("Reason", card, new Vector2(0.5f, 0f), reasonPosition, new Vector2(360f, 44f), "", 30f, TitleFont, new Color(0.85f, 0.15f, 0.15f));
            reason.gameObject.SetActive(false);
            SetRef(target, "stampFilter", filter);
            SetRef(target, "stampMark", mark.rectTransform);
            SetRef(target, "reasonLabel", reason);
            SetRef(target, "config", StampConfigAsset());
        }

        /// <summary>도장 연출 값 에셋 (`Assets/Data/StampConfig.asset`).</summary>
        static StampConfig StampConfigAsset() => ConfigAsset<StampConfig>("Assets/Data/StampConfig.asset");

        /// <summary>UI 연출 값 에셋. 없으면 기본값으로 만든다 (있으면 고친 값 그대로).</summary>
        static T ConfigAsset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>
        /// 계약 PC 팝업 오른쪽 아래 도장: 평소 앞모습(Art/Temp/Stamp_Front), 들면 윗모습(Stamp_Top).
        /// 끌어서 계약 · 후보 카드에 놓으면 찍는다.
        /// </summary>
        static GameObject BuildStamp(RectTransform panelRect)
        {
            var front = LoadSprite("Assets/Art/Temp/Stamp_Front.png");
            var top = LoadSprite("Assets/Art/Temp/Stamp_Top.png");
            var area = UIRect("StampArea", panelRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); // 배치 탭에서는 통째로 숨김
            var image = UIImage("Stamp", area, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-150f, 160f), new Vector2(230f, 230f), Color.white, front);
            image.preserveAspect = true;
            image.raycastTarget = true;
            image.gameObject.AddComponent<CanvasGroup>();
            UIText("Hint", area, new Vector2(1f, 0f), new Vector2(-150f, 30f), new Vector2(320f, 44f), "끌어서 카드에 찍기", 28f, BodyFont, new Color(0.35f, 0.33f, 0.3f));
            var stamp = image.gameObject.AddComponent<Stamp>();
            SetRef(stamp, "image", image);
            SetRef(stamp, "frontSprite", front);
            SetRef(stamp, "topSprite", top);
            SetRef(stamp, "config", StampConfigAsset());
            return area.gameObject;
        }

        /// <summary>
        /// 배치 탭 (GDD 11.3): 위 왼쪽 알바 수, 하차 · 분류 · 피킹 3열(제목에 인원 수) + 오른쪽 해고 칸.
        /// 알바 카드를 해고 칸에 놓으면 확인 창 (직무 변경 없음, 2026-11-18).
        /// </summary>
        static RosterPanel BuildRosterPage(RectTransform panelRect)
        {
            var dark = new Color(0.25f, 0.22f, 0.2f);
            var soft = new Color(0.35f, 0.33f, 0.3f);
            var red = new Color(0.8f, 0.25f, 0.2f);
            var sprite = BuiltinSprite("UI/Skin/UISprite.psd");
            var rules = Database.Staff;
            var center = new Vector2(0.5f, 0.5f);

            var page = UIRect("RosterPage", panelRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var header = UIText("Header", page, new Vector2(0f, 1f), new Vector2(380f, -150f), new Vector2(700f, 60f), "알바 0/1", 36f, BodyFont, dark);
            header.alignment = TMPro.TextAlignmentOptions.Left;

            var roles = new[] { StaffRole.Unload, StaffRole.Scan, StaffRole.Sort, StaffRole.Pick, StaffRole.Forklift };
            var names = new[] { "하차", "분류", "보관", "상차", "지게차" }; // M50-1: 운반 → 보관 (지게차 칸은 RosterPanel이 숨김) // 직무 5열 (M24-4: 반품 삭제 · 스캔 추가 · 보관 → 운반, M45-2: 검수 삭제)
            var columns = new List<Object>();
            for (var i = 0; i < roles.Length; i++)
            {
                var bg = UIImage($"Column_{roles[i]}", page, center, center, new Vector2(-630f + 192f * i, -60f), new Vector2(185f, 640f), new Color(0.9f, 0.88f, 0.85f), sprite);
                bg.type = Image.Type.Sliced;
                bg.raycastTarget = true; // 카드를 놓을 곳
                var title = UIText("Title", bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(215f, 60f), $"{names[i]} (0)", 34f, TitleFont, dark);
                UIImage("Bar", bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(200f, 8f), rules.GetRoleColor(roles[i]), sprite);
                var content = UIRect("Content", bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -365f), new Vector2(215f, 540f));
                var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.spacing = 10f;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childControlWidth = false;
                layout.childControlHeight = false;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = false;
                columns.Add(Column(bg.gameObject, false, roles[i], title, names[i], content));
            }

            var fireImage = UIImage("Column_Fire", page, center, center, new Vector2(600f, -60f), new Vector2(230f, 640f), new Color(0.95f, 0.86f, 0.83f), sprite);
            fireImage.type = Image.Type.Sliced;
            fireImage.raycastTarget = true;
            UIText("Label", fireImage.rectTransform, center, Vector2.zero, new Vector2(220f, 200f), "해고\n<size=60%>여기에 놓기</size>", 52f, TitleFont, red);
            Column(fireImage.gameObject, true, StaffRole.Unload, null, "해고", null);

            // 끄는 카드를 올려 둘 층 (레이아웃 밖) + 카드 템플릿
            var dragLayer = UIRect("DragLayer", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var cardImage = UIImage("CardTemplate", dragLayer, center, center, Vector2.zero, new Vector2(210f, 100f), Color.white, sprite);
            cardImage.type = Image.Type.Sliced;
            cardImage.raycastTarget = true; // 끌 수 있게
            cardImage.gameObject.AddComponent<CanvasGroup>();
            var bar = UIImage("Color", cardImage.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(16f, 76f), Color.white, sprite);
            var nameLabel = UIText("Name", cardImage.rectTransform, new Vector2(0.5f, 1f), new Vector2(12f, -30f), new Vector2(170f, 44f), "알바 1", 28f, TitleFont, dark);
            nameLabel.alignment = TMPro.TextAlignmentOptions.Left;
            var statsLabel = UIText("Stats", cardImage.rectTransform, new Vector2(0.5f, 1f), new Vector2(20f, -72f), new Vector2(170f, 36f), "이동 1 · 적재 1 · 시급 8", 15f, BodyFont, soft);
            statsLabel.alignment = TMPro.TextAlignmentOptions.Left;
            var card = cardImage.gameObject.AddComponent<RosterCard>();
            SetRef(card, "colorBar", bar);
            SetRef(card, "nameLabel", nameLabel);
            SetRef(card, "statsLabel", statsLabel);

            // 해고 확인 창 (맨 위, 꺼진 채)
            var confirm = UIImage("Confirm", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.45f), null);
            confirm.raycastTarget = true;
            var box = UIImage("Box", confirm.rectTransform, center, center, Vector2.zero, new Vector2(700f, 340f), Color.white, sprite);
            box.type = Image.Type.Sliced;
            var confirmLabel = UIText("Label", box.rectTransform, center, new Vector2(0f, 60f), new Vector2(640f, 150f), "알바 1을(를) 해고할까요?", 38f, TitleFont, dark);
            var yes = DialogButton("Fire", box.rectTransform, new Vector2(-150f, -95f), "해고", red);
            var no = DialogButton("Cancel", box.rectTransform, new Vector2(150f, -95f), "취소", new Color(0.6f, 0.58f, 0.55f));
            confirm.gameObject.SetActive(false);

            var panel = page.gameObject.AddComponent<RosterPanel>();
            SetList(panel, "columns", columns);
            SetRef(panel, "cardTemplate", card);
            SetRef(panel, "dragLayer", dragLayer);
            SetRef(panel, "headerLabel", header);
            SetRef(panel, "confirm", confirm.gameObject);
            SetRef(panel, "confirmLabel", confirmLabel);
            SetRef(panel, "confirmButton", yes);
            SetRef(panel, "cancelButton", no);

            page.gameObject.SetActive(false);
            return panel;
        }

        static RosterColumn Column(GameObject go, bool fire, StaffRole role, TMPro.TMP_Text title, string displayName, RectTransform content)
        {
            var column = go.AddComponent<RosterColumn>();
            var so = new SerializedObject(column);
            so.FindProperty("fire").boolValue = fire;
            so.FindProperty("role").enumValueIndex = (int)role;
            so.FindProperty("titleLabel").objectReferenceValue = title;
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("content").objectReferenceValue = content;
            so.ApplyModifiedPropertiesWithoutUndo();
            return column;
        }

        static Button DialogButton(string name, RectTransform parent, Vector2 position, string text, Color color)
        {
            var image = UIImage(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(240f, 80f), color, BuiltinSprite("UI/Skin/UISprite.psd"));
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            UIText("Label", image.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240f, 80f), text, 38f, TitleFont, Color.white);
            return button;
        }

        /// <summary>스프라이트 모드가 Single이든 Multiple이든 그 텍스처의 첫 스프라이트.</summary>
        static Sprite LoadSprite(string path, bool makeSprite = false)
        {
            // makeSprite: 텍스처 타입이 Default면 Sprite (Single)로 바꿔 다시 가져온다 (Art/Temp에 막 넣은 이미지)
            if (makeSprite && AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
            }
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Sprite sprite) return sprite;
            }
            Debug.LogWarning($"[SiteBuilder] 스프라이트가 없습니다: {path}");
            return null;
        }

        static Button TabButton(string name, RectTransform parent, Vector2 position, string text)
        {
            var image = UIImage(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), position, new Vector2(220f, 84f),
                new Color(0.75f, 0.72f, 0.68f), BuiltinSprite("UI/Skin/UISprite.psd"));
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            UIText("Label", image.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 84f), text, 42f, TitleFont, Color.white);
            return button;
        }

        /// <summary>
        /// 고용 탭 (GDD 11.1): 위 왼쪽 알바 수 · 보유 재화, 위 오른쪽 다음 교체 시간 + [새로고침], 후보 카드 3장,
        /// 도장은 팝업에 하나 (BuildStamp, 계약 탭과 같이 씀).
        /// </summary>
        static HirePanel BuildHirePage(RectTransform panelRect)
        {
            var dark = new Color(0.25f, 0.22f, 0.2f);
            var soft = new Color(0.35f, 0.33f, 0.3f);
            var sprite = BuiltinSprite("UI/Skin/UISprite.psd");

            var page = UIRect("HirePage", panelRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var header = UIText("Header", page, new Vector2(0f, 1f), new Vector2(380f, -150f), new Vector2(700f, 60f), "알바 0/1", 36f, BodyFont, dark);
            header.alignment = TMPro.TextAlignmentOptions.Left;
            var timer = UIText("Timer", page, new Vector2(1f, 1f), new Vector2(-290f, -60f), new Vector2(320f, 60f), "다음 교체 00:00", 34f, BodyFont, dark);
            var refreshImage = UIImage("Refresh", page, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-290f, -140f), new Vector2(260f, 74f),
                new Color(0.35f, 0.6f, 0.85f), sprite);
            refreshImage.type = Image.Type.Sliced;
            refreshImage.raycastTarget = true;
            var refresh = refreshImage.gameObject.AddComponent<Button>();
            UIText("Label", refreshImage.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 74f), "새로고침", 36f, TitleFont, Color.white);

            var cardRow = UIRect("Candidates", page, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-110f, -80f), new Vector2(1240f, 520f));
            var layout = cardRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 40f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var cards = new List<Object>();
            for (var i = 0; i < 3; i++)
            {
                var cardImage = UIImage($"Candidate{i + 1}", cardRow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380f, 500f), Color.white, sprite);
                cardImage.type = Image.Type.Sliced;
                cardImage.raycastTarget = true; // 도장을 놓을 곳
                var card = cardImage.rectTransform;
                var title = UIText("Title", card, new Vector2(0.5f, 1f), new Vector2(0f, -55f), new Vector2(340f, 64f), $"후보 {i + 1}", 44f, TitleFont, dark);
                var speed = UIText("Speed", card, new Vector2(0.5f, 1f), new Vector2(0f, -145f), new Vector2(340f, 56f), "이동 속도", 34f, BodyFont, soft);
                var carry = UIText("Carry", card, new Vector2(0.5f, 1f), new Vector2(0f, -205f), new Vector2(340f, 56f), "적재량", 34f, BodyFont, soft);
                var cost = UIText("Cost", card, new Vector2(0.5f, 1f), new Vector2(0f, -305f), new Vector2(340f, 64f), "고용금", 42f, TitleFont, dark);
                var wage = UIText("Wage", card, new Vector2(0.5f, 1f), new Vector2(0f, -370f), new Vector2(340f, 56f), "시급", 32f, BodyFont, soft);
                var hireCard = card.gameObject.AddComponent<HireCard>();
                SetRef(hireCard, "titleLabel", title);
                SetRef(hireCard, "speedLabel", speed);
                SetRef(hireCard, "carryLabel", carry);
                SetRef(hireCard, "costLabel", cost);
                SetRef(hireCard, "wageLabel", wage);
                StampOverlay(hireCard, card, "[ 고용 ]", new Vector2(0f, 55f));
                cards.Add(hireCard);
            }

            var hire = page.gameObject.AddComponent<HirePanel>();
            SetList(hire, "cards", cards);
            SetRef(hire, "headerLabel", header);
            SetRef(hire, "timerLabel", timer);
            SetRef(hire, "refreshButton", refresh);

            page.gameObject.SetActive(false);
            return hire;
        }
    }
}
