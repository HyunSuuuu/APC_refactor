using System.Collections.Generic;
using APC.Data;
using APC.Site;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 새 물류센터 임시 모형 (N1-6, GDD 14.3): 기본 도형을 한 메시로 굽고 이름표를 붙여 프리팹으로 만든 뒤 `ObjectCatalog_Castle`에 올린다 (메뉴 `APC/Art/Build Center Props`).
    /// 성과 같은 도형 · 팔레트 · 재질을 쓴다. 모델이 오면 카탈로그의 프리팹만 바꾸고 여기서 그 줄을 지운다. 다시 구워도 프리팹 GUID는 그대로. 앞 = −z.
    /// </summary>
    static partial class CastleBuilder
    {
        const string PropFolder = "Assets/Prefabs/Center";
        const string CatalogPath = "Assets/Data/Castle/ObjectCatalog_Castle.asset";
        const string DatabasePath = "Assets/Data/Castle/GameDatabase_Castle.asset";
        const string LabelSource = "Assets/Prefabs/Full/Shelf_Brown_Full.prefab"; // 이름표 글꼴 · 외곽선을 가져오는 곳

        /// <summary>모형 하나: 도형 · 막는 상자(가운데 x · z, 크기) · 이름표 높이.</summary>
        readonly struct Prop
        {
            public readonly string Id;
            public readonly System.Action Shape;
            public readonly Rect Block;
            public readonly float Height, Label;
            public Prop(string id, System.Action shape, float x, float z, float w, float d, float height, float label)
                => (Id, Shape, Block, Height, Label) = (id, shape, new Rect(x - w * 0.5f, z - d * 0.5f, w, d), height, label);
        }

        static readonly Prop[] Props =
        {
            new("Storage", BearJenga, 0f, 0f, 3.4f, 3.4f, 5f, 7.6f),
            new("LandmarkWrap", WrapHall, 0f, 0f, 6.6f, 5f, 4f, 7.6f),
            new("Cafe", CafeHut, 0f, 0f, 5.4f, 5.4f, 3f, 4.2f),
            new("Playground", PlaySlide, 0f, 0f, 5.4f, 5.4f, 3f, 4.2f),
            new("Workbench", ToolBench, 0f, 0f, 3.6f, 2.4f, 1.5f, 2.8f),
            new("Crane", TowerCrane, 0f, 0f, 4.4f, 4.4f, 3f, 5.8f),
            new("WrapRack", FilmRack, 0f, 0f, 3.6f, 2.2f, 2.4f, 3.3f),
            new("Gym", GymMat, 0f, 0f, 5.4f, 5.4f, 2f, 3.6f),
            new("Counsel", CounselRoom, 0f, 0f, 5.4f, 5.4f, 2f, 3.6f),
        };

        [MenuItem("APC/Art/Build Center Props")]
        static void BuildCenterProps()
        {
            System.IO.Directory.CreateDirectory(Folder);
            System.IO.Directory.CreateDirectory(PropFolder);
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/M_Castle.mat");
            var label = AssetDatabase.LoadAssetAtPath<GameObject>(LabelSource).transform.Find("CountLabel").gameObject;
            var buildings = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath).Center.Buildings;
            var report = "";
            foreach (var prop in Props)
            {
                if (!buildings.TryGet(prop.Id, out var row)) { Debug.LogError($"[임시 모형] CenterBuilding.csv에 없음: {prop.Id}"); continue; }
                (v, n, uv, t) = (new(), new(), new(), new());
                prop.Shape();
                var mesh = Save("Center_" + prop.Id);
                var root = new GameObject("Center_" + prop.Id);
                Set(root.AddComponent<PlacedObject>(), "id", p => p.stringValue = prop.Id);
                var body = root.AddComponent<BoxCollider>();
                body.center = new Vector3(prop.Block.center.x, prop.Height * 0.5f, prop.Block.center.y);
                body.size = new Vector3(prop.Block.width, prop.Height, prop.Block.height);
                Model("Art", mesh, material, root.transform);
                var name = Object.Instantiate(label, root.transform);
                name.name = "NameLabel";
                name.transform.localPosition = new Vector3(0f, prop.Label, 0f);
                var text = name.GetComponent<TextMeshPro>();
                text.text = row.name;
                text.enabled = true;
                if (prop.Id == CenterMap.Wrap) AddWrapHall(root, name);
                PrefabUtility.SaveAsPrefabAsset(root, $"{PropFolder}/Center_{prop.Id}.prefab");
                Object.DestroyImmediate(root);
                report += $" {row.name} {mesh.vertexCount}";
            }
            BuildOffice();
            BuildLock(material);
            BuildWrapBox(material);
            BuildCatGates(material);
            UpdateCatalog(buildings);
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadAssetAtPath<ObjectCatalog>(CatalogPath));
            foreach (var prop in Props) AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadAssetAtPath<Mesh>($"{Folder}/Center_{prop.Id}.asset"));
            Debug.Log($"[임시 모형] 구움 (정점):{report}");
        }

        /// <summary>땅에 놓는 사장실 (GDD 4.6): 사장실 방 모듈을 12 × 12m 자리에 그대로 넣는다. 문은 앞(−z), 문 앞 2.5m는 비운다.</summary>
        static void BuildOffice()
        {
            const float back = 1.2f, wall = 9.3f; // 방을 뒤로 미는 거리 · 벽 바깥 너비 (m)
            var root = new GameObject("Center_Office");
            Set(root.AddComponent<PlacedObject>(), "id", p => p.stringValue = CenterMap.Office);
            var solid = root.AddComponent<BoxCollider>(); // 놓기 판정(CenterRules.Solid)만 읽는다 — 막는 것은 방 벽
            solid.enabled = false;
            solid.center = new Vector3(0f, 1.5f, back);
            solid.size = new Vector3(wall, 3f, wall);
            var room = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Modules/Module_BossRoom.prefab"), root.transform);
            room.transform.localPosition = new Vector3(0f, 0f, back);
            foreach (var desk in room.GetComponentsInChildren<PlacedObject>(true)) Object.DestroyImmediate(desk); // 가구는 방에 딸린 것 — 따로 놓이거나 골라지지 않게
            Object.DestroyImmediate(room.GetComponent<ModuleFloor>()); // 바닥은 땅의 잔디 그대로 — 방이 제 것을 깔면 무늬가 어긋난다
            foreach (var floor in new[] { "Floor", "FloorArt", "RoomFloor" }) room.transform.Find(floor).gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root, $"{PropFolder}/Center_Office.prefab");
            Object.DestroyImmediate(root);
        }

        /// <summary>잠긴 구역 자물쇠 (N2-3) — 놓는 물건이 아니라 `CenterConfig.lockModel`. 가운데를 축으로 돈다.</summary>
        static void BuildLock(Material material)
        {
            (v, n, uv, t) = (new(), new(), new(), new());
            const int arc = 9;
            for (var i = 0; i < arc; i++) // 고리
            {
                var a = Mathf.PI * i / (arc - 1);
                RBox(new Vector3(Mathf.Cos(a) * 0.4f, 0.55f + Mathf.Sin(a) * 0.4f, 0f), new Vector3(0.17f, 0.2f, 0.17f), C.StoneDark, 0.05f, Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg));
            }
            foreach (var x in new[] { -0.4f, 0.4f }) RBox(new Vector3(x, 0.4f, 0f), new Vector3(0.17f, 0.4f, 0.17f), C.StoneDark, 0.05f);
            RBox(new Vector3(0f, -0.2f, 0f), new Vector3(1.3f, 1f, 0.5f), C.Gold, 0.14f);
            foreach (var z in new[] { -0.26f, 0.26f }) // 열쇠 구멍 (앞뒤)
            {
                Disc(new Vector3(0f, -0.1f, z), 0.14f, 0.04f, C.Ink, Quaternion.identity);
                RBox(new Vector3(0f, -0.32f, z), new Vector3(0.12f, 0.32f, 0.04f), C.Ink, 0.02f);
            }
            var mesh = Save("Center_Lock");
            var root = Model("Center_Lock", mesh, material, null);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PropFolder}/Center_Lock.prefab");
            Object.DestroyImmediate(root);
            var config = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath).Center;
            Set(config, "lockModel", p => p.objectReferenceValue = prefab);
            AssetDatabase.SaveAssetIfDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(config);
        }

        /// <summary>랩핑 건물의 일하는 자리 (N5): 앞 왼쪽 = 내려놓고 묶기, 앞 오른쪽 = 완성품 가져가기. 상자는 건물 양옆에 쌓인다.</summary>
        static void AddWrapHall(GameObject root, GameObject label)
        {
            var hall = root.AddComponent<Logistics.WrapHall>();
            var bench = new GameObject("Bench").transform;
            bench.SetParent(root.transform, false);
            bench.localPosition = new Vector3(-0.4f, 0.9f, -2.6f);
            Set(hall, "bench", p => p.objectReferenceValue = bench);
            Zone<Logistics.WrapZone>("WrapZone", -3.4f, new Vector3(-1.1f, 0f, 0.3f), new Vector3(0.2f, 0f, 0.3f), new Vector3(1.4f, 0f, 0.3f));
            Zone<Logistics.WrapDoneZone>("DoneZone", 3.4f, new Vector3(-0.8f, 0f, 0.3f), new Vector3(0.8f, 0f, 0.3f));
            Set(hall, "inLabel", p => p.objectReferenceValue = Text("InLabel", -4.7f, "묶을 상자 0"));
            Set(hall, "doneLabel", p => p.objectReferenceValue = Text("DoneLabel", 4.75f, "래핑 박스 0"));

            void Zone<T>(string name, float x, params Vector3[] slots) where T : Interaction.InteractionZone
            {
                var zone = new GameObject(name).AddComponent<T>();
                zone.transform.SetParent(root.transform, false);
                zone.transform.localPosition = new Vector3(x, 0f, -4.6f);
                Set(zone, "size", p => p.vector2Value = new Vector2(4.2f, 2.2f));
                Set(zone, "hall", p => p.objectReferenceValue = hall);
                for (var i = 0; i < slots.Length; i++)
                {
                    var slot = new GameObject($"WorkSlot_{i + 1}").AddComponent<Interaction.WorkSlot>();
                    slot.transform.SetParent(zone.transform, false);
                    slot.transform.localPosition = slots[i];
                }
            }

            TextMeshPro Text(string name, float x, string text)
            {
                var go = Object.Instantiate(label, root.transform);
                go.name = name;
                go.transform.localPosition = new Vector3(x, 4.4f, -1.4f);
                go.transform.localScale = label.transform.localScale * 0.8f;
                var t = go.GetComponent<TextMeshPro>();
                t.text = text;
                return t;
            }
        }

        /// <summary>래핑 박스 (N5) — 상자 4개(이름 `bottom` = 상자 색으로 칠함)를 비닐 띠로 묶은 모양. `CenterConfig.wrapBoxModel`.</summary>
        static void BuildWrapBox(Material material)
        {
            (v, n, uv, t) = (new(), new(), new(), new());
            foreach (var x in new[] { -0.265f, 0.265f }) foreach (var z in new[] { -0.265f, 0.265f }) RBox(new Vector3(x, 0.39f, z), new Vector3(0.52f, 0.76f, 0.52f), C.WallLight, 0.05f);
            var boxes = Save("Center_WrapBox");
            (v, n, uv, t) = (new(), new(), new(), new());
            RBox(new Vector3(0f, 0.4f, 0f), new Vector3(1.12f, 0.3f, 1.12f), C.WallLight, 0.05f); // 비닐 띠
            RBox(new Vector3(0f, 0.4f, 0f), new Vector3(1.14f, 0.1f, 1.14f), C.TealLight, 0.04f);
            foreach (var turn in new[] { 0f, 90f }) RBox(new Vector3(0f, 0.4f, 0f), new Vector3(0.14f, 0.82f, 1.15f), C.TealLight, 0.04f, Quaternion.Euler(0f, turn, 0f));
            foreach (var e in new[] { -1f, 1f }) Ball(new Vector3(e * 0.15f, 0.88f, 0f), new Vector3(0.16f, 0.09f, 0.1f), C.Pink, 8); // 리본
            var film = Save("Center_WrapFilm");
            var root = new GameObject("Center_WrapBox");
            Model("Boxes_bottom", boxes, material, root.transform);
            Model("Film", film, material, root.transform);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PropFolder}/Center_WrapBox.prefab");
            Object.DestroyImmediate(root);
            var config = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath).Center;
            Set(config, "wrapBoxModel", p => p.objectReferenceValue = prefab);
            AssetDatabase.SaveAssetIfDirty(boxes);
            AssetDatabase.SaveAssetIfDirty(film);
            AssetDatabase.SaveAssetIfDirty(config);
        }

        static readonly string[] LoadGates = { "LoadBrown", "LoadBlue", "LoadPurple", "LoadGreen" };

        /// <summary>고양이 상차 게이트 (N1-6): 전체 맵 상차 게이트(`LoadDock_*_Full`)에 고양이 얼굴 · 발을 얹은 변형 프리팹.</summary>
        static void BuildCatGates(Material material)
        {
            (v, n, uv, t) = (new(), new(), new(), new());
            CatFace();
            var mesh = Save("Center_CatGate");
            foreach (var id in LoadGates)
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Full/LoadDock_{id.Substring(4)}_Full.prefab");
                var gate = (GameObject)PrefabUtility.InstantiatePrefab(source);
                var cat = Model("CatGate", mesh, material, gate.transform);
                cat.transform.localPosition = new Vector3(-1.65f, 0f, 0f); // 출구 틀의 안쪽 면
                cat.transform.localRotation = Quaternion.Euler(0f, 270f, 0f); // 앞(−z) = 땅 안쪽
                PrefabUtility.SaveAsPrefabAsset(gate, $"{PropFolder}/Center_{id}.prefab");
                Object.DestroyImmediate(gate);
            }
            AssetDatabase.SaveAssetIfDirty(mesh);
        }

        static void CatFace()
        {
            const float y = 5.35f;
            Ball(new Vector3(0f, y, 0f), new Vector3(1.35f, 1.05f, 0.5f), C.WallLight, 18);
            foreach (var e in new[] { -1f, 1f })
            {
                Tube(new Vector3(e * 0.85f, y + 0.6f, 0f), 0.48f, 0.05f, 0.95f, 8, C.Gold);
                Tube(new Vector3(e * 0.85f, y + 0.66f, -0.22f), 0.26f, 0.03f, 0.6f, 8, C.Pink);
                Ball(new Vector3(e * 0.5f, y + 0.12f, -0.43f), new Vector3(0.13f, 0.17f, 0.08f), C.Ink, 10);
                Ball(new Vector3(e * 0.82f, y - 0.2f, -0.36f), new Vector3(0.18f, 0.11f, 0.06f), C.Pink, 8);
                Ball(new Vector3(e * 0.18f, y - 0.26f, -0.46f), new Vector3(0.22f, 0.17f, 0.12f), C.Wall, 8);
                foreach (var tilt in new[] { -9f, 9f }) RBox(new Vector3(e * 1.35f, y - 0.2f + tilt * e * 0.008f, -0.32f), new Vector3(0.75f, 0.05f, 0.05f), C.Ink, 0.02f, Quaternion.Euler(0f, 0f, tilt)); // 수염
                Ball(new Vector3(e * 2.75f, 0.32f, -0.15f), new Vector3(0.42f, 0.34f, 0.55f), C.WallLight, 12); // 앞발
                foreach (var toe in new[] { -0.16f, 0f, 0.16f }) Ball(new Vector3(e * 2.75f + toe, 0.28f, -0.68f), Vector3.one * 0.08f, C.Pink, 6);
            }
            Ball(new Vector3(0f, y - 0.1f, -0.52f), new Vector3(0.12f, 0.08f, 0.07f), C.Red, 8);
        }

        // 새 물류센터에 없는 것 (GDD v0.5): 냉온 창고와 그 상자
        static readonly string[] Dropped = { "LandmarkGreen", "LandmarkCold", "ShelfWarm", "ShelfCold", "LoadWarm", "LoadCold" };

        /// <summary>카탈로그를 `CenterBuilding.csv`에 맞춘다: 없는 줄은 더하고, 이름 · 크기 · 값을 표에서 옮긴다. 표에 없는 줄(꾸미기 · 사무실 가구)은 그대로.</summary>
        static void UpdateCatalog(CenterBuildingTable buildings)
        {
            var so = new SerializedObject(AssetDatabase.LoadAssetAtPath<ObjectCatalog>(CatalogPath));
            var list = so.FindProperty("objects");
            for (var i = list.arraySize - 1; i >= 0; i--)
                if (System.Array.IndexOf(Dropped, list.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue) >= 0) list.DeleteArrayElementAtIndex(i);
            foreach (var row in buildings.Rows)
            {
                SerializedProperty item = null;
                for (var i = 0; i < list.arraySize && item == null; i++)
                    if (list.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == row.id) item = list.GetArrayElementAtIndex(i);
                if (item == null)
                {
                    list.arraySize++;
                    item = list.GetArrayElementAtIndex(list.arraySize - 1); // 앞줄 값이 복사된다 — 아래에서 모두 다시 쓴다
                    item.FindPropertyRelative("id").stringValue = row.id;
                    item.FindPropertyRelative("kind").intValue = (int)ObjectKind.Function;
                    item.FindPropertyRelative("mount").intValue = (int)WallMount.None;
                    item.FindPropertyRelative("maxPerLevel").arraySize = 0;
                    item.FindPropertyRelative("limitGroup").stringValue = "";
                    item.FindPropertyRelative("startCount").intValue = 0;
                    item.FindPropertyRelative("capacity").intValue = 0;
                    item.FindPropertyRelative("company").objectReferenceValue = null;
                    item.FindPropertyRelative("icon").objectReferenceValue = null;
                    item.FindPropertyRelative("prefab").objectReferenceValue = null; // 기찻길 · 기차는 프리팹 없이 상점 줄만 (GDD 7.8)
                    item.FindPropertyRelative("unlockLevel").intValue = 1;
                }
                var main = row.kind == CenterBuildingKind.Main;
                item.FindPropertyRelative("displayName").stringValue = row.name;
                item.FindPropertyRelative("body").vector2Value = new Vector2(row.width, row.depth);
                item.FindPropertyRelative("snap").floatValue = row.id == "Unload" ? 1f : ObjectDefinition.Cell;
                item.FindPropertyRelative("walk").intValue = (int)(main ? BodyWalk.Colliders : row.kind == CenterBuildingKind.Sub && !row.id.StartsWith("Shelf") ? BodyWalk.Block : row.kind == CenterBuildingKind.Sub ? BodyWalk.Colliders : BodyWalk.Over);
                item.FindPropertyRelative("zones").intValue = (int)ObjectZone.Empty;
                item.FindPropertyRelative("required").boolValue = row.id is CenterMap.Castle or CenterMap.Office;
                item.FindPropertyRelative("price").intValue = row.price;
                item.FindPropertyRelative("priceRate").floatValue = row.rate;
                item.FindPropertyRelative("priceGroup").stringValue = row.priceGroup;
                if (!row.id.StartsWith("Shelf") && !row.id.StartsWith("Load")) item.FindPropertyRelative("limitGroup").stringValue = "";
                item.FindPropertyRelative("maxCount").intValue = row.max > 0 ? row.max : 100;
                if (System.Array.Exists(Props, p => p.Id == row.id))
                    item.FindPropertyRelative("prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropFolder}/Center_{row.id}.prefab");
                else if (System.Array.IndexOf(LoadGates, row.id) >= 0) item.FindPropertyRelative("prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropFolder}/Center_{row.id}.prefab");
                else if (row.id == "Unload") item.FindPropertyRelative("prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Objects/UnloadDock.prefab"); // 하차 팔레트까지 한 세트 (GDD 4.5)
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ── 모형 (m, 실제 크기 — Sizes로 줄이지 않는다) ──

        /// <summary>둥근 모서리 바닥판 — 하위 건물이 차지하는 자리를 보인다.</summary>
        static void Plate(float w, float d, C color, C rim)
        {
            RBox(new Vector3(0f, 0.05f, 0f), new Vector3(w, 0.1f, d), rim, 0.05f);
            RBox(new Vector3(0f, 0.08f, 0f), new Vector3(w - 0.4f, 0.1f, d - 0.4f), color, 0.05f);
        }

        /// <summary>곰돌이 젠가: 어긋나게 쌓은 나무 블록 탑 + 꼭대기에 앉은 곰.</summary>
        static void BearJenga()
        {
            Lathe(Vector3.zero, 28, C.Stone, (2.3f, 0f), (2.3f, 0.14f), (0f, 0.16f));
            Lathe(Vector3.zero, 28, C.Pink, (2.3f, 0f), (2.42f, 0.05f), (2.3f, 0.12f));
            var tints = new[] { C.Wood, C.Stone, C.Gold, C.Wood, C.Pink, C.Wood, C.TealLight };
            const float h = 0.56f;
            for (var row = 0; row < 7; row++)
                for (var i = 0; i < 3; i++)
                {
                    if (row > 1 && i == (row * 2) % 3 && row % 2 == 0) continue; // 빼낸 자리
                    var slide = (Hash(row * 7 + i) - 0.5f) * 0.6f;
                    var q = Quaternion.Euler(0f, row % 2 * 90f + (Hash(row * 3 + i) - 0.5f) * 5f, 0f);
                    RBox(q * new Vector3(slide, 0f, (i - 1) * 1.02f) + Vector3.up * (0.16f + h * (row + 0.5f)), new Vector3(3f, h - 0.03f, 0.96f), tints[(row * 3 + i) % tints.Length], 0.09f, q);
                }
            Bear(0f, 0.16f + h * 7f, 0f, 1.25f);
        }

        /// <summary>랩핑 건물: 분홍 지붕 본관 + 옆에 큰 비닐 두루마리 + 리본 선물.</summary>
        static void WrapHall()
        {
            RBox(new Vector3(0f, 0.12f, 0f), new Vector3(7.4f, 0.24f, 6f), C.WallLight, 0.1f);
            Hall(-0.4f, 0.5f, 4.4f, 3.6f, 0.24f, 2.9f, 1.7f, C.Pink);
            foreach (var (z, c) in new[] { (-0.6f, C.TealLight), (0.7f, C.Blue), (2f, C.Pink) }) Roll(new Vector3(2.9f, 0.24f, z), 0.5f, 1.9f, c);
            Gift(-2.8f, 0.24f, -2.1f, 1.05f, C.TealLight, C.WallLight, 14f);
            Gift(2.2f, 0.24f, -2.3f, 0.8f, C.Pink, C.WallLight, -18f);
        }

        /// <summary>세워 둔 비닐 두루마리.</summary>
        static void Roll(Vector3 at, float r, float h, C film)
        {
            Tube(at, r * 0.35f, r * 0.35f, h + 0.24f, 12, C.Wood);
            Lathe(at + Vector3.up * 0.1f, 18, film, (0f, 0f), (r, 0.03f), (r, h - 0.03f), (0f, h));
        }

        static void CafeHut()
        {
            Plate(5.8f, 5.8f, C.Wall, C.Wood);
            RBox(new Vector3(-0.6f, 0.75f, 1.35f), new Vector3(3.6f, 1.3f, 1.5f), C.WallLight, 0.1f); // 계산대
            RBox(new Vector3(-0.6f, 1.45f, 1.3f), new Vector3(3.9f, 0.14f, 1.8f), C.WoodDark, 0.06f);
            foreach (var x in new[] { -2.3f, 1.1f }) Tube(new Vector3(x, 0.1f, 0.6f), 0.07f, 0.07f, 2.5f, 8, C.WoodDark);
            Awning(new Vector3(-0.6f, 2.75f, 1.5f), 4f, 1.5f);
            RBox(new Vector3(-0.6f, 1.9f, 2.05f), new Vector3(3.6f, 1.9f, 0.16f), C.TealLight, 0.06f); // 뒷벽
            Tube(new Vector3(-1.5f, 1.52f, 1.3f), 0.2f, 0.26f, 0.42f, 12, C.Red); // 컵
            RBox(new Vector3(0.2f, 1.78f, 1.35f), new Vector3(0.6f, 0.52f, 0.6f), C.Ink, 0.08f); // 커피 기계
            foreach (var (x, z) in new[] { (1.6f, -1.3f), (-1.5f, -1.6f) })
            {
                Tube(new Vector3(x, 0.1f, z), 0.08f, 0.08f, 0.72f, 8, C.WoodDark);
                Lathe(new Vector3(x, 0.8f, z), 18, C.WallLight, (0f, 0f), (0.62f, 0f), (0.62f, 0.09f), (0f, 0.1f));
                Tube(new Vector3(x, 0.9f, z), 0.1f, 0.14f, 0.2f, 10, C.Pink);
                foreach (var s in new[] { -1f, 1f }) Lathe(new Vector3(x + s * 0.95f, 0.1f, z), 12, C.Red, (0.2f, 0f), (0.26f, 0.42f), (0f, 0.46f));
            }
        }

        static void PlaySlide()
        {
            Plate(5.8f, 5.8f, C.TealLight, C.Teal);
            foreach (var x in new[] { -2.2f, -0.8f }) foreach (var z in new[] { 0.6f, 2f }) Tube(new Vector3(x, 0.1f, z), 0.1f, 0.1f, 2.7f, 8, C.Red);
            RBox(new Vector3(-1.5f, 1.65f, 1.3f), new Vector3(1.7f, 0.16f, 1.7f), C.Gold, 0.06f);
            Dome(new Vector3(-1.5f, 2.7f, 1.3f), 0.95f, 0.9f, C.Blue, 14);
            var slope = Quaternion.Euler(0f, 0f, -33f); // 미끄럼틀
            RBox(new Vector3(0.72f, 0.95f, 1.3f), new Vector3(3.1f, 0.12f, 1f), C.Pink, 0.05f, slope);
            foreach (var s in new[] { -1f, 1f }) RBox(new Vector3(0.72f, 1.08f, 1.3f + s * 0.52f), new Vector3(3.1f, 0.34f, 0.12f), C.Red, 0.05f, slope);
            for (var i = 0; i < 5; i++) RBox(new Vector3(-1.5f, 0.3f + i * 0.3f, 0.42f), new Vector3(1f, 0.09f, 0.12f), C.WallLight, 0.04f); // 사다리
            foreach (var x in new[] { -2.2f, 1.2f }) foreach (var s in new[] { -1f, 1f }) // 그네 다리
                RBox(new Vector3(x, 0.95f, -1.5f + s * 0.42f), new Vector3(0.13f, 1.95f, 0.13f), C.Teal, 0.05f, Quaternion.Euler(-s * 24f, 0f, 0f));
            RBox(new Vector3(-0.5f, 1.82f, -1.5f), new Vector3(3.7f, 0.13f, 0.13f), C.TealDark, 0.05f);
            foreach (var x in new[] { -1.3f, 0.3f })
            {
                RBox(new Vector3(x, 0.6f, -1.5f), new Vector3(0.7f, 0.09f, 0.34f), C.Gold, 0.04f);
                foreach (var s in new[] { -1f, 1f }) Box(new Vector3(x + s * 0.3f, 1.2f, -1.5f), new Vector3(0.035f, 1.2f, 0.035f), C.Ink, Quaternion.identity);
            }
            Ball(new Vector3(2f, 0.5f, -1.3f), Vector3.one * 0.4f, C.Red, 14);
            Rings(2.1f, 0.12f, -0.1f, 0.45f);
        }

        static void ToolBench()
        {
            Plate(3.8f, 2.8f, C.Stone, C.StoneDark);
            RBox(new Vector3(0f, 0.95f, 0.1f), new Vector3(3.3f, 0.18f, 1.3f), C.Wood, 0.06f);
            foreach (var x in new[] { -1.45f, 1.45f }) foreach (var z in new[] { -0.4f, 0.6f }) RBox(new Vector3(x, 0.5f, z), new Vector3(0.18f, 0.85f, 0.18f), C.WoodDark, 0.04f);
            RBox(new Vector3(0.9f, 0.55f, 0.1f), new Vector3(0.95f, 0.65f, 1.05f), C.Red, 0.06f); // 공구함
            RBox(new Vector3(0.9f, 0.62f, -0.44f), new Vector3(0.5f, 0.08f, 0.08f), C.Gold, 0.03f);
            RBox(new Vector3(0f, 1.7f, 0.72f), new Vector3(3.3f, 1.3f, 0.1f), C.TealLight, 0.04f); // 공구판
            RBox(new Vector3(-0.9f, 1.75f, 0.62f), new Vector3(0.1f, 0.75f, 0.08f), C.WoodDark, 0.03f); // 망치
            RBox(new Vector3(-0.9f, 2.08f, 0.6f), new Vector3(0.5f, 0.2f, 0.16f), C.StoneDark, 0.05f);
            RBox(new Vector3(0.1f, 1.75f, 0.62f), new Vector3(0.12f, 0.8f, 0.08f), C.StoneDark, 0.03f, Quaternion.Euler(0f, 0f, 30f)); // 스패너
            Disc(new Vector3(1f, 1.8f, 0.62f), 0.3f, 0.06f, C.Gold, Quaternion.identity); // 톱니
            RBox(new Vector3(-1f, 1.2f, 0f), new Vector3(0.5f, 0.35f, 0.4f), C.Blue, 0.06f); // 바이스
            Ball(new Vector3(0f, 1.16f, -0.1f), Vector3.one * 0.13f, C.Gold, 8);
        }

        static void TowerCrane()
        {
            Plate(4.8f, 4.8f, C.Stone, C.Gold);
            RBox(new Vector3(-1f, 0.45f, 0.8f), new Vector3(1.7f, 0.7f, 1.7f), C.StoneDark, 0.1f);
            for (var i = 0; i < 8; i++) RBox(new Vector3(-1f, 0.95f + i * 0.45f, 0.8f), new Vector3(0.62f, 0.4f, 0.62f), i % 2 == 0 ? C.Gold : C.Ink, 0.05f); // 줄무늬 기둥
            RBox(new Vector3(-1f, 4.6f, 0.8f), new Vector3(1f, 0.8f, 1f), C.Red, 0.12f); // 운전석
            RBox(new Vector3(-1f, 4.7f, 0.3f), new Vector3(0.7f, 0.4f, 0.1f), C.TealLight, 0.04f);
            var q = Quaternion.Euler(0f, 38f, 0f);
            RBox(new Vector3(-1f, 5.15f, 0.8f) + q * new Vector3(1.2f, 0f, 0f), new Vector3(4.6f, 0.26f, 0.32f), C.Gold, 0.06f, q); // 팔
            RBox(new Vector3(-1f, 5.05f, 0.8f) + q * new Vector3(-1.3f, 0f, 0f), new Vector3(0.7f, 0.6f, 0.7f), C.StoneDark, 0.08f, q); // 추
            var hook = new Vector3(-1f, 0f, 0.8f) + q * new Vector3(3.1f, 0f, 0f);
            Box(hook + Vector3.up * 3.7f, new Vector3(0.05f, 2.8f, 0.05f), C.Ink, Quaternion.identity);
            RBox(hook + Vector3.up * 1.75f, Vector3.one * 1.15f, C.Wood, 0.1f, q); // 매단 상자
            RBox(hook + Vector3.up * 1.75f, new Vector3(1.19f, 0.2f, 1.19f), C.Gold, 0.04f, q);
        }

        static void FilmRack()
        {
            Plate(3.8f, 2.8f, C.WallLight, C.Pink);
            foreach (var x in new[] { -1.65f, 1.65f }) RBox(new Vector3(x, 1.25f, 0.1f), new Vector3(0.16f, 2.3f, 1.5f), C.WoodDark, 0.05f);
            foreach (var y in new[] { 0.35f, 1.2f, 2.05f }) RBox(new Vector3(0f, y, 0.1f), new Vector3(3.3f, 0.12f, 1.5f), C.Wood, 0.04f);
            var films = new[] { C.Pink, C.TealLight, C.Blue, C.WallLight, C.Pink, C.Gold, C.TealLight, C.Red };
            for (var i = 0; i < 8; i++) // 눕힌 두루마리 (앞을 보고)
            {
                var at = new Vector3(-1.2f + i % 4 * 0.8f, i / 4 * 0.85f + 0.76f, 0.1f);
                Disc(at + Vector3.forward * 0.6f, 0.34f, 1.25f, films[i], Quaternion.identity);
                Disc(at + Vector3.back * 0.64f, 0.12f, 0.05f, C.Wood, Quaternion.identity);
            }
            Gift(-0.9f, 2.1f, 0.1f, 0.5f, C.Pink, C.Red, 10f);
            Gift(0.7f, 2.1f, 0.1f, 0.42f, C.TealLight, C.WallLight, -14f);
        }

        static void GymMat()
        {
            Plate(5.8f, 5.8f, C.Blue, C.Ink);
            foreach (var x in new[] { -1.5f, 1.5f }) RBox(new Vector3(x, 1.05f, 1.5f), new Vector3(0.18f, 1.9f, 0.18f), C.StoneDark, 0.05f); // 역기 거치대
            Barbell(new Vector3(0f, 1.9f, 1.4f), 3.9f, 0.55f, C.Red);
            Barbell(new Vector3(0f, 0.42f, 2.1f), 3.4f, 0.34f, C.Gold);
            RBox(new Vector3(0f, 0.55f, 0.4f), new Vector3(0.8f, 0.24f, 2.3f), C.Red, 0.1f); // 벤치
            foreach (var z in new[] { -0.4f, 1.2f }) RBox(new Vector3(0f, 0.28f, z), new Vector3(0.5f, 0.4f, 0.16f), C.StoneDark, 0.04f);
            RBox(new Vector3(-1.7f, 0.35f, -1.6f), new Vector3(1.4f, 0.3f, 2f), C.Ink, 0.08f); // 러닝머신
            RBox(new Vector3(-1.7f, 1f, -0.75f), new Vector3(1.4f, 1.3f, 0.12f), C.StoneDark, 0.05f, Quaternion.Euler(12f, 0f, 0f));
            RBox(new Vector3(-1.7f, 1.55f, -0.75f), new Vector3(1.1f, 0.4f, 0.16f), C.TealLight, 0.05f, Quaternion.Euler(12f, 0f, 0f));
            foreach (var (x, z, c) in new[] { (1.1f, -1.4f, C.Gold), (1.9f, -1.9f, C.Teal), (2f, -0.9f, C.Pink) }) // 아령
            {
                foreach (var s in new[] { -1f, 1f }) Ball(new Vector3(x + s * 0.24f, 0.32f, z), Vector3.one * 0.19f, c, 8);
                RBox(new Vector3(x, 0.32f, z), new Vector3(0.4f, 0.09f, 0.09f), C.Ink, 0.03f);
            }
        }

        static void Barbell(Vector3 at, float w, float r, C plate)
        {
            RBox(at, new Vector3(w, 0.09f, 0.09f), C.StoneDark, 0.04f);
            foreach (var s in new[] { -1f, 1f })
            {
                Disc(at + new Vector3(s * w * 0.42f + 0.1f, 0f, 0f), r, 0.2f, plate, Quaternion.Euler(0f, 90f, 0f));
                Disc(at + new Vector3(s * w * 0.42f - 0.1f, 0f, 0f), r, 0.01f, plate, Quaternion.Euler(0f, 270f, 0f)); // 안쪽 면
            }
        }

        static void CounselRoom()
        {
            Plate(5.8f, 5.8f, C.Wall, C.Teal);
            Lathe(new Vector3(0f, 0.13f, -0.2f), 28, C.Pink, (0f, 0.02f), (2.1f, 0.02f), (2.2f, 0f)); // 깔개
            Sofa(new Vector3(-1.55f, 0.1f, -0.2f), 90f, C.Teal);
            Sofa(new Vector3(1.55f, 0.1f, -0.2f), 270f, C.Red);
            Tube(new Vector3(0f, 0.1f, -0.2f), 0.09f, 0.09f, 0.55f, 8, C.WoodDark);
            Lathe(new Vector3(0f, 0.62f, -0.2f), 20, C.WallLight, (0f, 0f), (0.6f, 0f), (0.6f, 0.1f), (0f, 0.11f));
            Tube(new Vector3(0.15f, 0.72f, -0.1f), 0.1f, 0.13f, 0.18f, 10, C.Gold);
            RBox(new Vector3(0f, 1.35f, 2.3f), new Vector3(4.6f, 2.4f, 0.18f), C.TealLight, 0.08f); // 뒷벽
            RBox(new Vector3(0f, 1.75f, 2.16f), new Vector3(1.9f, 1.1f, 0.16f), C.WallLight, 0.3f); // 말풍선
            for (var i = -1; i <= 1; i++) Ball(new Vector3(i * 0.48f, 1.75f, 2.06f), Vector3.one * 0.13f, C.Red, 8);
            Bear(-1.9f, 0.1f, 1.5f, 0.5f);
        }

        static void Sofa(Vector3 at, float yaw, C color)
        {
            var q = Quaternion.Euler(0f, yaw, 0f); // yaw 0 = −z를 봄
            RBox(at + Vector3.up * 0.35f, new Vector3(1.5f, 0.45f, 1.3f), color, 0.14f, q);
            RBox(at + q * new Vector3(0f, 0.85f, 0.55f), new Vector3(1.5f, 1f, 0.36f), color, 0.16f, q);
            foreach (var s in new[] { -1f, 1f }) RBox(at + q * new Vector3(s * 0.78f, 0.6f, 0f), new Vector3(0.32f, 0.55f, 1.3f), color, 0.14f, q);
            RBox(at + q * new Vector3(0f, 0.62f, -0.08f), new Vector3(1.15f, 0.16f, 0.95f), C.WallLight, 0.07f, q);
        }
    }
}
