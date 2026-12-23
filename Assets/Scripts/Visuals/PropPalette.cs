using UnityEngine;

namespace APC.Visuals
{
    /// <summary>
    /// 모델 색 팔레트 고르기 (M22). 새 Prop 모델(`Art/Model/Prop`)은 새 팔레트 재질(`M_Prop`),
    /// 아직 새 모델이 없는 옛 모델(`Art/Model/Prop_old`)은 옛 팔레트 재질(`M_Prop_Old`)을 입어야 색이 맞는다.
    /// fbx 렌더러가 이미 옛 재질(`M_Prop_Old`)이면 옛 모델로 본다 — fbx는 가져올 때 재질을 만들지 않고 폴더대로 `M_Prop` · `M_Prop_Old`를 입는다
    /// (`Editor/FlatMaterialImport`, 2026-12-07 M41-5. 옛: 내장 재질의 `_BASE_COLOR_MAP`이 옛 텍스처인지로 가림).
    /// shortcut: Prop_old 모델이 모두 새 모델로 바뀌면 이 클래스와 legacy 재질을 지운다.
    /// </summary>
    public static class PropPalette
    {
        /// <summary>fbx 재질 → 입힐 재질. 옛 재질이면 legacy, modern과 같은 셰이더의 팔레트 재질(`M_Prop2` 등, M47-1)이면 그대로, 아니면 modern.</summary>
        public static Material Pick(Material embedded, Material modern, Material legacy)
            => legacy != null && embedded == legacy ? legacy
                : embedded != null && (embedded.shader == modern.shader || !IsDefault(embedded.shader)) ? embedded : modern;

        // 에셋 자체 셰이더(동물 트럭 · 뽑기 기계 등, M57-9)는 그대로 — 기본 셰이더(가져올 때 붙은 Lit)만 팔레트로 바꾼다
        static bool IsDefault(Shader shader) => shader.name is "Universal Render Pipeline/Lit" or "Universal Render Pipeline/Simple Lit" or "Standard";

        /// <summary>렌더러의 슬롯마다 Pick으로 갈아 끼운다. modern이 없으면 그대로 둔다.</summary>
        public static void Apply(Renderer renderer, Material modern, Material legacy)
        {
            if (modern == null) return;
            var source = renderer.sharedMaterials;
            var materials = new Material[source.Length];
            for (var i = 0; i < materials.Length; i++) materials[i] = Pick(source[i], modern, legacy);
            renderer.sharedMaterials = materials;
        }
    }
}
