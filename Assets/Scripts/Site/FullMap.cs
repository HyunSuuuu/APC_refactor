using APC.Data;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace APC.Site
{
    /// <summary>
    /// 전체 맵 프로토타입(NewGame 전용, GDD 13.1) 스위치: 씬에 있으면 새 규칙(북 하차 · 남 상차, 자동 분류, 기차)을 켠다.
    /// 씬에 없으면(Game.unity) 모든 게 옛 그대로. R14: 원본 정적 Instance → 씬 스코프(`App.FullMapLifetimeScope`)가 등록하고, 게임 코드는 `[Inject] FullMap`이 null인지로 가른다.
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

    /// <summary>`FullMap`을 함께 쓰는 두 씬을 가른다 (N0-2, GDD v0.5). null = Game (둘 다 false).</summary>
    public static class FullMapKind
    {
        /// <summary>새 물류센터 (`NewGame`): 스트레스 · 넘침 · 고장 · 용량 글자가 있고, 파트 · 일급 · 공과금이 없다.</summary>
        public static bool IsCenter(this FullMap map) => map != null && map.Config.Castle;

        /// <summary>발표 시안 (`NewGame_Teams`): 모습만 — 스트레스 · 고장 · 글자 없음.</summary>
        public static bool IsPreview(this FullMap map) => map != null && !map.Config.Castle;
    }
}
