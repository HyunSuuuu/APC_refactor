using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 소품 재질을 `APC/SoftTone`(언릿 부드러운 톤)으로 바꾼다 (2026-12-23, 옛 `APC/PropTone`). 부모와 자식 재질 파일의 `m_Shader` 줄을 직접 바꾼다 —
    /// 부모의 shader만 바꿔 저장하면 자식 파일은 안 고쳐져, 에디터를 다시 열면 자식의 `material.shader`가 옛 셰이더로 남고 `WallCutout`의 이름 판정이 어긋난다.
    /// 텍스처 · 색 · 키워드 · 부모 연결은 그대로다. 되돌리기 = git.
    /// </summary>
    static class SoftToneApply
    {
        static readonly string[] Roots =
        {
            "M_Toy_Soft",                     // 소품 · 벽 · 바닥 · 트럭 재질의 부모
            "M_Toy_Vivid",                    // 공 · 테이프의 부모
            "M_BoxMatte", "M_BoxMatte_Yellow", // 품목 상자
            "M_Toy_Clay", "M_Toy_Lego", "M_Toy_Wood", // 전체 맵 랜드마크 · 레일 (옛 ToyTone, 2026-12-23)
            "M_Castle", "M_Slide" // 성 (CastleBuilder)
        };

        [MenuItem("APC/Art/Apply SoftTone")]
        public static void Apply()
        {
            var shader = Shader.Find("APC/SoftTone");
            var all = AssetDatabase.FindAssets("t:Material", new[] { "Assets" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(m => m != null && AssetDatabase.IsMainAsset(m)).ToArray();
            var roots = all.Where(m => Roots.Contains(m.name)).ToArray();
            if (shader == null || roots.Length != Roots.Length)
            {
                Debug.LogError($"[SoftTone] 셰이더 또는 부모 재질이 없습니다 (재질 {roots.Length} / {Roots.Length}). 바꾸지 않았습니다.");
                return;
            }
            AssetDatabase.SaveAssets(); // 저장 안 한 재질 값을 먼저 파일로
            var changed = roots.Concat(all.Where(m => roots.Any(m.IsChildOf))).ToArray(); // 부모 먼저
            var paths = changed.Select(AssetDatabase.GetAssetPath).ToArray();
            var line = $"m_Shader: {{fileID: 4800000, guid: {AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(shader))}, type: 3}}";
            foreach (var path in paths) File.WriteAllText(path, Regex.Replace(File.ReadAllText(path), @"m_Shader: \{[^}]*\}", line));
            foreach (var path in paths) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            changed = paths.Select(AssetDatabase.LoadAssetAtPath<Material>).ToArray();
            var wrong = changed.Where(m => m.shader != shader).Select(m => m.name).ToArray();
            if (wrong.Length > 0) Debug.LogError("[SoftTone] 안 바뀐 재질: " + string.Join(", ", wrong));
            else Debug.Log($"[SoftTone] 재질 {changed.Length}개를 APC/SoftTone으로 바꿨습니다.");
        }
    }
}
