using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using APC.Workshop;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 성 맵 작업장 모델 · 프리팹: 큰 냉장고 · 온장고, 그 둘레에 플레이어가 놓는 개봉대 · 조합대, 그리고 교육장. `WebBuilder`가 부른다.
    /// 작업대는 건물과 같은 색 바닥판을 깔고 있다 — 놓을 때마다 그 색 바닥이 넓어져 한 작업장으로 보인다.
    /// </summary>
    static class WebModels
    {
        public const string Folder = "Assets/Prefabs/Castle";

        /// <summary>냉장고 · 온장고마다 다른 색 · 무늬.</summary>
        sealed class Theme
        {
            public string Name, Id;
            public CargoBranch Branch;
            public StationKind Hub;
            public bool Cold;
            public Tint Floor, Edge, Body, Dark, Mat;
        }

        static readonly Theme[] Themes =
        {
            new() { Name = "Cold", Id = CastleStages.Cold, Branch = CargoBranch.Cold, Hub = StationKind.Chill, Cold = true, Floor = Tint.Ice, Edge = Tint.IceDeep, Body = Tint.Ice, Dark = Tint.Navy, Mat = Tint.IceDeep },
            new() { Name = "Warm", Id = CastleStages.Warm, Branch = CargoBranch.Green, Hub = StationKind.Heat, Cold = false, Floor = Tint.Peach, Edge = Tint.Orange, Body = Tint.Peach, Dark = Tint.RedDeep, Mat = Tint.OrangeDeep },
        };

        public static GameObject[] Hubs(Material material) => System.Array.ConvertAll(Themes, theme => Hub(theme, material));

        /// <summary>둘레에 놓는 작업대: (카탈로그 ID, 딸린 건물 ID, 프리팹). 냉동 · 온기마다 개봉대 · 조합대.</summary>
        public static (string id, string home, StationKind kind, GameObject prefab)[] Benches(Material material)
        {
            var list = new System.Collections.Generic.List<(string, string, StationKind, GameObject)>();
            foreach (var theme in Themes)
                foreach (var kind in new[] { StationKind.Open, StationKind.Pack }) list.Add((BenchId(theme, kind), theme.Id, kind, Bench(theme, kind, material)));
            return list.ToArray();
        }

        static string BenchId(Theme theme, StationKind kind) => $"{theme.Name}{kind}";

        // 바닥판: 두꺼운 색 테두리 + 옅은 안쪽 (서는 자리까지 덮는다)
        static IdeaShapes Mat(IdeaShapes s, Theme theme, float x0, float z0, float x1, float z1)
        {
            var (center, size) = (new Vector3((x0 + x1) * 0.5f, 0.018f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.03f, z1 - z0));
            return s.Round(center, size, theme.Edge, 0.012f).Round(center + Vector3.up * 0.006f, size - new Vector3(0.36f, 0f, 0.36f), theme.Floor, 0.012f);
        }

        static GameObject Bench(Theme theme, StationKind kind, Material material)
        {
            var spec = BenchOf(theme, kind);
            var root = IdeaModels.Bench(spec, material);
            root.name = BenchId(theme, kind);
            IdeaModels.Id(root, root.name);
            var half = spec.Body.x * 0.5f;
            IdeaModels.Model("Floor", Mat(new IdeaShapes(), theme, -half - 0.25f, -2.85f, half + 2.1f, 1f).Save($"Web_Floor_{theme.Name}{kind}"), material, root.transform);
            return IdeaModels.SavePrefab(root, $"{Folder}/{root.name}.prefab");
        }

        static GameObject Hub(Theme theme, Material material)
        {
            // 투입구 · 잠김 재질 · 여는 발판은 지금 창고 프리팹 것을 그대로 (원본은 `NewGame_Teams`와 같이 쓰므로 사본으로)
            var root = PrefabUtility.LoadPrefabContents($"Assets/Prefabs/Full/Landmark_{(theme.Cold ? "Cold" : "Green")}.prefab");
            root.name = $"Hub_{theme.Name}";
            for (var i = root.transform.childCount - 1; i >= 0; i--)
                if (root.transform.GetChild(i).name.StartsWith("Line_")) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            // 몸체
            var art = root.transform.Find("Art");
            for (var i = art.childCount - 1; i >= 0; i--) Object.DestroyImmediate(art.GetChild(i).gameObject);
            art.localScale = Vector3.one;
            IdeaModels.Model("Model", Mat(theme.Cold ? BigFridge() : BigOven(), theme, -5.5f, -6.5f, 5.5f, 5.3f).Save($"Web_Hub_{theme.Name}"), material, art);
            var body = root.transform.Find("Body").GetComponent<BoxCollider>();
            (body.center, body.size) = (new Vector3(0f, 3f, 0f), new Vector3(6.8f, 6f, 6.4f));
            var counter = body.gameObject.AddComponent<BoxCollider>();
            (counter.center, counter.size) = (new Vector3(0f, 0.45f, -4.1f), new Vector3(8f, 0.9f, 1.4f));

            // 투입구: 서쪽 옆면
            var intake = root.transform.Find("Intake");
            intake.localPosition = new Vector3(-4.5f, 0f, 1.5f);
            if (intake.Find("Line") is { } frame) Object.DestroyImmediate(frame.gameObject);
            var door = intake.GetComponentInChildren<StorageZone>(true);
            for (var i = door.transform.childCount - 1; i >= 0; i--) if (door.transform.GetChild(i).GetComponent<WorkSlot>() != null) Object.DestroyImmediate(door.transform.GetChild(i).gameObject);
            door.transform.localPosition = Vector3.zero;
            Resize(door, new Vector2(1.8f, 3f));
            for (var i = -1; i <= 1; i++) Slot(door.transform, new Vector3(-0.25f, 0f, i), 90f);

            // 가운데 기계 (열리면 켜짐)
            var hub = new GameObject("Hub");
            hub.transform.SetParent(root.transform, false);
            var station = hub.AddComponent<Workstation>();
            var outputs = new[] { -3.3f, -2.1f, -0.9f, 0.3f }; // 팩 상자 · 상품 둘 · 식힌(데운) 팩 — `WorkshopConfig_Castle` 레시피 순서
            var so = new SerializedObject(station);
            so.FindProperty("kind").intValue = (int)theme.Hub;
            Points(so.FindProperty("inputRoots"), hub.transform, "In", new[] { 3f });
            Points(so.FindProperty("outputRoots"), hub.transform, "Out", outputs);
            so.FindProperty("workPoint").objectReferenceValue = Point(hub.transform, "Work", new Vector3(0f, 2.6f, -3.3f));
            so.FindProperty("viewSpot").vector3Value = new Vector3(0f, 4.3f, -4f);
            so.FindProperty("slotHeight").floatValue = 1.7f;
            // 면마다 꺼내는 자리 · 넣는 자리 (서쪽은 투입구가 있어 꺼내는 자리만)
            var firstOut = Gate<StationOutputZone>("Out_S", new Vector3(-1.5f, 0f, -5.6f), new Vector2(3f, 1.6f), 0f);
            Gate<StationOutputZone>("Out_N", new Vector3(1.5f, 0f, 4.3f), new Vector2(3f, 1.8f), 180f);
            Gate<StationOutputZone>("Out_E", new Vector3(4.5f, 0f, -1.5f), new Vector2(1.8f, 3f), 270f);
            Gate<StationOutputZone>("Out_W", new Vector3(-4.5f, 0f, -1.5f), new Vector2(1.8f, 3f), 90f);
            var firstIn = Gate<StationInputZone>("In_S", new Vector3(1.5f, 0f, -5.6f), new Vector2(3f, 1.6f), 0f);
            Gate<StationInputZone>("In_N", new Vector3(-1.5f, 0f, 4.3f), new Vector2(3f, 1.8f), 180f);
            Gate<StationInputZone>("In_E", new Vector3(4.5f, 0f, 1.5f), new Vector2(1.8f, 3f), 270f);
            so.FindProperty("inputZone").objectReferenceValue = firstIn;
            so.FindProperty("outputZone").objectReferenceValue = firstOut;
            so.ApplyModifiedPropertiesWithoutUndo();

            T Gate<T>(string name, Vector3 at, Vector2 size, float yaw) where T : InteractionZone
            {
                var wide = size.x > size.y;
                var out0 = Quaternion.Euler(0f, yaw, 0f) * Vector3.back * 0.2f; // 몸체에서 살짝 떨어져
                var zone = IdeaModels.Zone<T>(hub.transform, name, at, size, new[] { (out0 + (wide ? Vector3.left : Vector3.back) * 0.9f, yaw), (out0, yaw), (out0 + (wide ? Vector3.right : Vector3.forward) * 0.9f, yaw) });
                BuildKit.SetRef(zone, "station", station);
                return zone;
            }

            var land = IdeaModels.Model("Land", null, material, root.transform); // 메시는 성 단계에 맞춰 게임에서 (`StationWeb.Spread`)
            land.transform.localPosition = new Vector3(0f, 0.015f, 0f);
            land.SetActive(false);
            so = new SerializedObject(root.AddComponent<StationWeb>());
            so.FindProperty("branch").intValue = (int)theme.Branch;
            so.FindProperty("hub").objectReferenceValue = station;
            so.FindProperty("intake").objectReferenceValue = intake.GetComponent<SharedStorage>();
            so.FindProperty("land").objectReferenceValue = land.GetComponent<MeshFilter>();
            so.FindProperty("landUv").vector2Value = IdeaShapes.Uv(theme.Edge);
            so.ApplyModifiedPropertiesWithoutUndo();

            // 발판: 열기, 그다음 앞마당에 나란히 셋 — 개봉대 · 조합대 · 벨트 (`CastleStages.WebPads` 안)
            var pads = new[] { new Vector3(0f, 0f, -7.8f), new Vector3(-3f, 0f, -7.8f), new Vector3(0f, 0f, -7.8f), new Vector3(3f, 0f, -7.8f) };
            so = new SerializedObject(root.GetComponent<AnnexLandmark>());
            var list = so.FindProperty("padSpots");
            list.arraySize = pads.Length;
            for (var i = 0; i < pads.Length; i++) list.GetArrayElementAtIndex(i).vector3Value = pads[i];
            var open = so.FindProperty("openParts");
            open.arraySize = 2;
            open.GetArrayElementAtIndex(0).objectReferenceValue = intake.gameObject;
            open.GetArrayElementAtIndex(1).objectReferenceValue = hub;
            so.ApplyModifiedPropertiesWithoutUndo();
            intake.gameObject.SetActive(false);
            hub.SetActive(false);

            System.IO.Directory.CreateDirectory(Folder);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/Hub_{theme.Name}.prefab");
            PrefabUtility.UnloadPrefabContents(root);
            return saved;
        }

        static IdeaModels.StationSpec BenchOf(Theme theme, StationKind kind)
        {
            float[] inputs, outputs;
            IdeaShapes shape;
            if (kind == StationKind.Open)
            {
                (inputs, outputs) = (new[] { -0.95f }, new[] { 0.95f });
                shape = IdeaModels.OpenTable(theme.Body, theme.Dark, theme.Mat, inputs, outputs);
            }
            else
            {
                (inputs, outputs) = (new[] { -1.5f, -0.6f }, new[] { 1.45f });
                shape = IdeaModels.PackTable(theme.Body, theme.Dark, theme.Mat, inputs, outputs);
            }
            return new IdeaModels.StationSpec { Kind = kind, Id = $"Web_{kind}_{theme.Name}", Body = new Vector2(kind == StationKind.Open ? 3f : 4f, 1.5f), Inputs = inputs, Outputs = outputs, Work = kind == StationKind.Open ? 0.02f : 0.55f, Shape = shape };
        }

        // ── 가운데 건물 ─────────────────────────────

        static readonly Quaternion Front = Quaternion.Euler(-90f, 0f, 0f); // 앞면(−z)에 붙임

        // 앞쪽 진열대: 왼쪽 = 꺼내는 재료 넷, 오른쪽 = 넣는 팩
        static IdeaShapes Counter(IdeaShapes s, Tint body, Tint dark, Tint input)
        {
            s.Round(new Vector3(0f, 0.37f, -4.1f), new Vector3(7.8f, 0.72f, 1.24f), body, 0.06f).Box(new Vector3(0f, 0.07f, -4.1f), new Vector3(7.9f, 0.14f, 1.32f), dark)
                .Round(new Vector3(0f, 0.76f, -4.1f), new Vector3(8f, 0.1f, 1.42f), Tint.Wood, 0.03f);
            foreach (var x in new[] { -3.3f, -2.1f, -0.9f, 0.3f }) s.Round(new Vector3(x, 0.81f, -4.1f), new Vector3(0.95f, 0.03f, 1.16f), Tint.Green, 0.012f);
            return s.Round(new Vector3(3f, 0.81f, -4.1f), new Vector3(0.95f, 0.03f, 1.16f), input, 0.012f);
        }

        // 지붕 위 투입 깔때기: 상자가 여기로 날아 들어간다 (`LandmarkSorter`, 높이 7.6m)
        static IdeaShapes Hopper(IdeaShapes s, float y, Tint body, Tint rim) => s
            .Tube(new Vector3(0f, y, 0.2f), 0.9f, 1.55f, 0.9f, 20, body).Tube(new Vector3(0f, y + 0.85f, 0.2f), 1.62f, 1.62f, 0.2f, 20, rim).Tube(new Vector3(0f, y + 1.02f, 0.2f), 1.3f, 1.3f, 0.05f, 20, Tint.Ink);

        // 옆 · 뒷면의 꺼내는 창 (어느 쪽에서든 집고 놓는다)
        static IdeaShapes Hatches(IdeaShapes s, Tint frame, Tint glass)
        {
            foreach (var (at, yaw) in new[] { (new Vector3(0f, 0f, 3.2f), 180f), (new Vector3(3.4f, 0f, 0f), 270f), (new Vector3(-3.4f, 0f, 0f), 90f) })
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                foreach (var x in new[] { -1.5f, 1.5f })
                    s.Round(at + q * new Vector3(x, 1.25f, -0.02f), new Vector3(2.3f, 1.5f, 0.2f), frame, 0.06f, q).Round(at + q * new Vector3(x, 1.25f, -0.1f), new Vector3(1.9f, 1.1f, 0.12f), glass, 0.04f, q)
                        .Round(at + q * new Vector3(x, 0.5f, -0.3f), new Vector3(2.4f, 0.12f, 0.6f), Tint.Steel, 0.03f, q);
            }
            return s;
        }

        static IdeaShapes BigFridge()
        {
            var s = Counter(new IdeaShapes(), Tint.Ice, Tint.Navy, Tint.IceDeep);
            s.Round(new Vector3(0f, 3.15f, 0f), new Vector3(6.8f, 6.1f, 6.4f), Tint.White, 0.32f)
                .Box(new Vector3(0f, 0.2f, 0f), new Vector3(6.95f, 0.4f, 6.55f), Tint.Navy)
                .Round(new Vector3(0f, 6.25f, 0f), new Vector3(7.2f, 0.55f, 6.8f), Tint.IceDeep, 0.18f);
            foreach (var x in new[] { -1.62f, 1.62f }) // 앞문 두 짝 + 손잡이
                s.Round(new Vector3(x, 3.45f, -3.2f), new Vector3(3.05f, 4.7f, 0.24f), Tint.Frost, 0.1f).Round(new Vector3(x, 3.75f, -3.3f), new Vector3(2.4f, 3.4f, 0.14f), Tint.Glass, 0.06f)
                    .Box(new Vector3(x, 3.1f, -3.39f), new Vector3(2.2f, 0.08f, 0.04f), Tint.White).Box(new Vector3(x, 4.3f, -3.39f), new Vector3(2.2f, 0.08f, 0.04f), Tint.White)
                    .Round(new Vector3(-Mathf.Sign(x) * 0.3f, 3.5f, -3.5f), new Vector3(0.17f, 2f, 0.2f), Tint.SteelDark, 0.07f);
            s.Snow(new Vector3(-1.62f, 3.72f, -3.4f), 1.5f, Tint.White, Front).Snow(new Vector3(1.62f, 3.72f, -3.4f), 1.5f, Tint.White, Front);
            s.Tube(new Vector3(0f, 6.25f, -3.42f), 0.72f, 0.72f, 0.1f, 24, Tint.White, Front).Snow(new Vector3(0f, 6.25f, -3.56f), 1.05f, Tint.IceDeep, Front);
            for (var i = 0; i < 13; i++) // 지붕 고드름
            {
                var x = -3.3f + i * 0.55f;
                if (Mathf.Abs(x) < 0.85f) continue;
                s.Tube(new Vector3(x, 6f, -3.36f), 0.13f, 0.012f, 0.35f + (i * 7 % 5) * 0.12f, 6, Tint.Frost, Quaternion.Euler(180f, 0f, 0f));
            }
            foreach (var (x, z, r) in new[] { (-2.5f, 1.6f, 0.95f), (2.4f, 1.9f, 1.1f), (2.6f, -1.5f, 0.8f), (-2.4f, -1.7f, 0.85f) }) s.Ball(new Vector3(x, 6.5f, z), new Vector3(r, 0.42f, r), Tint.White, 12); // 눈
            return Hopper(Hatches(s, Tint.IceDeep, Tint.Glass), 6.45f, Tint.Ice, Tint.IceDeep);
        }

        static IdeaShapes BigOven()
        {
            var s = Counter(new IdeaShapes(), Tint.Peach, Tint.RedDeep, Tint.OrangeDeep);
            s.Round(new Vector3(0f, 3f, 0f), new Vector3(6.8f, 5.8f, 6.4f), Tint.Orange, 0.42f)
                .Box(new Vector3(0f, 0.2f, 0f), new Vector3(6.95f, 0.4f, 6.55f), Tint.RedDeep)
                .Round(new Vector3(0f, 6f, 0f), new Vector3(7.2f, 0.7f, 6.8f), Tint.Red, 0.24f);
            // 큰 화덕 문 + 불빛 + 손잡이
            s.Round(new Vector3(0f, 2.9f, -3.2f), new Vector3(5.4f, 3.3f, 0.26f), Tint.RedDeep, 0.12f).Round(new Vector3(0f, 2.9f, -3.32f), new Vector3(4.7f, 2.6f, 0.16f), Tint.Glow, 0.08f)
                .Box(new Vector3(0f, 2.35f, -3.42f), new Vector3(4.4f, 0.1f, 0.05f), Tint.OrangeDeep).Box(new Vector3(0f, 3.25f, -3.42f), new Vector3(4.4f, 0.1f, 0.05f), Tint.OrangeDeep)
                .Round(new Vector3(0f, 4.72f, -3.5f), new Vector3(4.6f, 0.2f, 0.22f), Tint.Steel, 0.08f);
            foreach (var x in new[] { -1.5f, -0.5f, 0.5f, 1.5f }) // 굽는 찐빵 · 불꽃
                s.Ball(new Vector3(x, 2.62f, -3.44f), new Vector3(0.38f, 0.26f, 0.12f), Tint.White, 12).Ball(new Vector3(x, 1.9f, -3.42f), new Vector3(0.2f, 0.36f, 0.08f), Tint.OrangeDeep, 8).Ball(new Vector3(x, 1.84f, -3.47f), new Vector3(0.11f, 0.22f, 0.06f), Tint.Yellow, 8);
            foreach (var x in new[] { -2.4f, -1.7f, 1.7f, 2.4f }) s.Tube(new Vector3(x, 5.25f, -3.2f), 0.24f, 0.2f, 0.2f, 14, Tint.Cream, Front); // 조절 손잡이
            s.Tube(new Vector3(0f, 5.95f, -3.42f), 0.78f, 0.78f, 0.1f, 24, Tint.Cream, Front).Sun(new Vector3(0f, 5.95f, -3.56f), 1.15f, Tint.OrangeDeep, Front);
            foreach (var x in new[] { -2.5f, 2.5f }) // 굴뚝 + 김
                s.Tube(new Vector3(x, 6.2f, 1.7f), 0.42f, 0.38f, 1.5f, 14, Tint.SteelDark).Tube(new Vector3(x, 7.6f, 1.7f), 0.58f, 0.5f, 0.24f, 14, Tint.Steel).Ball(new Vector3(x + 0.1f, 8.2f, 1.7f), Vector3.one * 0.36f, Tint.White, 10).Ball(new Vector3(x - 0.15f, 8.7f, 1.75f), Vector3.one * 0.26f, Tint.White, 10);
            return Hopper(Hatches(s, Tint.RedDeep, Tint.Glow), 6.3f, Tint.Orange, Tint.Yellow);
        }

        // ── 교육장: 드는 수 강화(`ZoneBuilding`) + 특성 교육(`TrainingRoom`)을 한 건물로 ─────────────────────────────

        public static GameObject Academy(Material material)
        {
            var root = new GameObject("Castle_Academy");
            IdeaModels.Id(root, CastleStages.Training);
            var s = new IdeaShapes()
                .Round(new Vector3(0f, 0.02f, 0f), new Vector3(11f, 0.05f, 10.4f), Tint.Purple, 0.02f).Round(new Vector3(0f, 0.035f, 0f), new Vector3(10.4f, 0.05f, 9.8f), Tint.Cream, 0.02f)
                .Round(new Vector3(0f, 2.3f, 4.1f), new Vector3(8.4f, 3.4f, 0.4f), Tint.WoodDark, 0.12f).Round(new Vector3(0f, 2.3f, 3.86f), new Vector3(7.8f, 2.8f, 0.14f), Tint.GreenDeep, 0.05f)
                .Box(new Vector3(-2.4f, 3.2f, 3.77f), new Vector3(1.9f, 0.12f, 0.03f), Tint.White).Box(new Vector3(-2.7f, 2.8f, 3.77f), new Vector3(1.3f, 0.12f, 0.03f), Tint.White).Box(new Vector3(-2.2f, 2.4f, 3.77f), new Vector3(2.3f, 0.12f, 0.03f), Tint.White)
                .Sun(new Vector3(2.4f, 2.75f, 3.77f), 1.3f, Tint.Yellow, Front).Box(new Vector3(0f, 1.25f, 3.77f), new Vector3(6.2f, 0.36f, 0.05f), Tint.Ink);
            foreach (var x in new[] { -3.9f, 3.9f }) s.Tube(new Vector3(x, 0f, 4.1f), 0.2f, 0.2f, 4.6f, 10, Tint.PurpleDeep).Ball(new Vector3(x, 4.75f, 4.1f), Vector3.one * 0.32f, Tint.Gold, 12);
            // 지붕 위 학사모
            s.Tube(new Vector3(0f, 4f, 4.1f), 0.75f, 0.9f, 0.55f, 16, Tint.Navy).Round(new Vector3(0f, 4.65f, 4.1f), new Vector3(2.5f, 0.16f, 2.5f), Tint.Navy, 0.05f, Quaternion.Euler(0f, 45f, 0f)).Ball(new Vector3(0f, 4.8f, 4.1f), Vector3.one * 0.14f, Tint.Gold, 8)
                .Tube(new Vector3(1.2f, 4.65f, 3.5f), 0.06f, 0.06f, 0.75f, 6, Tint.Gold, Quaternion.Euler(180f, 0f, 0f)).Ball(new Vector3(1.2f, 3.85f, 3.5f), new Vector3(0.14f, 0.24f, 0.14f), Tint.Gold, 8);
            foreach (var x in new[] { -3f, -1f, 1f, 3f }) // 교육생 의자 · 앞의 책 더미
                s.Tube(new Vector3(x, 0.05f, -0.4f), 0.32f, 0.32f, 0.34f, 14, Tint.PinkDeep).Tube(new Vector3(x, 0.39f, -0.4f), 0.38f, 0.38f, 0.09f, 14, Tint.Pink);
            var i = 0;
            foreach (var tint in new[] { Tint.Red, Tint.Teal, Tint.Gold }) s.Round(new Vector3(-4.4f, 0.2f + 0.26f * i, 1.4f), new Vector3(1.1f - i * 0.12f, 0.24f, 0.8f), tint, 0.05f, Quaternion.Euler(0f, 12f * i++, 0f));
            var art = new GameObject("Art").transform;
            art.SetParent(root.transform, false);
            IdeaModels.Model("Model", s.Save("Castle_Academy"), material, art);
            var board = root.AddComponent<BoxCollider>();
            (board.center, board.size) = (new Vector3(0f, 2f, 4.1f), new Vector3(8.4f, 4f, 0.6f));

            var building = new SerializedObject(root.AddComponent<ZoneBuilding>());
            building.FindProperty("kind").intValue = (int)ZoneBuilding.Kind.Training;
            building.FindProperty("art").objectReferenceValue = art;
            building.FindProperty("padSpot").vector3Value = new Vector3(0f, 0f, -3.9f);
            building.ApplyModifiedPropertiesWithoutUndo();

            var room = new SerializedObject(root.AddComponent<TrainingRoom>());
            Points(room.FindProperty("teacherSeats"), root.transform, "Teacher", new[] { -1.4f, 1.4f }, 0f, 2.3f, 180f);
            Points(room.FindProperty("studentSeats"), root.transform, "Student", new[] { -3f, -1f, 1f, 3f }, 0f, -0.4f, 0f);
            var bar = new GameObject("Bar").transform; // 왼쪽 끝 기준으로 늘어난다
            bar.SetParent(root.transform, false);
            bar.localPosition = new Vector3(-3.05f, 1.25f, 3.72f);
            IdeaModels.Model("Fill", new IdeaShapes().Box(new Vector3(3.05f, 0f, 0f), new Vector3(6.1f, 0.26f, 0.04f), Tint.Yellow).Save("Castle_AcademyBar"), material, bar);
            room.FindProperty("progressBar").objectReferenceValue = bar;
            room.FindProperty("label").objectReferenceValue = BuildKit.BillboardLabel(root.transform, "교육장", new Vector3(0f, 5.6f, 3.8f), 7f);
            room.ApplyModifiedPropertiesWithoutUndo();
            return IdeaModels.SavePrefab(root, $"{Folder}/Castle_Academy.prefab");
        }

        // ── 공용 ─────────────────────────────

        static void Resize(InteractionZone zone, Vector2 size)
        {
            var so = new SerializedObject(zone);
            so.FindProperty("size").vector2Value = size;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Slot(Transform zone, Vector3 at, float yaw)
        {
            var slot = new GameObject("WorkSlot", typeof(WorkSlot)).transform;
            slot.SetParent(zone, false);
            slot.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        }

        static Transform Point(Transform parent, string name, Vector3 at, float yaw = 0f)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            return point;
        }

        static void Points(SerializedProperty list, Transform parent, string name, float[] xs, float y = 0.83f, float z = -4.1f, float yaw = 0f)
        {
            list.arraySize = xs.Length;
            for (var i = 0; i < xs.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = Point(parent, $"{name}_{i}", new Vector3(xs[i], y, z), yaw);
        }
    }
}
