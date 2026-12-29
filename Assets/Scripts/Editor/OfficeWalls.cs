using APC.Data;
using System.Collections.Generic;
using APC.Site;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 사무실 방 3곳 벽 다시 세우기 (M36-2 D2, 2026-12-02). 메뉴 `APC/Setup/Office Walls (벽 비교)`.
    /// 세 방(사장실 OPS · 사무실 DEV · 인사 담당실 HR) 모두 P4 Wall + Wall_curve (옛 Wall_L은 2026-12-11까지).
    /// 프리팹 자식 `Walls`를 비우고 다시 만든다: 모서리 4개(회전 0 = +x+z), 변은 직선 조각 하나를 길이만큼 늘임, 앞(−z) 가운데 `Wall_door`, 문 위 · 바닥 방 이름.
    /// 조각 크기는 fbx에서 잰다 — 바깥 면이 칸 경계(±CellSize/2)에 닿게. 막기는 조각 메시와 따로, 변 · 모서리마다 높이 BlockHeight 상자
    /// (낮은 Wall은 CharacterController가 계단처럼 넘고 길찾기 높이 띠에도 안 걸렸다).
    /// 열린 씬의 세 방은 문이 동쪽(회전 270)을 보게 돌린다 — 세 방이 한 열로 서 있어 기본 0이면 문이 다음 방 · 잠긴 칸을 봄. 씬은 직접 저장.
    /// **바뀜** (2026-12-10 · 12-11 사용자): 세 방 모두 P4 벽 · 바닥(Assets/Prefabs/P4, 재질 M_P4Wall · M_P4). 벽 바깥 면 4.65m(타일 경계 안쪽), 방 안 Floor_inside · 벽 밑 줄 Floor_half · Floor_half_curve(12-11) · 방 밖 띠 Floor_store.
    /// 방 벽(`OfficeWall_`, M_Prop)은 SiteWalls가 카메라 → 플레이어 선분에 걸린 변만 컷아웃한다 (M41-3). 낮은 세트(2026-12-07)는 M41-3에서 삭제.
    /// </summary>
    static class OfficeWalls
    {
        const string ModelRoot = "Assets/Art/Model/Prop_1/";
        const float FloorY = -0.04f; // 벽 밑면 = 바닥 타일 윗면(ModuleFloorEditor.ArtY −0.02)보다 조금 아래 — 밑면이 바닥과 겹쳐 깜빡이지 않게 (2026-12-02)
        const float BlockHeight = 3f;
        const float RoomYaw = 270f; // SiteLayout 사무실 3방 rotation과 같게
        const float OuterWallHalfDepth = 0.35f; // 바깥 벽 wall_outside_S · L 두께 0.7의 반 — 칸 경계 중심 (MCP 측정 2026-12-02)

        const float CapSink = 0.1f; // 늘림 조각이 바깥 벽 속으로 들어가는 길이 (2026-12-02, 벽 두께 0.7 안)
        const float RoomSize = 10f; // 방 바깥 면 한 변 (m) — 칸(12m)에서 사방 1m 안쪽 (M42-6, 2026-12-08 사용자 — 11m에서 10m로 바뀜). 바깥 벽 쪽은 cap이 칸 경계 바깥 벽까지 잇는다

        const string MeshFolder = "Assets/Art/Model/OfficeWalls";
        // 조각을 변 · 모서리별로 묶어 메시 하나로 합친다 (조각마다 컷아웃이 따로 놀아 부자연스러웠음, 2026-12-02 사용자). 이름 끝 = 로컬 방향 (N=+z, E=+x, S=−z 문 쪽, W=−x)
        static readonly Dictionary<string, List<GameObject>> groups = new();

        static readonly (string prefab, string label, string straight, string curve, bool p4)[] Rooms =
        {
            // p4 = P4 벽 · 바닥 (2026-12-10 사장실, 2026-12-11 사무실 · 인사 담당실도 — 사장실과 같은 배치: 벽 밑면이 바깥 둘째 줄 타일 안, 안쪽 8 × 8)
            ("Assets/Prefabs/Modules/Module_BossRoom.prefab", "사장실", "Wall", "Wall_curve", true),
            ("Assets/Prefabs/Modules/Module_Office.prefab", "사무실", "Wall", "Wall_curve", true),
            ("Assets/Prefabs/Modules/Module_HrRoom.prefab", "인사 담당실", "Wall", "Wall_curve", true),
            ("Assets/Prefabs/Modules/Module_Rest.prefab", "휴게실", "Wall", "Wall_curve", true), // 2026-12-11 사용자: 휴게실도 사무실 벽 규칙
            // 3 × 1 사무실 (M52-2, 2026-12-15 사용자): 사장 | 사무 | 인사 담당실, 사이 벽 없음 · 바깥 둘레 하나 · 문은 가운데(사무실) 아래 하나. 이름 판은 방마다 (| 구분)
            ("Assets/Prefabs/Modules/Module_OfficeSuite.prefab", "사장실|사무실|인사 담당실", "Wall", "Wall_curve", true),
        };

        // P4 (2026-12-10 사용자): 벽은 바깥 면이 방 경계(±5m)에서 P4Inset 안쪽 — fbx 피벗이 타일 경계, 몸체가 0.35 안. 팔레트는 background_pallet
        const string P4Root = "Assets/Prefabs/P4/";
        const string P4MeshName = "P4Room"; // P4 세 방은 크기 · 모델이 같아 합친 메시 한 벌을 같이 쓴다 (2026-12-11 사용자 — 방마다 따로 굽던 것)
        const float P4Inset = 0.35f;
        const float P4FaceU = 0.17f; // P4 벽 면 팔레트 u (문틀 0.05)
        static float faceU = 0.05f; // 그라데이션을 넣을 벽 면 팔레트 u — 옛 벽 u ≈ 0.05

        [MenuItem("APC/Setup/Office Walls (벽 비교)")]
        static void Build()
        {
            foreach (var room in Rooms) BuildPrefab(room.prefab);
            AssetDatabase.SaveAssets(); // 다시 합친 메시 에셋(SetDirty)을 디스크에
            TurnSceneRooms();
        }

        /// <summary>방 하나만 다시 세운다 (MCP에서 사장실만 돌릴 때 — 다른 방 메시 에셋을 다시 만들지 않게).</summary>
        static void BuildPrefab(string prefab)
        {
            var room = System.Array.Find(Rooms, r => r.prefab == prefab);
            var cellSize = BuildKit.Database.Site.CellSize;
            var margin = cellSize * 0.5f - Mathf.Min(RoomSize * 0.5f, cellSize * 0.5f); // 칸 경계 ~ 방 바깥 면 (1m 띠)
            var material = room.p4 ? P4Material(WallMaterialPath, "M_P4Wall") : WallMaterial();
            var floorMaterial = room.p4 ? P4Material("Assets/Art/Materials/M_Prop.mat", "M_P4") : AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Prop.mat");
            var door = room.p4 ? Load(P4Root, "Wall_door") : Load("Wall_door");
            faceU = room.p4 ? P4FaceU : 0.05f;
            {
                var root = PrefabUtility.LoadPrefabContents(room.prefab);
                try
                {
                    // 여러 칸 모듈(M52-2)은 칸 수만큼 긴 직사각형 방. x = 가로, y = 세로(z)
                    var size = root.GetComponent<SiteModule>().Size;
                    var cellHalf = new Vector2(size.x, size.y) * (cellSize * 0.5f);
                    var half = cellHalf - Vector2.one * margin;
                    var meshName = size != Vector2Int.one ? root.name : room.p4 ? P4MeshName : root.name; // 1칸 P4 방은 메시 한 벌을 같이 씀
                    var walls = root.transform.Find("Walls");
                    if (walls == null)
                    {
                        walls = new GameObject("Walls").transform;
                        walls.SetParent(root.transform, false);
                    }
                    for (var i = walls.childCount - 1; i >= 0; i--) Object.DestroyImmediate(walls.GetChild(i).gameObject);
                    groups.Clear();
                    var model = room.p4 ? P4Root : ModelRoot;
                    BuildRoom(walls, Load(model, room.straight), Load(model, room.curve), door, material, half - Vector2.one * (room.p4 ? P4Inset : 0f), cellHalf, room.label, room.p4 ? 180f : 0f);
                    // 이름이 wall_로 시작하면 WallCutout 스캔이 컷아웃 재질로 바꾼다 — 방 벽은 SiteWalls가 걸린 변만 뚫는다 (WallCutout.Force, M41-3)
                    Merge(walls, meshName, "OfficeWall_", material);
                    groups.Clear();
                    foreach (Transform child in walls)
                        if (child.name.Contains("cap_")) child.gameObject.SetActive(false);
                    BuildRoomFloor(root.transform, half, size, meshName, floorMaterial);
                    PrefabUtility.SaveAsPrefabAsset(root, room.prefab);
                    Debug.Log($"[OfficeWalls] {room.label} ← {room.straight} · {room.curve}: {walls.childCount}개");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        /// <summary>열린 씬에 놓인 세 방을 RoomYaw로 (Undo 가능, 씬 저장은 사람이).</summary>
        static void TurnSceneRooms()
        {
            foreach (var module in Object.FindObjectsByType<SiteModule>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var source = PrefabUtility.GetCorrespondingObjectFromSource(module.gameObject);
                var path = source != null ? AssetDatabase.GetAssetPath(source) : null;
                if (System.Array.FindIndex(Rooms, r => r.prefab == path) < 0 || module.Size != Vector2Int.one) continue; // 3 × 1 사무실은 문이 아래(회전 0)
                Undo.RecordObject(module.transform, "Office Walls");
                module.transform.rotation = Quaternion.Euler(0f, RoomYaw, 0f);
                EditorSceneManager.MarkSceneDirty(module.gameObject.scene);
                Debug.Log($"[OfficeWalls] 씬 {module.name} 회전 {RoomYaw}");
            }
        }

        static readonly string[] Corners = { "corner_NE", "corner_SE", "corner_SW", "corner_NW" }; // 회전 0 / 90 / 180 / 270

        /// <summary>
        /// 방 바닥 한 층 (2026-12-11 사용자 — 옛 구역 바닥 · 반쪽 타일 묶음을 켜고 끄다 꼬여 다른 바닥이 보였다). 방은 바깥 벽에 안 붙음 · 한 변 · 구석(두 변)뿐이라
        /// 벽이 옮겨 가는 방향(축마다 −1 · 0 · +1 m, SiteWalls.ShowOfficeWalls) 9가지마다 칸(1m) 144개를 한 장씩 깐 메시를 구워 `RoomFloor`가 메시만 바꾼다.
        /// 칸마다: 방 안 = Floor_inside, 벽 밑 줄 = Floor_half(어두운 반 = 바깥), 둥근 모서리 밑 = Floor_half_curve(+ 틈 가림 Floor_half 밑에), 나머지 = Floor_store.
        /// 바깥 벽 쪽은 벽이 없어 방 안이 칸 끝까지 · 옆 변 벽 밑 줄도 끝까지 Floor_half (바닥 규칙 4). 옛 `FloorArt`(12 × 12)는 끈다 — ModuleFloor가 안 합침.
        /// </summary>
        static void BuildRoomFloor(Transform root, Vector2 half, Vector2Int size, string meshName, Material material)
        {
            var art = root.Find("FloorArt");
            var top = art != null ? art.localPosition.y : 0f; // 타일 윗면 = FloorArt 로컬 0 (BuildP4Floors와 같음)
            if (art != null) art.gameObject.SetActive(false);
            var old = root.Find(FloorName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var inside = Load(P4Root, "Floor_inside");
            var edge = Load(P4Root, "Floor_half");
            var curve = Load(P4Root, "Floor_half_curve");
            var store = Load(P4Root, "Floor_store");
            var cellsX = Mathf.RoundToInt(BuildKit.Database.Site.CellSize * size.x);
            var cellsZ = Mathf.RoundToInt(BuildKit.Database.Site.CellSize * size.y);
            var meshes = new Mesh[9];
            var temp = new GameObject("RoomFloorTemp").transform;
            temp.SetParent(root, false);
            for (var sz = -1; sz <= 1; sz++)
                for (var sx = -1; sx <= 1; sx++)
                {
                    var combine = new List<CombineInstance>();
                    for (var z = 0; z < cellsZ; z++)
                        for (var x = 0; x < cellsX; x++)
                        {
                            var cx = x - cellsX * 0.5f + 0.5f;
                            var cz = z - cellsZ * 0.5f + 0.5f;
                            var ax = Axis(cx, sx, half.x);
                            var az = Axis(cz, sz, half.y);
                            if (ax == 2 && az == 2) Lay(inside, 0f, 0f);
                            else if (ax != 2 && ax != 0 && az != 2 && az != 0)
                            {
                                var yaw = ax > 0 ? (az > 0 ? 0f : 90f) : (az < 0 ? 180f : 270f); // 회전 0 = 어두운 쪽 +x · +z
                                Lay(curve, yaw, 0f);
                                Lay(edge, yaw, -0.005f); // Floor_half_curve 한 변 가까이 실 같은 틈(fbx) — 같은 방향 반쪽 타일을 밑에 깔아 같은 색이 비치게
                            }
                            else if (ax != 2 && ax != 0 && az == 2) Lay(edge, ax > 0 ? 90f : 270f, 0f); // 회전 0 = 어두운 반 +z
                            else if (az != 2 && az != 0 && ax == 2) Lay(edge, az > 0 ? 0f : 180f, 0f);
                            else Lay(store, 0f, 0f);

                            void Lay(GameObject prefab, float yaw, float lift)
                            {
                                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, temp);
                                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
                                var b = MeshBounds(go.GetComponentInChildren<Renderer>());
                                var pivot = go.transform.position; // 피벗 = 타일 가운데 (Floor_half_curve는 폭 1.03m라 상자 가운데가 아님)
                                go.transform.position += root.TransformPoint(new Vector3(cx, top + lift, cz)) - new Vector3(pivot.x, b.max.y, pivot.z);
                                foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
                                    for (var sub = 0; sub < filter.sharedMesh.subMeshCount; sub++)
                                        combine.Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = sub, transform = root.worldToLocalMatrix * filter.transform.localToWorldMatrix });
                            }
                        }
                    var mesh = meshes[(sx + 1) + (sz + 1) * 3] = SaveMesh($"{meshName}_RoomFloor_{"W0E"[sx + 1]}{"S0N"[sz + 1]}", combine);
                    mesh.uv2 = null; // 벽 그라데이션 값(uv1)이 빈 uv2 자리로 읽혀 바닥 전체가 내부 구분선 색이 된다 (2026-12-21)
                    for (var i = temp.childCount - 1; i >= 0; i--) Object.DestroyImmediate(temp.GetChild(i).gameObject);
                }
            Object.DestroyImmediate(temp.gameObject);

            var floor = new GameObject(FloorName, typeof(MeshFilter), typeof(MeshRenderer), typeof(RoomFloor));
            floor.transform.SetParent(root, false);
            floor.GetComponent<MeshFilter>().sharedMesh = meshes[4];
            var renderer = floor.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var so = new SerializedObject(floor.GetComponent<RoomFloor>());
            var list = so.FindProperty("meshes");
            list.arraySize = 9;
            for (var i = 0; i < 9; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = meshes[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        const string FloorName = "RoomFloor";

        /// <summary>칸 가운데 v가 축에서 어디인가: 0 = 방 밖, ±1 = 벽 밑 줄(부호 = 쪽), 2 = 방 안. shift 쪽은 벽이 바깥 벽으로 바뀌어 방 안이 칸 끝까지.</summary>
        static int Axis(float v, int shift, float half)
        {
            var lo = -half + 0.5f + shift; // −쪽 벽 밑 줄 칸 가운데 (옮긴 뒤). shift < 0이면 −쪽이 바깥 벽이라 방 벽 없음
            var hi = half - 0.5f + shift;
            if (shift >= 0 && Mathf.Abs(v - lo) < 0.01f) return -1;
            if (shift <= 0 && Mathf.Abs(v - hi) < 0.01f) return 1;
            return (shift < 0 || v > lo) && (shift > 0 || v < hi) ? 2 : 0;
        }

        /// <summary>
        /// 부지 모듈 바닥을 P4로 (2026-12-11 사용자): 모든 모듈 `FloorArt` 타일 → `Floor_store`. 배경(`Background/`) · 벽 있는 방(`Rooms` — 사무실 3곳 · 휴게실, 방 안 Floor_inside는 Office Walls 메뉴가 깜)은 뺀다.
        /// 타일 윗면을 FloorArt 로컬 0(옛 타일 가장 많은 윗면)에 맞춘다(옛 0.3m · P4 0.2m 두께). shortcut: `ModuleFloor` 칠하기 데이터는 옛 타일 그대로라 그 모듈에서 [다시 깔기]하면 옛 타일로 돌아간다 — 그때 이 메뉴를 다시 돌린다.
        /// </summary>
        [MenuItem("APC/Setup/P4 Floors (모듈 바닥 P4)")]
        static void BuildP4Floors()
        {
            var material = P4Material("Assets/Art/Materials/M_Prop.mat", "M_P4");
            var store = Load(P4Root, "Floor_store");
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Modules" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/Background/") || path.Contains("/Test/") || System.Array.FindIndex(Rooms, r => r.prefab == path) >= 0) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var art = root.transform.Find("FloorArt");
                    if (art == null) continue;
                    var tile = store;
                    var olds = new List<Transform>();
                    foreach (Transform t in art) olds.Add(t);
                    foreach (var old in olds)
                    {
                        var r = old.GetComponentInChildren<Renderer>(true);
                        if (r == null) continue;
                        var b = MeshBounds(r);
                        var go = PlaceTile(art, tile, 0f, b, material);
                        go.transform.position += Vector3.up * (art.position.y - MeshBounds(go.GetComponentInChildren<Renderer>()).max.y); // 윗면 = FloorArt 로컬 0 (가장 많은 옛 타일 윗면, ModuleFloorEditor.LevelMostCommonTop)
                        go.name = old.name;
                        go.transform.SetSiblingIndex(old.GetSiblingIndex());
                        Object.DestroyImmediate(old.gameObject);
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    Debug.Log($"[OfficeWalls] {path} 바닥 {olds.Count}칸 ← {tile.name}");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        /// <summary>타일을 parent 아래 놓고 경계 상자를 target(월드)에 맞춘다 — 가운데 xz · 밑면 y. fbx마다 피벗이 달라 경계로 맞춘다.</summary>
        static GameObject PlaceTile(Transform parent, GameObject prefab, float yaw, Bounds target, Material material)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            var t = go.transform;
            t.rotation = parent.rotation * Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
            var b = MeshBounds(go.GetComponentInChildren<Renderer>());
            t.position += new Vector3(target.center.x - b.center.x, target.min.y - b.min.y, target.center.z - b.center.z);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
            return go;
        }

        /// <summary>P4 재질 = 원본(M_Prop · M_OfficeWall) 복사 + 팔레트만 background_pallet. 없으면 만든다.</summary>
        static Material P4Material(string source, string name)
        {
            var path = $"Assets/Art/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>(source)) { name = name };
            // 그라데이션 끔 — 팔레트 u < 0.2 면을 베이지로 덮는데 P4 벽 면 u가 0.17이라 P4 색이 통째로 사라졌다 (2026-12-11 사용자 '색이 의도대로 안 나옴')
            material.SetFloat("_WallGradient", 0f);
            material.DisableKeyword("_WALL_GRADIENT");
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(P4Root + "background_pallet.png");
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void Add(string group, GameObject piece)
        {
            if (!groups.TryGetValue(group, out var list)) groups[group] = list = new List<GameObject>();
            list.Add(piece);
        }

        /// <summary>묶음마다 조각 메시를 walls 로컬로 합쳐 `{MeshFolder}/{meshName}_{묶음}.asset`에 저장하고, 조각은 지운다. 모서리는 MeshCollider도.</summary>
        /// <summary>
        /// 조각을 합쳐 `{MeshFolder}/{name}.asset`에 저장. 있으면 그 메시에 다시 합쳐 GUID 유지 — 같은 메시를 쓰는 다른 방 프리팹 참조가 안 끊기게 (P4 방들이 한 벌, 2026-12-11).
        /// CopySerialized로 덮으면 GPU 쪽 메시가 안 바뀌어 에디터 · Play가 옛 모양을 그렸다 (2026-12-11) — Mesh API로 다시 쓴다.
        /// </summary>
        static Mesh SaveMesh(string name, List<CombineInstance> combine)
        {
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/Art/Model", "OfficeWalls");
            var path = $"{MeshFolder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var mesh = existing != null ? existing : new Mesh { name = name };
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.CombineMeshes(combine.ToArray(), true, true);
            mesh.RecalculateBounds();
            AddGradientHeights(mesh);
            APC.Visuals.SmoothNormals.Bake(mesh); // CombineMeshes는 uv3를 조각 회전에 맞춰 안 돌린다 — 합친 뒤 다시 (외곽선, 2026-12-11)
            if (existing != null) EditorUtility.SetDirty(mesh);
            else AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static void Merge(Transform walls, string meshName, string prefix, Material material)
        {
            foreach (var (group, pieces) in groups)
            {
                var combine = new List<CombineInstance>();
                foreach (var piece in pieces)
                    foreach (var filter in piece.GetComponentsInChildren<MeshFilter>())
                        for (var sub = 0; sub < filter.sharedMesh.subMeshCount; sub++)
                            combine.Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = sub, transform = walls.worldToLocalMatrix * filter.transform.localToWorldMatrix });
                var mesh = SaveMesh($"{meshName}_{group}", combine);

                var go = new GameObject(prefix + group, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(walls, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
                if (group.StartsWith("corner_"))
                {
                    // 곡선 벽 두께 그대로 막기. 위로 BlockHeight까지 늘림 — 낮은 Wall은 CharacterController가 계단처럼 넘는다
                    var block = new GameObject("CornerCollider_" + group, typeof(MeshCollider));
                    block.transform.SetParent(walls, false);
                    // 바닥(FloorY) 기준으로 늘린다 — 원점 기준이면 낮은 Wall(max.y −0.1)은 30배 돼 땅속(−12 ~ −3)으로 갔다 (2026-12-02 사용자)
                    var s = BlockHeight / Mathf.Max(0.05f, mesh.bounds.max.y - FloorY);
                    block.transform.localScale = new Vector3(1f, s, 1f);
                    block.transform.localPosition = new Vector3(0f, FloorY * (1f - s), 0f);
                    block.GetComponent<MeshCollider>().sharedMesh = mesh;
                }
                foreach (var piece in pieces) Object.DestroyImmediate(piece);
            }
            AssetDatabase.SaveAssets();
        }

        const string WallMaterialPath = "Assets/Art/Materials/M_OfficeWall.mat";
        // 벽 면 높이를 바깥 벽(wall_outside_L 면 0 ~ 7.39m)과 같은 비율로 늘린다 — 같은 전역 그라데이션(SiteWalls, 0 ~ 6.8m)으로 위아래 색이 같게 (2026-12-07 사용자) `임시`
        const float OuterFaceTop = 7.39f;
        const float FaceUvMax = 0.1f; // 벽 면 칸 너비 — u가 faceU ± 0.05 안인 면만 그라데이션 (옛 벽 면 u ≈ 0.05 · 문틀 0.17, P4는 반대)

        /// <summary>사무실 방 벽 재질 = M_Prop 복사본 + `_WALL_GRADIENT` (바깥 벽 M_Wall과 같은 안쪽 면 그라데이션, 2026-12-07 사용자). 없으면 만든다.</summary>
        static Material WallMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(WallMaterialPath);
            if (material != null) return material;
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Prop.mat")) { name = "M_OfficeWall" };
            material.SetFloat("_WallGradient", 1f);
            material.EnableKeyword("_WALL_GRADIENT");
            AssetDatabase.CreateAsset(material, WallMaterialPath);
            return material;
        }

        /// <summary>
        /// 합친 벽 메시 uv1 = (바닥에서 잰 높이 × 바깥 벽 비율, 2 + 면 여부) — APC/Flat `_WALL_GRADIENT`의 합친 벽 형식.
        /// 면 여부 1 = 옆을 보는 벽 면(팔레트 u &lt; FaceUvMax)만, 윗면 · 문틀은 0 (원래 색). 양쪽 면 모두.
        /// </summary>
        static void AddGradientHeights(Mesh mesh)
        {
            var positions = mesh.vertices;
            var normals = mesh.normals;
            var uvs = mesh.uv;
            var top = mesh.bounds.max.y;
            var scale = OuterFaceTop / Mathf.Max(0.01f, top - FloorY);
            var heights = new List<Vector2>(positions.Length);
            for (var i = 0; i < positions.Length; i++)
            {
                var face = Mathf.Abs(normals[i].y) < 0.5f && Mathf.Abs(uvs[i].x - faceU) < FaceUvMax * 0.5f;
                heights.Add(new Vector2((positions[i].y - FloorY) * scale, face ? 3f : 2f));
            }
            mesh.SetUVs(1, heights);
        }

        static GameObject Load(string name) => Load(ModelRoot, name);

        static GameObject Load(string folder, string name)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(folder + name + ".fbx");
            if (go == null) throw new System.IO.FileNotFoundException(folder + name + ".fbx");
            return go;
        }

        /// <summary>half · cellHalf = (x, z) 반 크기 — 1칸 방은 같고, 3 × 1 사무실(M52-2)은 x가 3배. 문은 앞(−z) 가운데 하나.</summary>
        static void BuildRoom(Transform walls, GameObject straight, GameObject curve, GameObject door, Material material, Vector2 half, Vector2 cellHalf, string label, float cornerYaw)
        {
            // 직선: 회전 0에서 길이 = x, 두께 = z. 바깥 면이 칸 경계에 닿도록 중심선 = half − 두께/2
            var size = Measure(walls, straight).size;
            var lineX = half.x - size.z * 0.5f; // 동 · 서 변
            var lineZ = half.y - size.z * 0.5f; // 북 · 남 변

            // 모서리: 회전 0 = +x+z. 바깥 끝이 칸 경계에 닿게 축 위치를 정하고, 안쪽 끝(min)에서 직선이 시작
            var c = Measure(walls, curve);
            var pivotX = half.x - c.max.x;
            var pivotZ = half.y - c.max.x;
            var endX = pivotX + c.min.x;
            var endZ = pivotZ + c.min.x;
            for (var i = 0; i < 4; i++)
            {
                var yaw = i * 90f;
                var s = Quaternion.Euler(0f, yaw, 0f) * new Vector3(1f, 0f, 1f); // 그 모서리 쪽 부호
                // cornerYaw: P4 Wall_curve는 둥근 쪽이 옛 모델과 반대 (2026-12-10 사용자 — 180° 돌려야 바깥이 둥긂)
                Add(Corners[i], Place(walls, curve, yaw + cornerYaw, new Vector3(Mathf.Sign(s.x) * pivotX, 0f, Mathf.Sign(s.z) * pivotZ), 1f, material));
                // 모서리 막기 = 합친 곡선 메시 그대로 MeshCollider (Merge). 상자 근사는 안 · 밖 구석에 파묻히거나 못 갔다 (2026-12-02 사용자)
            }

            var doorWidth = Measure(walls, door).size.x;
            Row(walls, straight, 0f, new Vector3(0f, 0f, lineZ), Vector3.right, -endX, endX, size, material, "side_N");   // 뒤 (+z)
            Row(walls, straight, 90f, new Vector3(lineX, 0f, 0f), Vector3.forward, -endZ, endZ, size, material, "side_E"); // 오른쪽 (+x)
            Row(walls, straight, 90f, new Vector3(-lineX, 0f, 0f), Vector3.forward, -endZ, endZ, size, material, "side_W");
            Row(walls, straight, 0f, new Vector3(0f, 0f, -lineZ), Vector3.right, -endX, -doorWidth * 0.5f, size, material, "side_S"); // 앞 (−z) 문 양옆
            Row(walls, straight, 0f, new Vector3(0f, 0f, -lineZ), Vector3.right, doorWidth * 0.5f, endX, size, material, "side_S");

            // 늘림 조각 cap_{변}_{쪽}: 그 쪽 변이 바깥 벽에 닿아 꺼지면(SiteWalls.ShowOfficeWalls) 모서리 대신 바깥 벽 안쪽 면까지 잇는다. 처음엔 꺼 둠
            var reachX = cellHalf.x - OuterWallHalfDepth + CapSink; // 바깥 벽은 칸 경계에 선다 — 방이 10m여도 칸 기준 // 끝면이 바깥 벽 안쪽 면과 같은 평면이면 깜빡임(z-fighting) — 벽 속으로 묻는다
            var reachZ = cellHalf.y - OuterWallHalfDepth + CapSink;
            Row(walls, straight, 0f, new Vector3(0f, 0f, lineZ), Vector3.right, endX, reachX, size, material, "cap_N_E");
            Row(walls, straight, 0f, new Vector3(0f, 0f, lineZ), Vector3.right, -reachX, -endX, size, material, "cap_N_W");
            Row(walls, straight, 0f, new Vector3(0f, 0f, -lineZ), Vector3.right, endX, reachX, size, material, "cap_S_E");
            Row(walls, straight, 0f, new Vector3(0f, 0f, -lineZ), Vector3.right, -reachX, -endX, size, material, "cap_S_W");
            Row(walls, straight, 90f, new Vector3(lineX, 0f, 0f), Vector3.forward, endZ, reachZ, size, material, "cap_E_N");
            Row(walls, straight, 90f, new Vector3(lineX, 0f, 0f), Vector3.forward, -reachZ, -endZ, size, material, "cap_E_S");
            Row(walls, straight, 90f, new Vector3(-lineX, 0f, 0f), Vector3.forward, endZ, reachZ, size, material, "cap_W_N");
            Row(walls, straight, 90f, new Vector3(-lineX, 0f, 0f), Vector3.forward, -reachZ, -endZ, size, material, "cap_W_S");
            var doorPiece = Place(walls, door, 0f, new Vector3(0f, 0f, -lineZ), 1f, material);
            Add("side_S_door", doorPiece); // 문은 따로 묶음 — 이름에 side_S가 있어 변과 같이 켜고 꺼지고 뚫린다 (SiteWalls.ShowOfficeWalls)

            var top = BoundsOf(walls, doorPiece).max.y;
            // 매달린 안내판 — 방 가운데 위 (2026-12-11 사용자, 옛 떠 있는 글자 대체). 3 × 1 사무실은 방(칸)마다 하나 (M52-2)
            if (label == "사장실") return; // 1칸 사장실은 안내판 없음 (2026-12-29 사용자)
            var labels = label.Split('|');
            for (var i = 0; i < labels.Length; i++)
            {
                var x = (i - (labels.Length - 1) * 0.5f) * cellHalf.x * 2f / labels.Length;
                RoomSignBuilder.Build(walls, labels[i], new Vector3(x, top, 0f), half.y, labels.Length == 1 ? "RoomSign" : $"RoomSign_{i}");
            }
            // 바닥 이름 글자(RoomFloorLabel)는 뺌 (2026-12-08 사용자)
        }

        /// <summary>from ~ to 구간을 직선 조각 하나를 길이만큼 늘여 채우고 구간 전체를 막는다.
        /// 한 조각 (2026-12-06 사용자): 1m 조각을 이으면 조각마다 막힌 끝면이 벽 속에 남아 컷아웃 구멍 안에 세로 줄로 보였다.</summary>
        static void Row(Transform walls, GameObject piece, float yaw, Vector3 lineCenter, Vector3 along, float from, float to, Vector3 pieceSize, Material material, string group)
        {
            var length = to - from;
            if (length <= 0.01f) return;
            Add(group, Place(walls, piece, yaw, lineCenter + along * ((from + to) * 0.5f), length / pieceSize.x, material));
            // 막기는 벽 두께만 — 방 밖 1m 띠 · 붙은 방 사이 틈은 걸어 다닌다 (M42-6 바뀜, 2026-12-08 사용자)
            var across = new Vector3(Mathf.Abs(along.z), 0f, Mathf.Abs(along.x));
            Blocker(walls, lineCenter + along * ((from + to) * 0.5f), along * length + across * pieceSize.z, group);
        }

        /// <summary>바닥부터 BlockHeight 높이의 보이지 않는 상자 `Blocker_{묶음}` (플레이어 CharacterController · 알바 SiteNavGrid 둘 다 막음). 묶음 이름으로 SiteWalls가 같이 켜고 끈다.</summary>
        static void Blocker(Transform walls, Vector3 center, Vector3 sizeXZ, string group)
        {
            var go = new GameObject("Blocker_" + group, typeof(BoxCollider));
            go.transform.SetParent(walls, false);
            go.transform.SetLocalPositionAndRotation(new Vector3(center.x, FloorY + BlockHeight * 0.5f, center.z), Quaternion.identity);
            go.GetComponent<BoxCollider>().size = new Vector3(Mathf.Abs(sizeXZ.x), BlockHeight, Mathf.Abs(sizeXZ.z));
        }

        /// <summary>조각을 놓고 경계 상자 중심(xz)을 center에 맞춘다. 벽 길이 방향(월드 축에 가장 가까운 로컬 축)을 stretch배.</summary>
        static GameObject Place(Transform walls, GameObject prefab, float yaw, Vector3 center, float stretch, Material material)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, walls);
            var t = go.transform;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
            t.localScale = prefab.transform.localScale;
            t.localPosition = new Vector3(0f, FloorY, 0f);
            if (!Mathf.Approximately(stretch, 1f)) ScaleAlong(t, walls.rotation * Quaternion.Euler(0f, yaw, 0f) * Vector3.right, stretch);
            var b = BoundsOf(walls, go);
            t.localPosition += new Vector3(center.x - b.center.x, 0f, center.z - b.center.z);
            if (material != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (var i = 0; i < mats.Length; i++) mats[i] = material;
                    r.sharedMaterials = mats;
                }
            return go;
        }

        /// <summary>월드 축 axis에 가장 가까운 로컬 축만 factor배 (SiteWalls.ScaleAlong과 같음 — fbx마다 길이 축이 다를 수 있다).</summary>
        static void ScaleAlong(Transform t, Vector3 axis, float factor)
        {
            var local = t.InverseTransformDirection(axis);
            var scale = t.localScale;
            float ax = Mathf.Abs(local.x), ay = Mathf.Abs(local.y), az = Mathf.Abs(local.z);
            if (ax >= ay && ax >= az) scale.x *= factor;
            else if (ay >= az) scale.y *= factor;
            else scale.z *= factor;
            t.localScale = scale;
        }

        static Bounds Measure(Transform walls, GameObject prefab)
        {
            var go = Place(walls, prefab, 0f, Vector3.zero, 1f, null);
            go.transform.localPosition = new Vector3(0f, FloorY, 0f);
            var b = BoundsOf(walls, go);
            Object.DestroyImmediate(go);
            return b;
        }

        /// <summary>
        /// 메시 경계 상자(월드) = 메시 로컬 상자 8점을 변환으로 옮겨 감쌈. Renderer.bounds는 막 연 프리팹(LoadPrefabContents)에서 갱신이 늦어
        /// 첫 방(사장실) 바닥 타일이 엉뚱한 자리(y 19 · z +7)로 놓였다 (2026-12-11).
        /// </summary>
        static Bounds MeshBounds(Component c)
        {
            var filter = c.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return c.GetComponent<Renderer>().bounds;
            var local = filter.sharedMesh.bounds;
            var m = filter.transform.localToWorldMatrix;
            var b = new Bounds(m.MultiplyPoint3x4(local.center), Vector3.zero);
            for (var i = 0; i < 8; i++)
                b.Encapsulate(m.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return b;
        }

        /// <summary>렌더러 경계 상자 (walls 로컬 기준 — 프리팹 루트가 원점이라 월드와 같다).</summary>
        static Bounds BoundsOf(Transform walls, GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            var b = MeshBounds(renderers[0]);
            foreach (var r in renderers) b.Encapsulate(MeshBounds(r));
            b.center = walls.InverseTransformPoint(b.center);
            return b;
        }
    }
}
