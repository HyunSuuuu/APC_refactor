using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace APC.Visuals
{
    /// <summary>
    /// 저사양 등급 (2026-12-15 사용자): 기기 RAM이 4GB 이하면 렌더 배율 0.65 · 외곽선 안쪽 선(Mask 패스) 끔. 기준 RAM은 `임시` (fuffi = 2.8GB → 저사양, 8GB 테스트 기기 → 보통).
    /// 에디터는 렌더 에셋 자산을 고치게 되므로 건너뛴다. GameManager.Awake에서 한 번.
    /// </summary>
    public static class GraphicsTier
    {
        public const int LowMemoryMb = 4096;
        public const float LowRenderScale = 0.65f;

        /// <summary>저사양 등급이면 참 (OutlinePasses가 Mask를 넣지 않는다).</summary>
        public static bool Low { get; private set; }

        public static void Apply()
        {
            Low = !Application.isEditor && SystemInfo.systemMemorySize <= LowMemoryMb;
            if (Low && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.renderScale = Mathf.Min(urp.renderScale, LowRenderScale);
            GameLog.Info($"[GraphicsTier] RAM {SystemInfo.systemMemorySize}MB → {(Low ? "저사양" : "보통")}");
        }
    }
}
