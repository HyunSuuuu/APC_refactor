using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 장난감 재질 톤 3종 비교 씬 (TA, 2026-12-21, GDD 14.1 · 17 #15): 같은 소품 세트를 세 줄로 놓고
    /// 왼쪽부터 물 빠진(`M_Toy_Soft`) · 중간(공 · 테이프만 선명) · 선명한(`M_Toy_Vivid`)을 입힌다.
    /// 소품의 `APC/MatCapToon` 재질은 톤 재질의 Material Variant로 바꾼다(색 · 팔레트만 덮어씀) —
    /// 그래서 `M_Toy_Soft` · `M_Toy_Vivid` 값을 고치면 씬 전체가 바로 따라 바뀐다.
    /// 메뉴: APC > Lab > Build ToyLook Compare. 다시 누르면 씬 · 변형 재질을 새로 만든다.
    /// </summary>
    public static class ToyLookCompareBuilder
    {
        const string Dir = "Assets/Lab/ToyLook";
        const string ToneDir = "Assets/Art/Materials/Toy";
        const string VariantDir = Dir + "/compare";
        const string ScenePath = Dir + "/ToyLook_Compare.unity";

        static readonly string[] Props =
        {
            "Assets/Prefabs/Shelf.prefab",
            "Assets/Prefabs/PalletRack.prefab",
            "Assets/Prefabs/Cargo.prefab",
            "Assets/Prefabs/Objects/Decor_Sofa.prefab",
            "Assets/Prefabs/Objects/Decor_Vending.prefab",
            "Assets/Prefabs/Objects/OfficeComputer.prefab",
            "Assets/Prefabs/Objects/Decor_Rolltainer.prefab",
            "Assets/Prefabs/Objects/Decor_Plant_Pot.prefab",
            "Assets/Prefabs/Objects/Decor_tree_L.prefab",
        };

        [MenuItem("APC/Lab/Build ToyLook Compare")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[ToyLookCompare] Play 중에는 만들 수 없습니다."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var soft = AssetDatabase.LoadAssetAtPath<Material>(ToneDir + "/M_Toy_Soft.mat");
            var vivid = AssetDatabase.LoadAssetAtPath<Material>(ToneDir + "/M_Toy_Vivid.mat");
            if (soft == null || vivid == null) { Debug.LogError("[ToyLookCompare] M_Toy_Soft / M_Toy_Vivid가 없습니다."); return; }

            if (AssetDatabase.IsValidFolder(VariantDir)) AssetDatabase.DeleteAsset(VariantDir);
            AssetDatabase.CreateFolder(Dir, "compare");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cache = new Dictionary<(Material, Material), Material>();
            string[] names = { "Soft", "Mid", "Vivid" };
            const float gap = 1.2f;

            var cols = new Transform[3];
            for (int c = 0; c < 3; c++) cols[c] = new GameObject("Tone_" + names[c]).transform;

            // 볼풀 공(M_Ball0~4)은 프리팹에 없고 씬에서만 쓰여 — 중간 톤 차이가 보이게 공 5색 줄을 직접 만든다
            var balls = new GameObject("Balls");
            for (int i = 0; i < 5; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(s.GetComponent<Collider>());
                s.transform.SetParent(balls.transform, false);
                s.transform.localPosition = new Vector3((i - 2) * 0.9f, 0.4f, 0f);
                s.transform.localScale = Vector3.one * 0.8f;
                s.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Art/Materials/Landmark/M_Ball{i}.mat");
            }
            var sources = new List<GameObject> { balls };
            foreach (var path in Props)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (p == null) Debug.LogWarning("[ToyLookCompare] 없음: " + path);
                else sources.Add(p);
            }

            float zCursor = 0f, colWidth = 0f;
            foreach (var prefab in sources)
            {
                float rowDepth = 0f;
                var row = new List<(GameObject go, Bounds b)>();
                for (int c = 0; c < 3; c++)
                {
                    var go = Object.Instantiate(prefab, cols[c]);
                    go.name = prefab.name;
                    // 게임 스크립트는 빼고 그림만 남김 — Play 해도 매니저를 찾지 않게
                    foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
                    foreach (var rd in go.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = rd.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            var src = mats[i];
                            if (src == null || src.shader == null) continue;
                            // 게임 재질이 이미 톤 재질 변형이면(Apply Mid 뒤) 그것도 원본으로 본다
                            if (src.shader.name != "APC/MatCapToon" && src.parent != soft && src.parent != vivid) continue;
                            bool accent = (src.name.StartsWith("M_Ball") && src.name != "M_BallPool") || src.name.StartsWith("M_Tape");
                            var tone = c == 0 ? soft : c == 2 ? vivid : accent ? vivid : soft;
                            mats[i] = Variant(cache, src, tone);
                        }
                        rd.sharedMaterials = mats;
                    }
                    var b = WorldBounds(go);
                    row.Add((go, b));
                    rowDepth = Mathf.Max(rowDepth, b.size.z);
                    colWidth = Mathf.Max(colWidth, b.size.x);
                }
                // 줄의 앞 끝을 zCursor에 맞춰 크기가 달라도 안 겹치게 (열 위치는 아래에서 부모로 옮김)
                foreach (var (go, b) in row)
                    go.transform.position += new Vector3(-b.center.x, 0f, zCursor - b.max.z);
                zCursor -= rowDepth + gap;
            }

            Object.DestroyImmediate(balls);

            float colStep = colWidth + gap * 2f, depth = -zCursor;
            for (int c = 0; c < 3; c++)
            {
                cols[c].position = new Vector3((c - 1) * colStep, 0f, 0f);
                var label = new GameObject("Label").AddComponent<TextMesh>();
                label.transform.SetParent(cols[c], false);
                label.transform.localPosition = new Vector3(0f, 0.05f, 1.5f);
                label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                label.text = names[c];
                label.anchor = TextAnchor.MiddleCenter;
                label.characterSize = 0.25f;
                label.fontSize = 64;
                label.color = Color.black;
            }

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            float w = colStep * 3f, h = depth + 4f;
            ground.transform.localScale = new Vector3(w / 10f + 1f, 1f, h / 10f + 1f);
            ground.transform.position = new Vector3(0f, -0.01f, 1.5f - h * 0.5f);

            // 정사영 카메라로 세로 · 가로 Game 뷰 어느 쪽이든 전체가 들어오게
            var cam = Camera.main;
            const float pitch = 55f;
            cam.orthographic = true;
            cam.transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            var center = ground.transform.position;
            cam.transform.position = center - cam.transform.forward * 60f;
            float aspect = Mathf.Max(0.4f, cam.aspect);
            cam.orthographicSize = Mathf.Max(h * Mathf.Sin(pitch * Mathf.Deg2Rad) * 0.5f, w * 0.5f / aspect) + 1f;
            cam.farClipPlane = 200f;
            cam.backgroundColor = new Color(0.96f, 0.93f, 0.9f);
            cam.clearFlags = CameraClearFlags.SolidColor;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ToyLookCompare] {ScenePath} — 줄 {sources.Count}개(공 포함) × 3톤, 변형 재질 {cache.Count}개");
        }

        /// <summary>
        /// 중간 톤 적용 (2026-12-21, 사용자): `APC/MatCapToon` 재질 전부를 톤 재질의 Material Variant로 바꾼다 —
        /// 공(`M_Ball*`) · `M_Tape`는 Vivid, 나머지는 Soft 부모. 덮어쓰는 값은 팔레트 · 색 · 컬링 · 벽 컷아웃 키워드뿐.
        /// MatCapToon 전용 기능(벽 그라데이션 · 털 · 외곽선 · 관찰 테두리 패스)은 사라진다. 되돌리기는 git.
        /// </summary>
        [MenuItem("APC/Lab/Apply ToyLook Mid To All MatCapToon")]
        public static void ApplyMid()
        {
            var soft = AssetDatabase.LoadAssetAtPath<Material>(ToneDir + "/M_Toy_Soft.mat");
            var vivid = AssetDatabase.LoadAssetAtPath<Material>(ToneDir + "/M_Toy_Vivid.mat");
            if (soft == null || vivid == null) { Debug.LogError("[ToyLookMid] M_Toy_Soft / M_Toy_Vivid가 없습니다."); return; }

            var count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat")) continue; // fbx 안 재질은 저장이 안 된다
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == null || m.shader.name != "APC/MatCapToon") continue;
                var baseMap = m.GetTexture("_BaseMap");
                var baseColor = m.GetColor("_BaseColor");
                var cull = m.GetFloat("_Cull");
                var cutout = m.IsKeywordEnabled("_WALL_CUTOUT");
                var tone = (m.name.StartsWith("M_Ball") && m.name != "M_BallPool") || m.name.StartsWith("M_Tape") ? vivid : soft;

                m.shader = tone.shader;
                m.parent = tone;
                m.RevertAllPropertyOverrides();
                m.SetTexture("_BaseMap", baseMap);
                m.SetColor("_BaseColor", baseColor);
                if (cull != tone.GetFloat("_Cull")) m.SetFloat("_Cull", cull);
                if (cutout) m.EnableKeyword("_WALL_CUTOUT");
                EditorUtility.SetDirty(m);
                count++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ToyLookMid] MatCapToon 재질 {count}개 → 중간 톤 (APC/Matte)");
        }

        static Bounds WorldBounds(GameObject go)
        {
            var rds = go.GetComponentsInChildren<Renderer>();
            if (rds.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rds[0].bounds;
            foreach (var rd in rds) b.Encapsulate(rd.bounds);
            return b;
        }

        static Material Variant(Dictionary<(Material, Material), Material> cache, Material src, Material tone)
        {
            if (cache.TryGetValue((src, tone), out var m)) return m;
            m = new Material(tone) { parent = tone, name = src.name + "_" + tone.name.Replace("M_Toy_", "") };
            if (src.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
            if (src.HasProperty("_BaseColor")) m.SetColor("_BaseColor", src.GetColor("_BaseColor"));
            AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath(VariantDir + "/" + m.name + ".mat"));
            cache[(src, tone)] = m;
            return m;
        }
    }
}
