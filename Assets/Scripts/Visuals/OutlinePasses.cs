using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace APC.Visuals
{
    /// <summary>
    /// 외곽선 셰이더(APC/OutlineStencil)의 LightMode 패스 5개를 매 카메라에 넣는다 — 렌더러 에셋(Mobile · PC_Renderer)에
    /// Render Objects 피처를 추가하는 것과 같은 일을 코드로 한다 (에셋 수정 없음).
    /// 렌더러 에셋에 같은 LightMode의 Render Objects 피처를 따로 넣으면 두 번 그려지니 넣지 않는다.
    /// Play 중에만 동작한다 (편집 화면에는 외곽선 없음). 게임 카메라가 줌아웃이면 Mask · Hull을 넣지 않는다 (최적화 3차).
    /// </summary>
    public static class OutlinePasses
    {
        /// <summary>외곽선 전체 켜기 (2026-12-18 사용자: 파스텔 톤으로 가며 기본 끔). 관찰 테두리는 남는다. 디버그 메뉴 Site에서 바꾼다.</summary>
        public static bool Enabled { get; set; }

        /// <summary>측정 전용 (`StaffMoveBench`): 가려진 알바의 흰 테두리 두 패스 중 무엇을 그리나. Empty = 패스는 넣고 아무것도 안 그림.</summary>
        public enum HiddenDraw { All, Off, MaskOnly, LineOnly, Empty }
        public static HiddenDraw Hidden { get; set; }

        static readonly RenderObjectsPass Mask = Pass("OutlineMask", RenderPassEvent.AfterRenderingOpaques);
        static readonly RenderObjectsPass Hull = Pass("OutlineHull", RenderPassEvent.BeforeRenderingSkybox);
        static readonly RenderObjectsPass Outer = Pass("OutlineOuter", RenderPassEvent.BeforeRenderingSkybox); // Hull 다음 (같은 이벤트는 넣은 순서)
        static readonly RenderObjectsPass HiddenMask = Pass("OutlineHiddenMask", RenderPassEvent.BeforeRenderingSkybox); // Outer가 쓴 스텐실 비트를 다시 쓰므로 Outer 다음
        static readonly RenderObjectsPass HiddenLine = Pass("OutlineHidden", RenderPassEvent.BeforeRenderingSkybox);
        static readonly RenderObjectsPass EmptyMask = Pass("OutlineHiddenMask", RenderPassEvent.BeforeRenderingSkybox, 0); // 측정 전용
        static readonly RenderObjectsPass EmptyLine = Pass("OutlineHidden", RenderPassEvent.BeforeRenderingSkybox, 0);

        /// <summary>관찰 중인 캐릭터 수 (`ObserveOutline`).</summary>
        internal static int Observed;

        /// <summary>Play 중 카메라 리그가 줌아웃했나 (R2-5: `CameraRig`가 넣는다, 리그가 없으면 false).</summary>
        internal static bool GameZoomedOut;

        static RenderObjectsPass Pass(string lightMode, RenderPassEvent passEvent, int layers = ~0) =>
            new(lightMode, passEvent, new[] { lightMode }, RenderQueueType.Opaque, layers, new RenderObjects.CustomCameraSettings());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            GameZoomedOut = false;
            Hidden = HiddenDraw.All;
            Observed = 0;
            RenderPipelineManager.beginCameraRendering -= Enqueue; // 도메인 리로드를 끈 Play에서도 한 번만
            RenderPipelineManager.beginCameraRendering += Enqueue;
        }

        static void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            var renderer = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
            if (renderer == null) return;
            // 줌아웃(CameraRig.ZoomedOut, 40m 넘음)이면 일반 외곽선을 그리지 않는다 — 같은 프레임 Batches 388 → 214 · 정점 59만 → 28만 (최적화 3차, 2026-12-11).
            // 관찰 테두리(Outer, 관찰 사본 재질만 켜짐)는 남긴다.
            var lines = Enabled && (camera.cameraType != CameraType.Game || !GameZoomedOut);
            // 저사양 등급은 안쪽 선 없이 테두리만 (2026-12-15). 관찰 테두리는 몸 위를 Mask로 막아야 팔 · 조끼 안쪽에 선이 안 생긴다 (2026-12-30)
            if (Observed > 0 || lines && !GraphicsTier.Low) renderer.EnqueuePass(Mask);
            if (lines) renderer.EnqueuePass(Hull);
            renderer.EnqueuePass(Outer);
            // 건물 등에 가려진 알바의 흰 테두리 — 고르지 않아도 늘 (2026-12-30 사용자)
            if (Hidden == HiddenDraw.Off) return;
            var empty = Hidden == HiddenDraw.Empty;
            if (Hidden != HiddenDraw.LineOnly) renderer.EnqueuePass(empty ? EmptyMask : HiddenMask);
            if (Hidden != HiddenDraw.MaskOnly) renderer.EnqueuePass(empty ? EmptyLine : HiddenLine);
        }
    }
}
