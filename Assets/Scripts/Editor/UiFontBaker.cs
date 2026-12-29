using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// UI 글꼴(Cafe24) 아틀라스를 미리 굽는다 (2026-12-29): 코드 · 씬 · 프리팹 · 데이터에 나오는 글자를 정적 아틀라스 한 장에 담는다.
    /// 실행 중에 글자를 그리느라 끊기지 않고, Play가 글꼴 파일을 바꾸지 않는다. 빠진 글자는 동적 대체 글꼴이 그린다 — 새 글자가 많아지면 메뉴를 다시 누른다.
    /// </summary>
    static class UiFontBaker
    {
        const string FontPath = "Assets/Fonts/Cafe24Ssurround TMP SDF.asset", SparePath = "Assets/Fonts/Cafe24Ssurround TMP SDF Dynamic.asset";
        const int Atlas = 2048, PointSize = 45, Padding = 4; // (여백 + 1) / 크기 = 옛 10 / 90 — 외곽선 두께가 그대로

        [MenuItem("APC/Art/Bake UI Font (Cafe24)")]
        public static void Bake()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SparePath) == null) AssetDatabase.CopyAsset(FontPath, SparePath);
            var spare = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SparePath);
            spare.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            Resize(spare, 1024, true);
            spare.fallbackFontAssetTable = new List<TMP_FontAsset>();
            spare.ClearFontAssetData(true);
            FitMaterials(spare, 1024);

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            font.atlasPopulationMode = AtlasPopulationMode.Dynamic; // 굽는 동안만
            Resize(font, Atlas, false);
            font.ClearFontAssetData(true);
            font.TryAddCharacters(new string(Used().ToArray()), out var missing);
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            font.fallbackFontAssetTable = new List<TMP_FontAsset> { spare };
            FitMaterials(font, Atlas);
            EditorUtility.SetDirty(font);
            EditorUtility.SetDirty(spare);
            AssetDatabase.SaveAssets();
            Debug.Log($"[글꼴] 구움: {font.characterTable.Count}자 · 못 담은 글자 {missing?.Length ?? 0}개 {missing}");
        }

        /// <summary>표본 크기 · 여백 · 아틀라스 크기를 바꾼다. 줄 높이 같은 값은 비율대로 줄여 화면 배치가 그대로다.</summary>
        static void Resize(TMP_FontAsset font, int size, bool pages)
        {
            var face = font.faceInfo;
            var ratio = PointSize / face.pointSize;
            face.pointSize = PointSize;
            face.lineHeight *= ratio;
            face.ascentLine *= ratio;
            face.capLine *= ratio;
            face.meanLine *= ratio;
            face.baseline *= ratio;
            face.descentLine *= ratio;
            face.superscriptOffset *= ratio;
            face.subscriptOffset *= ratio;
            face.underlineOffset *= ratio;
            face.underlineThickness *= ratio;
            face.strikethroughOffset *= ratio;
            face.strikethroughThickness *= ratio;
            face.tabWidth *= ratio;
            font.faceInfo = face;
            var data = new SerializedObject(font);
            data.FindProperty("m_AtlasWidth").intValue = data.FindProperty("m_AtlasHeight").intValue = size;
            data.FindProperty("m_AtlasPadding").intValue = Padding;
            data.FindProperty("m_IsMultiAtlasTexturesEnabled").boolValue = pages;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        static void FitMaterials(TMP_FontAsset font, int size)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Fonts" }))
                foreach (var material in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)).OfType<Material>())
                {
                    if (!material.HasProperty(ShaderUtilities.ID_MainTex) || material.GetTexture(ShaderUtilities.ID_MainTex) != font.atlasTexture) continue;
                    material.SetFloat(ShaderUtilities.ID_GradientScale, Padding + 1);
                    material.SetFloat(ShaderUtilities.ID_TextureWidth, size);
                    material.SetFloat(ShaderUtilities.ID_TextureHeight, size);
                    ShaderUtilities.UpdateShaderRatios(material);
                    EditorUtility.SetDirty(material);
                }
        }

        /// <summary>ASCII + 게임에 나오는 글자. 씬 · 프리팹은 글자를 `\uXXXX`로 적어 둔다.</summary>
        static HashSet<char> Used()
        {
            var used = new HashSet<char>(Enumerable.Range(32, 95).Select(i => (char)i));
            foreach (var root in new[] { "Assets/Scripts", "Assets/Scenes", "Assets/Prefabs", "Assets/Data", "Assets/Resources" })
                foreach (var path in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
                {
                    var kind = Path.GetExtension(path);
                    if (kind is not (".cs" or ".unity" or ".prefab" or ".asset" or ".csv") || path.Replace('\\', '/').Contains("/Editor/")) continue;
                    var text = File.ReadAllText(path);
                    if (text.Contains("m_GlyphTable") || text.Contains((char)0)) continue; // 다른 글꼴 · 글이 아닌 파일
                    if (kind is ".unity" or ".prefab" or ".asset") text = Regex.Replace(text, @"\\u([0-9A-Fa-f]{4})", m => ((char)System.Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
                    foreach (var letter in text) if (letter > 126 && !char.IsSurrogate(letter) && !char.IsControl(letter)) used.Add(letter);
                }
            return used;
        }
    }
}
