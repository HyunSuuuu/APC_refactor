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
    /// 거미줄 작업장 모델 · 프리팹 (성 맵): 큰 냉장고 · 온장고 + 45°마다 뻗는 갈래(바닥 길 · 부채꼴 · 공중 줄 · 작업대) + 갈래 사이 가로 줄, 그리고 교육장. `WebBuilder`가 부른다.
    /// 모든 메시의 원점은 작업장 가운데 — 게임에서 크기만 키우면 가운데에서 바깥으로 뻗어 나간다 (`StationWeb.Stretch`).
    /// </summary>
    static class WebModels
    {
        public const string Folder = "Assets/Prefabs/Castle";
        const float Reach = 9.2f;        // 가운데 → 작업대
        const float Edge = 11f;          // 바닥 바깥 가장자리
        const float PadOut = 11.9f;      // 벨트 발판
        const float PoleHeight = 3.1f;   // 갈래 끝 기둥
        const float RoofHeight = 6.5f;   // 줄이 시작하는 지붕 높이
        const float Step = 360f / StationWeb.Slots;
        public const int GateSlot = 6;   // 서쪽 = 상자가 들어오는 입구

        /// <summary>여는 순서: (45° 칸, 종류, 성 단계). 개봉대 1대가 조합대 3대를 먹인다. 앞쪽(카메라 쪽)부터.</summary>
        static readonly (int slot, StationKind kind, int stage)[] Order =
        {
            (5, StationKind.Open, 2), (4, StationKind.Pack, 2), (3, StationKind.Pack, 2), (2, StationKind.Pack, 2),
            (7, StationKind.Open, 3), (1, StationKind.Pack, 3), (0, StationKind.Pack, 3),
        };

        /// <summary>냉장고 · 온장고마다 다른 색 · 무늬.</summary>
        sealed class Theme
        {
            public string Name, Id;
            public CargoBranch Branch;
            public StationKind Hub;
            public bool Cold;
            public Tint Floor, FloorDeep, Path, Line, Bead, Body, Dark, Mat;
        }

        static readonly Theme[] Themes =
        {
            new() { Name = "Cold", Id = CastleStages.Cold, Branch = CargoBranch.Cold, Hub = StationKind.Chill, Cold = true, Floor = Tint.Frost, FloorDeep = Tint.Ice, Path = Tint.IceDeep, Line = Tint.IceDeep, Bead = Tint.White, Body = Tint.Ice, Dark = Tint.Navy, Mat = Tint.IceDeep },
            new() { Name = "Warm", Id = CastleStages.Warm, Branch = CargoBranch.Green, Hub = StationKind.Heat, Cold = false, Floor = Tint.Cream, FloorDeep = Tint.Peach, Path = Tint.Orange, Line = Tint.RedDeep, Bead = Tint.Yellow, Body = Tint.Peach, Dark = Tint.RedDeep, Mat = Tint.OrangeDeep },
        };

        public static GameObject[] Hubs(Material material) => System.Array.ConvertAll(Themes, theme => Hub(theme, material));

        static Vector3 At(int slot, float distance, float y = 0f) => Quaternion.Euler(0f, slot * Step, 0f) * new Vector3(0f, y, distance);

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
            IdeaModels.Model("Model", (theme.Cold ? BigFridge() : BigOven()).Save($"Web_Hub_{theme.Name}"), material, art);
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

            Spokes(theme, material, root, station, intake.GetComponent<SharedStorage>());

            var pads = new Vector3[1 + Order.Length * 2];
            pads[0] = new Vector3(0f, 0f, -7.4f);
            for (var i = 0; i < Order.Length; i++)
            {
                pads[1 + i] = At(Order[i].slot, Reach);
                pads[1 + Order.Length + i] = At(Order[i].slot, PadOut);
            }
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

        static void Spokes(Theme theme, Material material, GameObject root, Workstation hub, SharedStorage intake)
        {
            var parts = new GameObject("Web").transform;
            parts.SetParent(root.transform, false);
            var web = root.AddComponent<StationWeb>();
            var so = new SerializedObject(web);
            so.FindProperty("branch").intValue = (int)theme.Branch;
            so.FindProperty("hub").objectReferenceValue = hub;
            so.FindProperty("intake").objectReferenceValue = intake;
            so.FindProperty("reach").floatValue = Reach;

            var path = Strand(theme, false).Save($"Web_Strand_{theme.Name}");
            var floor = Sector(theme).Save($"Web_Sector_{theme.Name}");
            var threads = Threads(theme).Save($"Web_Thread_{theme.Name}");
            so.FindProperty("gate").objectReferenceValue = Turned("Gate", Strand(theme, true).Save($"Web_Gate_{theme.Name}"), GateSlot).transform;

            var list = so.FindProperty("spokes");
            list.arraySize = Order.Length;
            for (var i = 0; i < Order.Length; i++)
            {
                var (slot, kind, stage) = Order[i];
                var bench = IdeaModels.Bench(BenchOf(theme, kind), material);
                bench.name = $"Spoke_{i + 1}_{kind}";
                bench.transform.SetParent(parts, false);
                bench.transform.SetLocalPositionAndRotation(At(slot, Reach), Quaternion.Euler(0f, slot * Step, 0f)); // 앞(−z)이 가운데를 본다
                bench.SetActive(false);
                var item = list.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("station").objectReferenceValue = bench.GetComponent<Workstation>();
                item.FindPropertyRelative("slot").intValue = slot;
                item.FindPropertyRelative("stage").intValue = stage;
                item.FindPropertyRelative("strand").objectReferenceValue = Turned($"Strand_{slot}", path, slot).transform;
                item.FindPropertyRelative("sector").objectReferenceValue = Turned($"Sector_{slot}", floor, slot).transform;
            }
            var lines = so.FindProperty("threads");
            lines.arraySize = StationWeb.Slots;
            for (var slot = 0; slot < StationWeb.Slots; slot++)
            {
                lines.GetArrayElementAtIndex(slot).FindPropertyRelative("slot").intValue = slot;
                lines.GetArrayElementAtIndex(slot).FindPropertyRelative("line").objectReferenceValue = Turned($"Thread_{slot}", threads, slot).transform;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject Turned(string name, Mesh mesh, int slot)
            {
                var go = IdeaModels.Model(name, mesh, material, parts);
                go.transform.localRotation = Quaternion.Euler(0f, slot * Step, 0f);
                go.SetActive(false);
                return go;
            }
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

        // ── 거미줄 (0번 칸 = +z 방향으로 만들어 돌려 쓴다) ─────────────────────────────

        static IdeaShapes Sector(Theme theme) => new IdeaShapes()
            .Sector(-Step * 0.5f, Step * 0.5f, 0f, Edge, 0.02f, theme.Floor, 5, 0.55f)
            .Sector(-Step * 0.5f, Step * 0.5f, 0f, 6.3f, 0.028f, theme.FloorDeep, 4, 0.4f);

        /// <summary>갈래 길: 바닥 길 + 화살표 + 지붕에서 기둥까지 늘어진 줄. gate = 상자가 들어오는 입구 (안쪽 화살표 · 문).</summary>
        static IdeaShapes Strand(Theme theme, bool gate)
        {
            var s = new IdeaShapes();
            if (gate) s.Sector(-Step * 0.5f, Step * 0.5f, 0f, Edge, 0.02f, theme.Floor, 5, 0.55f).Sector(-Step * 0.5f, Step * 0.5f, 0f, 6.3f, 0.028f, theme.FloorDeep, 4, 0.4f);
            s.Ribbon(0f, 3.4f, gate ? Edge - 0.4f : 8.5f, 0f, 1.7f, 0.036f, theme.Path).Ribbon(0f, 3.4f, gate ? Edge - 0.4f : 8.5f, 0f, 1.35f, 0.044f, Tint.White);
            for (var r = 6.6f; r < (gate ? Edge - 0.6f : 8.4f); r += 0.85f) s.Chevron(0f, r, 0.8f, !gate, 0.052f, theme.Path);
            foreach (var side in gate ? new[] { -1.5f, 1.5f } : new[] { 0f })
            {
                var pole = gate ? Edge - 0.8f : 10.25f;
                s.Tube(new Vector3(side, 0f, pole), 0.13f, 0.09f, PoleHeight, 8, theme.Line).Tube(new Vector3(side, 0f, pole), 0.26f, 0.2f, 0.18f, 10, theme.Dark)
                    .Cable(new Vector3(side * 0.6f, RoofHeight, 3f), new Vector3(side, PoleHeight, pole), 0.9f, 0f, 0.05f, theme.Line, 5, theme.Bead, 0.12f);
                Emblem(s, theme, new Vector3(side, PoleHeight + 0.35f, pole), 0.75f, Quaternion.Euler(-60f, 0f, 0f));
            }
            if (gate) s.Round(new Vector3(0f, PoleHeight - 0.25f, Edge - 0.8f), new Vector3(3.4f, 0.5f, 0.24f), theme.Path, 0.08f);
            return s;
        }

        /// <summary>이웃한 두 갈래를 잇는 줄: 공중(기둥 끝끼리 · 중간) + 바닥 실 두 겹. 가운데 쪽으로 처진다.</summary>
        static IdeaShapes Threads(Theme theme)
        {
            Vector3 P(float degrees, float r, float y) => Quaternion.Euler(0f, degrees, 0f) * new Vector3(0f, y, r);
            var s = new IdeaShapes()
                .Cable(P(0f, 10.25f, PoleHeight), P(Step, 10.25f, PoleHeight), 0.35f, 0.55f, 0.045f, theme.Line, 4, theme.Bead, 0.11f)
                .Cable(P(0f, 6.4f, 4.05f), P(Step, 6.4f, 4.05f), 0.3f, 0.4f, 0.04f, theme.Line, 2, theme.Bead, 0.1f);
            foreach (var (r, pull) in new[] { (10.1f, 0.5f), (6.35f, 0.35f) }) s.Cable(P(0f, r, 0.05f), P(Step, r, 0.05f), 0f, pull, 0.05f, theme.Line);
            return s;
        }

        static IdeaShapes Emblem(IdeaShapes s, Theme theme, Vector3 at, float size, Quaternion turn) => theme.Cold ? s.Snow(at, size, Tint.White, turn).Snow(at + turn * Vector3.up * 0.02f, size * 0.62f, Tint.IceDeep, turn) : s.Sun(at, size, Tint.Yellow, turn);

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
