using System.Collections.Generic;
using APC.Data;
using APC.Site;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace APC.EditorTools
{
    /// <summary>
    /// 타이쿤 시험 (2026-11-20): Game 씬 · 데이터를 복사해 15 × 15 부지를 만든다 (2026-12-14, 옛 8 × 8). 원본 씬 · 에셋은 건드리지 않는다.
    /// 왼쪽 열 = 하차장 (트럭은 서쪽), 오른쪽 열 = 상차장 (트럭은 동쪽), 2열 = 사무실 · 인사 담당실 · 사장실 + 나머지 스캔, 그 사이 = 보관 A~D (대각선으로 섞음).
    /// 데이터 복사본(Assets/Data/Tycoon): 배치 · 트럭 간격 · 최대 알바 · 카메라 줌만 바꾼다. 알바 대량 생성은 씬의 TycoonTest.
    /// **바뀜 (2026-11-30)**: 복사본을 만들 때마다 원본 내용으로 다시 채운다(GUID 유지) — 전엔 있으면 그대로 써서 새 설정(벨트 · 스캔 · 트럭 모델 등)이 빠졌다.
    /// FPS 창(`FpsCounterPrefab`)을 놓고, 자동 알바 = 하차 15 · 스캔 15 · 분류 35 · 상차 35 (100명).
    /// </summary>
    public static class TycoonTestBuilder
    {
        const int Size = 15;
        const int MaxLevel = 5; // TycoonTest.targetLevel 기본값과 같게
        const string Folder = "Assets/Data/Tycoon";
        const string ScenePath = "Assets/Scenes/TycoonTest.unity";
        const string FpsCounterPrefab = "Assets/Prefabs/Debug/FpsCounter.prefab";

        static readonly HashSet<string> refreshed = new(); // 한 번 Build에 복사본마다 한 번만 원본으로 다시 채운다 (두 번째 Copy가 바꾼 값을 지우지 않게)

        [MenuItem("APC/Test/Build Tycoon 15x15 (TycoonTest 씬 덮어쓰기)")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            refreshed.Clear();
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Data", "Tycoon");

            var database = Copy<GameDatabase>("GameDatabase");
            var layout = Copy<SiteLayout>("SiteLayout");
            var logistics = Copy<LogisticsConfig>("LogisticsConfig");
            var levels = Copy<LevelTable>("LevelTable");
            var controls = Copy<ControlsConfig>("ControlsConfig");

            var db = new SerializedObject(database);
            db.FindProperty("site").objectReferenceValue = layout;
            db.FindProperty("logistics").objectReferenceValue = logistics;
            db.FindProperty("levels").objectReferenceValue = levels;
            db.FindProperty("controls").objectReferenceValue = controls;
            db.ApplyModifiedPropertiesWithoutUndo();

            Set(logistics, so =>
            {
                so.FindProperty("inboundQueueSize").intValue = 5; // 하차 칸마다 줄 5대 — 트럭은 돌아오는 시간 없이 바로 다시 옴 (InboundQueue.FillAtOnce, M56-6)
                so.FindProperty("overflowBurstDelay").floatValue = 1e9f; // 넘침 터짐 끔 — 트럭이 끝없이 와 늘 터지고, 알바가 60초 수리에 묶여 출하가 0이었다
                so.FindProperty("shelfBurstRollInterval").floatValue = 1e9f;
            });
            Set(levels, so => so.FindProperty("source").objectReferenceValue = null); // 복사본은 CSV에서 다시 가져오지 않게
            Set(controls, so => so.FindProperty("maxDistance").floatValue = Size * 15f); // 부지 전체가 보이게
            var placements = Placements();
            Set(layout, so => WriteLayout(so, placements));
            AssetDatabase.SaveAssets();

            // 씬 파일 내용만 Game으로 덮어쓴다 — 지우고 복사하면 GUID가 바뀌어 빌드 설정(EditorBuildSettings) 항목과 어긋난다 (2026-11-30)
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); // 열린 TycoonTest를 내려놓고 덮어쓴다
            if (System.IO.File.Exists(ScenePath))
            {
                System.IO.File.Copy("Assets/Scenes/Game.unity", ScenePath, true);
                AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
            }
            else AssetDatabase.CopyAsset("Assets/Scenes/Game.unity", ScenePath);
            EditorSceneManager.OpenScene(ScenePath);
            // 씬 복사 · 열기 뒤엔 위에서 받은 에셋 참조가 끊길 수 있어 다시 읽는다 (안 그러면 GameManager.database가 비어 저장됨)
            BuildScene(Copy<GameDatabase>("GameDatabase"), Copy<SiteLayout>("SiteLayout"), placements);
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log($"[TycoonTestBuilder] {ScenePath} 생성 — 모듈 {placements.Count}개. Play하면 알바가 생성된다 (TycoonTest).");
        }

        // 알바는 인사 담당실에서 나오고(StaffSpawnPoint) 저금통은 사장실에 있다
        static readonly (string id, string asset)[] Rooms = { ("Office", "Module_Office"), ("HrRoom", "Module_HrRoom"), ("BossRoom", "Module_BossRoom") };

        static List<(string id, string asset, int row, int column, int rotation)> Placements()
        {
            var list = new List<(string, string, int, int, int)>();
            var storeDNamed = false;
            for (var r = 1; r <= Size; r++)
            {
                list.Add(($"In{r}", "Module_LotInbound", r, 1, 0));
                list.Add(($"Out{r}", "Module_LotOutbound", r, Size, 180));
                for (var c = 2; c < Size; c++)
                {
                    if (c == 2 && r <= Rooms.Length) { list.Add((Rooms[r - 1].id, Rooms[r - 1].asset, r, c, 270)); continue; } // 문은 동쪽(보관 쪽)
                    if (c == 2) { list.Add(($"Scan{r}", "Module_Scan", r, c, 0)); continue; } // 하차장 옆 = 스캔 구역 (씬 SiteGrid id와 같아야 칸이 열림)
                    var company = "ABCD"[(r + c) % 4];
                    // 지게차 직무는 id "StoreD"가 열려야 고용 후보에 나온다 (StaffService.IsRoleOpen)
                    var id = company == 'D' && !storeDNamed ? "StoreD" : $"Store{company}_R{r}C{c}";
                    storeDNamed |= id == "StoreD";
                    list.Add((id, $"Module_ShelfArea_{company}", r, c, 0));
                }
            }
            return list;
        }

        static void WriteLayout(SerializedObject so, List<(string id, string asset, int row, int column, int rotation)> placements)
        {
            // 처음부터 전부 열린 한 크기. 장 수 = 최대 레벨(LevelProgress.MaxLevel)이라 레벨만큼 같은 장을 둔다 — 비우면 레벨 1에 묶여 빨강 상자만 온다
            var stages = so.FindProperty("stages");
            stages.arraySize = MaxLevel;
            for (var i = 0; i < MaxLevel; i++)
            {
                var stage = stages.GetArrayElementAtIndex(i);
                stage.FindPropertyRelative("size").vector2IntValue = new Vector2Int(Size, Size);
                stage.FindPropertyRelative("earnedRequired").intValue = 0;
                stage.FindPropertyRelative("cost").intValue = 0;
            }
            var modules = so.FindProperty("modules");
            modules.arraySize = placements.Count;
            for (var i = 0; i < placements.Count; i++)
            {
                var p = placements[i];
                var e = modules.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("id").stringValue = p.id;
                e.FindPropertyRelative("module").objectReferenceValue = ModuleFactory.Load(p.asset);
                e.FindPropertyRelative("row").intValue = p.row;
                e.FindPropertyRelative("column").intValue = p.column;
                e.FindPropertyRelative("rotation").intValue = p.rotation;
                e.FindPropertyRelative("isStartArea").boolValue = true;
                e.FindPropertyRelative("unlockLevel").intValue = 1;
                e.FindPropertyRelative("stage").intValue = 1; // 원본 표의 장 번호가 남지 않게
                e.FindPropertyRelative("cost").intValue = 0;
                e.FindPropertyRelative("unlockWith").stringValue = "";
                e.FindPropertyRelative("content").stringValue = p.id;
            }

            // 배경 = 주차 칸 바닥 (하차 서쪽 0열, 상차 동쪽 끝) + 하차 칸 앞 도로(−1열, 나가는 트럭) + 하차 대기 줄 바닥(−2 ~ −4열, 잔디) (2026-11-25)
            const string bg = "Assets/Prefabs/Modules/Background/";
            var parking = AssetDatabase.LoadAssetAtPath<GameObject>(bg + "Module_BgParking_1.prefab");
            var road = AssetDatabase.LoadAssetAtPath<GameObject>(bg + "Module_BgRoad_1.prefab");
            var grass = AssetDatabase.LoadAssetAtPath<GameObject>(bg + "Module_BgGrass.prefab");
            var tiles = new List<(GameObject prefab, int row, int column, int rotation)>();
            for (var r = 1; r <= Size; r++)
            {
                tiles.Add((parking, r, 0, 0));
                tiles.Add((parking, r, Size + 1, 180));
                for (var c = -4; c <= -2; c++) tiles.Add((grass, r, c, 90));
            }
            for (var r = 0; r <= Size + 1; r++) tiles.Add((road, r, -1, 180)); // 세로 도로 — 위 · 아래 한 칸씩 더 (나가는 트럭이 끝에서 사라짐)
            var background = so.FindProperty("background");
            background.arraySize = tiles.Count;
            for (var i = 0; i < tiles.Count; i++)
            {
                var e = background.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("prefab").objectReferenceValue = tiles[i].prefab;
                e.FindPropertyRelative("row").intValue = tiles[i].row;
                e.FindPropertyRelative("column").intValue = tiles[i].column;
                e.FindPropertyRelative("rotation").intValue = tiles[i].rotation;
            }
        }

        static void BuildScene(GameDatabase database, SiteLayout layout, List<(string id, string asset, int row, int column, int rotation)> placements)
        {
            BuildKit.SetRef(Object.FindFirstObjectByType<APC.Core.GameManager>(), "database", database);
            var save = Object.FindFirstObjectByType<APC.Core.GameSave>(FindObjectsInactive.Include);
            if (save != null) Object.DestroyImmediate(save); // 시험 씬이 사용자 세이브를 읽거나 덮어쓰지 않게
            var footprints = Object.FindFirstObjectByType<APC.Visuals.Footprints>(FindObjectsInactive.Include);
            if (footprints != null) Object.DestroyImmediate(footprints.gameObject); // 발자국은 Game 씬에만 (2026-12-14 사용자)

            var grid = Object.FindFirstObjectByType<SiteGrid>();
            Object.DestroyImmediate(grid.GetComponent<StartSequence>()); // 시작 건설 순서 없이 전부 열린 채로
            Object.DestroyImmediate(grid.GetComponent<SiteExpansion>()); // 장 확장 없음 — 배경도 WriteLayout 것 그대로 (SiteBackground)
            for (var i = grid.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(grid.transform.GetChild(i).gameObject);

            var entries = new List<SiteGrid.Entry>();
            foreach (var placement in layout.Modules)
            {
                var instance = (SiteModule)PrefabUtility.InstantiatePrefab(placement.module, grid.transform);
                instance.transform.SetPositionAndRotation(layout.GetModuleCenter(placement, placement.module.Size), SiteLayout.GetRotation(placement));
                instance.name = $"Module_{placement.id}";
                entries.Add(new SiteGrid.Entry { id = placement.id, instance = instance });
            }
            grid.SetEntries(entries);
            EditorUtility.SetDirty(grid);

            // 하차 대기 줄은 하차 칸마다 칸 앞 (InboundBay.LineSlot) — 바닥은 배경 잔디 칸 (WriteLayout)
            // 바닥 = 부지 + 위 · 아래 도로 칸 (Plane 1칸 = 10m)
            var size = layout.CellSize;
            var north = 2f * size;
            var south = -(Size + 1f) * size;
            var ground = GameObject.Find("Site/Ground");
            // 높이는 Game 씬 값 그대로 — 고정 −0.05면 바닥 타일(윗면 −0.3)보다 위라 초록 판이 부지를 덮었다 (2026-11-30)
            ground.transform.localPosition = new Vector3((Size + 1) * 0.5f * size, ground.transform.localPosition.y, (north + south) * 0.5f);
            ground.transform.localScale = new Vector3((Size + 4) * size / 10f, 1f, (north - south) / 10f);

            var logistics = GameObject.Find("Site/Logistics");
            var tutorial = logistics.GetComponent<APC.UI.TutorialGuide>();
            if (tutorial != null) Object.DestroyImmediate(tutorial);
            var test = logistics.AddComponent<APC.Debugging.TycoonTest>();
            Set(test, so =>
            {
                // 알바 100명 (2026-11-27 사용자 요청). 검수가 없어져(M45) 그 15명은 상차로 — 상차가 선반 → 트럭을 혼자 한다
                foreach (var (role, count) in new[] { ("unload", 15), ("scan", 15), ("sort", 35), ("pick", 35) }) so.FindProperty(role).intValue = count;
            });
            AddPerformanceHud();
            var fps = AssetDatabase.LoadAssetAtPath<GameObject>(FpsCounterPrefab);
            if (fps != null) PrefabUtility.InstantiatePrefab(fps); // 왼쪽 아래 FPS 한 줄 (DEBUG · PERF 버튼 위)
            else Debug.LogWarning($"[TycoonTestBuilder] {FpsCounterPrefab}이 없어 FPS 창을 빼고 만듭니다.");

            var player = Object.FindFirstObjectByType<APC.Characters.PlayerMover>().transform;
            player.position = layout.CellCenter(1, 2) + new Vector3(0f, 0f, -3f);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        /// <summary>성능 패널: 왼쪽 아래 DEBUG 버튼 오른쪽에 [PERF], 패널은 디버그 패널(x 12~472) 오른쪽. 디버그 메뉴와 같은 1080 높이 기준.</summary>
        static void AddPerformanceHud()
        {
            if (Object.FindFirstObjectByType<APC.Debugging.PerformanceHUD>(FindObjectsInactive.Include) != null) return; // Game 씬에 이미 있음 (복사해 오면 두 개가 됐다, 2026-11-30)
            var canvasGo = new GameObject("PerformanceHUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000; // 팝업 위
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            var bottomLeft = Vector2.zero;
            var button = BuildKit.UIImage("Toggle", canvasGo.transform, bottomLeft, bottomLeft, new Vector2(152f + 64f, 12f + 28f), new Vector2(128f, 56f), new Color(0.15f, 0.15f, 0.15f, 0.85f), null);
            button.raycastTarget = true;
            var toggle = button.gameObject.AddComponent<Button>();
            var label = BuildKit.UIText("Label", button.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(128f, 56f), "PERF", 26f, BuildKit.BodyFont, Color.white);

            var panel = BuildKit.UIImage("Panel", canvasGo.transform, bottomLeft, bottomLeft, new Vector2(484f + 240f, 80f + 440f), new Vector2(480f, 880f), new Color(0f, 0f, 0f, 0.7f), null);
            var text = BuildKit.UIText("Text", panel.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(450f, 850f), "", 22f, BuildKit.BodyFont, Color.white);
            text.alignment = TextAlignmentOptions.TopLeft;

            var hud = canvasGo.AddComponent<APC.Debugging.PerformanceHUD>();
            BuildKit.SetRef(hud, "performanceText", text);
            BuildKit.SetRef(hud, "panel", panel.gameObject);
            BuildKit.SetRef(hud, "toggleButton", toggle);
            BuildKit.SetRef(hud, "toggleLabel", label);
        }

        static T Copy<T>(string name) where T : ScriptableObject
        {
            var path = $"{Folder}/{name}_Tycoon.asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null)
            {
                AssetDatabase.CopyAsset($"Assets/Data/{name}.asset", path);
                return AssetDatabase.LoadAssetAtPath<T>(path);
            }
            // 원본 내용으로 다시 채운다 (GUID는 그대로라 씬 참조가 안 끊김). 바꾸는 값은 Build가 이 뒤에 다시 넣는다
            var original = AssetDatabase.LoadAssetAtPath<T>($"Assets/Data/{name}.asset");
            if (original != null && !refreshed.Contains(path))
            {
                EditorUtility.CopySerialized(original, existing);
                existing.name = $"{name}_Tycoon";
                EditorUtility.SetDirty(existing);
                refreshed.Add(path);
            }
            return existing;
        }

        static void Set(Object target, System.Action<SerializedObject> edit)
        {
            var so = new SerializedObject(target);
            edit(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
