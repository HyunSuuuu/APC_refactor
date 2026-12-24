using System.Collections.Generic;
using UnityEngine;

namespace APC.Visuals
{
    /// <summary>
    /// 색만 다른 재질을 색마다 하나씩 만들어 같이 쓴다 (2026-12-18). 렌더러마다 `MaterialPropertyBlock`으로 칠하면 SRP Batcher · GPU Resident Drawer로 안 묶인다.
    /// 색이 몇 개로 정해진 것(품목 색)에만 쓴다 — 매 프레임 바뀌는 색이면 재질이 끝없이 늘어난다.
    /// </summary>
    public static class TintedMaterials
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Dictionary<(Material source, Color color), Material> Cache = new();
        static readonly Dictionary<Material, Material> Sources = new(); // 사본 → 원본 (풀에서 다시 칠할 때 사본의 사본을 만들지 않게)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            Sources.Clear();
        }

        /// <summary>렌더러의 모든 슬롯을 color로 칠한 공유 재질로 바꾼다. 컷아웃 사본이 끼워진 동안에는 부르지 않는다.</summary>
        public static void Apply(Renderer renderer, Color color)
        {
            var materials = renderer.sharedMaterials;
            for (var i = 0; i < materials.Length; i++)
                if (materials[i] != null) materials[i] = Get(materials[i], color);
            renderer.sharedMaterials = materials;
        }

        static Material Get(Material material, Color color)
        {
            var source = Sources.TryGetValue(material, out var original) ? original : material;
            if (Cache.TryGetValue((source, color), out var tinted)) return tinted;
            tinted = new Material(source) { name = $"{source.name} #{ColorUtility.ToHtmlStringRGB(color)}" };
            tinted.SetColor(BaseColorId, color);
            Cache[(source, color)] = tinted;
            Sources[tinted] = source;
            return tinted;
        }
    }
}
