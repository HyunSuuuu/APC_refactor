using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 새로 들어온 `APC/MatCapToon` 재질을 게임 톤(중간 톤)으로 맞추는 메뉴 (TA, 2026-12-21, GDD 14.1). 톤 값은 `Art/Materials/Toy/`의 `M_Toy_Soft` · `M_Toy_Vivid`에서 고친다.
    /// 톤 3종을 나란히 놓던 비교 씬은 2026-12-31 R16에서 뺐다.
    /// </summary>
    public static class ToyLookApply
    {
        const string ToneDir = "Assets/Art/Materials/Toy";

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
    }
}
