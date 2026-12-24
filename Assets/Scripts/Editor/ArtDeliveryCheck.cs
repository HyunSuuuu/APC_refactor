using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 아트 납품 검사 (2026-12-18): 삼각형 수 · 텍스처 크기 · 이름 규칙 · 재질 셰이더. 보고만 하고 아무것도 고치지 않는다.
    /// Project 창에서 고른 폴더 · 파일을 검사하고, 고른 게 없으면 `Art/Model` 전체. 경고를 누르면 그 에셋이 선택된다.
    /// </summary>
    public static class ArtDeliveryCheck
    {
        const string DefaultFolder = "Assets/Art/Model";

        // 기준 `임시` (2026-12-18): 지금 쓰는 새 트럭 3,446 · 캐릭터 최대 3,281 · 팔레트 1024px에 맞춤
        const int MaxTriangles = 2000;
        const int MaxBigTriangles = 3500; // 트럭 · 캐릭터
        const int MaxTextureSize = 1024;

        // 캐릭터 fbx의 내장 재질은 실행 중 CharacterToon이 APC/Toon으로 바꾸므로 셰이더를 보지 않는다
        static readonly string[] CharacterFolders = { "Assets/Art/Model/Worker/", "Assets/Art/Model/Ani/" };

        [MenuItem("APC/Art/Check Delivery (고른 폴더 · 없으면 Art 모델 전체)")]
        static void Run()
        {
            if (!SelfCheck()) return;
            var paths = new SortedSet<string>();
            foreach (var guid in Selection.assetGUIDs)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(path)) AddFolder(paths, path);
                else paths.Add(path);
            }
            if (Selection.assetGUIDs.Length == 0) AddFolder(paths, DefaultFolder);

            int files = 0, bad = 0;
            foreach (var path in paths)
            {
                var problems = Check(path);
                if (problems == null) continue;
                files++;
                if (problems.Count == 0) continue;
                bad++;
                Debug.LogWarning($"[납품 검사] {path}\n- {string.Join("\n- ", problems)}", AssetDatabase.LoadMainAssetAtPath(path));
            }
            Debug.Log($"[납품 검사] 모델 · 텍스처 · 재질 {files}개 검사, 문제 있는 파일 {bad}개");
        }

        static void AddFolder(SortedSet<string> paths, string folder)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model t:Texture2D t:Material", new[] { folder })) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        }

        /// <summary>파일 하나의 문제 목록. 검사 대상(모델 · 텍스처 · 재질)이 아니면 null.</summary>
        public static List<string> Check(string path)
        {
            var problems = new List<string>();
            switch (AssetImporter.GetAtPath(path))
            {
                case ModelImporter:
                    CheckModel(path, problems);
                    break;
                case TextureImporter texture:
                    texture.GetSourceTextureWidthAndHeight(out var width, out var height);
                    if (TextureProblem(width, height) is { } size) problems.Add(size);
                    break;
                default:
                    if (AssetDatabase.LoadMainAssetAtPath(path) is not Material material) return null;
                    if (ShaderProblem(material) is { } shader) problems.Add(shader);
                    break;
            }
            if (!IsValidName(Path.GetFileNameWithoutExtension(path))) problems.Add("이름: 영문으로 시작하고 영문 · 숫자 · _만 씁니다");
            return problems;
        }

        static void CheckModel(string path, List<string> problems)
        {
            long triangles = 0;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is Mesh mesh)
                    for (var i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
            var max = MaxTrianglesFor(path);
            if (triangles > max) problems.Add($"삼각형 {triangles:N0}개 (기준 {max:N0})");

            if (IsCharacter(path)) return;
            var found = new HashSet<string>();
            foreach (var renderer in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    if (ShaderProblem(material) is { } problem && found.Add(problem)) problems.Add(problem);
        }

        static bool IsCharacter(string path) => System.Array.Exists(CharacterFolders, path.StartsWith);

        static int MaxTrianglesFor(string path) => IsCharacter(path) || path.Contains("Truck") ? MaxBigTriangles : MaxTriangles;

        static bool IsValidName(string name) => Regex.IsMatch(name, "^[A-Za-z][A-Za-z0-9_]*$");

        static string TextureProblem(int width, int height)
        {
            if (Mathf.Max(width, height) > MaxTextureSize) return $"텍스처 원본 {width} × {height} (기준 {MaxTextureSize} 이하)";
            return Mathf.IsPowerOfTwo(width) && Mathf.IsPowerOfTwo(height) ? null : $"텍스처 원본 {width} × {height} (2의 거듭제곱이 아님)";
        }

        static string ShaderProblem(Material material)
        {
            if (material == null) return "재질 슬롯이 비어 있음";
            return material.shader.name.StartsWith("APC/") ? null : $"재질 {material.name}: 셰이더 {material.shader.name} (APC/ 셰이더만)";
        }

        /// <summary>규칙 함수 자가 점검 — 규칙을 잘못 고치면 검사를 돌리지 않는다.</summary>
        static bool SelfCheck()
        {
            var ok = IsValidName("Truck_Blue_Level1") && !IsValidName("05_Capybara") && !IsValidName("상자") && !IsValidName("Box 1")
                && TextureProblem(1024, 512) == null && TextureProblem(2048, 512) != null && TextureProblem(600, 600) != null
                && MaxTrianglesFor("Assets/Art/Model/Prop_2/Truck_Blue_Level1.fbx") == MaxBigTriangles && MaxTrianglesFor("Assets/Art/Model/Prop_2/Box_Blue.fbx") == MaxTriangles
                && ShaderProblem(null) != null;
            if (!ok) Debug.LogError("[납품 검사] 자가 점검 실패 — ArtDeliveryCheck 규칙을 확인하세요");
            return ok;
        }
    }
}
