using APC.Data;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace APC.Site
{
    /// <summary>
    /// 전체 맵 프로토타입(NewGame 전용, 문서 `Document/Full_설계.md`) 스위치: 씬에 있으면 새 규칙(북 하차 · 남 상차, 자동 분류, 기차)을 켠다.
    /// 씬에 없으면(Game.unity) 모든 게 옛 그대로.
    /// </summary>
    public sealed class FullMap : MonoBehaviour
    {
        public static FullMap Instance { get; private set; }

        [SerializeField] FullMapConfig config;

        public FullMapConfig Config => config;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake() => Instance = this;

        void Start() => UI.MiniMap.Create();

        const int LightRenderer = 1; // Mobile · PC_RPAsset 렌더러 목록의 `*_Renderer_Light` (손그림 외곽선 `SketchOutline` 없음)
        UniversalAdditionalCameraData cameraData;
        bool lightOn;

        /// <summary>저사양에서만 손그림 외곽선을 끈다 — 화면 해상도 깊이를 한 번 더 만들어 비싸다. 줌아웃은 유지 (2026-12-22 사용자).</summary>
        void LateUpdate()
        {
            if (Cameras.CameraRig.Instance == null) return;
            var want = Visuals.GraphicsTier.Low;
            if (want == lightOn) return;
            lightOn = want;
            if (cameraData == null) cameraData = Camera.main.GetUniversalAdditionalCameraData();
            cameraData.SetRenderer(lightOn ? LightRenderer : 0);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
