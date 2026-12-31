using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace APC.Visuals
{
    /// <summary>
    /// 저사양 등급 (2026-12-15 사용자): 기기 RAM이 4GB 이하면 렌더 배율 0.65 · 외곽선 안쪽 선(Mask 패스) · 실시간 그림자 끔(발밑 블롭만, 2026-12-24) · GPU Resident Drawer 끔(2026-12-31). 기준 RAM은 `임시` (fuffi = 2.8GB → 저사양, 8GB 테스트 기기 → 보통).
    /// RAM이 넉넉해도 느린 기기(8GB 테스트 기기 22fps)는 실제 프레임으로 잡는다 (2026-12-18): `SlowFps` 아래가 `SampleSeconds`초씩 두 번 이어지면 그때 저사양으로 내린다. 다시 올리지 않고 저장도 안 한다.
    /// 에디터는 렌더 에셋 자산을 고치게 되므로 건너뛴다. GameManager.Awake에서 한 번.
    /// </summary>
    public static class GraphicsTier
    {
        public const int LowMemoryMb = 4096;
        public const float LowRenderScale = 0.65f;
        public const float SlowFps = 24f; // 기본 목표 30fps의 80% `임시`. 60 · 120fps를 골라도 같은 값 — 45fps 기기를 저사양으로 보지 않게
        const float SampleSeconds = 10f;  // `임시`
        const float HitchSeconds = 0.5f;  // 이보다 긴 프레임(불러오기 · 앱 전환)은 빼고 잰다

        /// <summary>저사양 등급이면 참 (OutlinePasses가 Mask를 넣지 않는다).</summary>
        public static bool Low { get; private set; }

        public static void Apply()
        {
            Low = false;
            if (!Application.isEditor && SystemInfo.systemMemorySize <= LowMemoryMb) SetLow();
            GameLog.Info($"[GraphicsTier] RAM {SystemInfo.systemMemorySize}MB → {(Low ? "저사양" : "보통")}");
        }

        /// <summary>보통 등급이면 프레임을 계속 재다가 느리면 저사양으로 내리고 끝난다. GameManager가 코루틴으로 돌린다.</summary>
        public static IEnumerator Watch()
        {
            if (Application.isEditor) yield break;
            var slowInRow = 0;
            while (!Low)
            {
                var frames = 0;
                var seconds = 0f;
                while (seconds < SampleSeconds)
                {
                    yield return null;
                    if (Time.unscaledDeltaTime > HitchSeconds) continue;
                    frames++;
                    seconds += Time.unscaledDeltaTime;
                }
                slowInRow = IsSlow(frames, seconds) ? slowInRow + 1 : 0;
                if (slowInRow < 2) continue;
                SetLow();
                Debug.Log($"[GraphicsTier] {frames / seconds:F1}fps → 저사양");
            }
        }

        public static bool IsSlow(int frames, float seconds) => frames < SlowFps * seconds;

        static void SetLow()
        {
            Low = true;
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp) return;
            urp.renderScale = Mathf.Min(urp.renderScale, LowRenderScale);
            urp.gpuResidentDrawerMode = GPUResidentDrawerMode.Disabled; // NAV X1에서 켠 쪽이 약 2ms 느리다 (Optimization 2.11)
        }
    }
}
