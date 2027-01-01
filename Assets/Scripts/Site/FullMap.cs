using APC.Data;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace APC.Site
{
    /// <summary>
    /// 기차 · 레일 · 분류기 설정(`FullMapConfig`)을 들고 있는 씬 서비스. 손그림 외곽선도 여기서 끈다.
    /// </summary>
    public sealed class FullMap : MonoBehaviour
    {
        [VContainer.Inject] Cameras.CameraRig cameraRig;

        [SerializeField] FullMapConfig config;

        public FullMapConfig Config => config;

        const int LightRenderer = 1; // Mobile · PC_RPAsset 렌더러 목록의 `*_Renderer_Light` (손그림 외곽선 `SketchOutline` 없음)
        bool lightOn;

        /// <summary>손그림 외곽선을 늘 끈다 — 외곽선 없는 `APC/SoftTone`이 기준 모습 (2026-12-23 사용자, 옛: 저사양에서만).</summary>
        void LateUpdate()
        {
            if (lightOn || cameraRig == null) return;
            lightOn = true;
            Camera.main.GetUniversalAdditionalCameraData().SetRenderer(LightRenderer);
        }
    }
}
