using System.Text;
using TMPro;
using Unity.Profiling;
using APC.Staff;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.UI;

namespace APC.Debugging
{
    /// <summary>
    /// 성능 측정 패널 (2026-11-20, 사용자 제공 코드). 왼쪽 아래 [PERF] 버튼 · F2로 열고 닫는다.
    /// 2026-12-01 최적화용으로 다시 짬: 병목(CPU 메인 · 렌더 스레드 · GPU) · 배치 · SetPass · 삼각형 · 텍스처/메시 메모리 · GC ·
    /// 스크립트 시간 · 알바 · 길찾기 · 벽 컷아웃 · 그림자 굽기. 빌드에도 들어간다 (2026-12-01, 옛 Android 빌드 제외 삭제).
    /// 닫혀 있으면 글자를 만들지 않고 프로파일러 기록도 끈다. UI는 TycoonTestBuilder가 TycoonTest 씬에 만든다 (Game 씬에도 있음).
    /// </summary>
    public sealed class PerformanceHUD : MonoBehaviour
    {
        [VContainer.Inject] Vfx.VfxPool vfx; // R14: 풀 감시 (원본 정적 VfxPool)
        [Header("UI")]
        [SerializeField] TMP_Text performanceText;
        [SerializeField, Tooltip("열고 닫는 패널 (글자 · 배경)")] GameObject panel;
        [SerializeField] Button toggleButton;
        [SerializeField] TMP_Text toggleLabel;

        [Header("Settings")]
        [SerializeField] float updateInterval = 0.5f;
        [SerializeField] Key toggleKey = Key.F2;
        [SerializeField] bool startOpen = true;

        // 세로 화면(1080 높이 기준 캔버스 폭 약 480)에 들어가는 크기
        static readonly Vector2 PanelSize = new(456f, 640f);
        const float PanelMargin = 12f;
        const float TextPadding = 12f;
        const float FontSize = 18f;
        const float Mb = 1024f * 1024f;
        const float HitchMs = 33f; // 이보다 긴 프레임 = 끊김 (30fps 아래)

        // 열려 있을 때만 켠다 (닫힌 패널은 비용 0). 스크립트 마커 · GC 할당은 개발 빌드에서만 값이 있다
        ProfilerRecorder cpuMainRecorder;
        ProfilerRecorder cpuRenderRecorder;
        ProfilerRecorder gpuFrameRecorder;
        ProfilerRecorder gcAllocRecorder;
        ProfilerRecorder batchesRecorder;
        ProfilerRecorder setPassRecorder;
        ProfilerRecorder trianglesRecorder;
        ProfilerRecorder verticesRecorder;
        ProfilerRecorder textureMemRecorder;
        ProfilerRecorder meshMemRecorder;
        ProfilerRecorder updateRecorder;
        ProfilerRecorder lateUpdateRecorder;

        float elapsedTime;
        int frameCount;
        float maxFrameMs;   // 구간 안 가장 긴 프레임
        long maxGcAlloc;    // 구간 안 프레임당 GC 할당 최대 (바이트)
        long sumGcAlloc;    // 구간 GC 할당 합 (바이트)

        // 누적: 패널을 연 때부터 (닫았다 열면 처음부터) — 실기기 비교용
        float runTime;
        int runFrames;
        float runMaxFrameMs;
        int runHitches;
        int runGcCount0;
        int runPaths0;
        int runNoPath0;
        readonly StringBuilder sb = new(1024);

        bool IsOpen => panel != null && panel.activeSelf;

        void Awake()
        {
            if (toggleButton != null) toggleButton.onClick.AddListener(Toggle);
            FitPortrait();
            SetOpen(startOpen);
        }

        /// <summary>씬마다 다른 패널 배치를 무시하고 왼쪽 가운데에 세로 화면 폭으로 붙인다 (위 HUD · 아래 버튼을 피함).</summary>
        void FitPortrait()
        {
            if (panel == null) return;
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(PanelMargin, 0f);
            rect.sizeDelta = PanelSize;
            if (panel.TryGetComponent<Graphic>(out var background)) background.raycastTarget = false; // 게임 조작을 막지 않게
            if (performanceText == null) return;
            var textRect = performanceText.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(TextPadding, TextPadding);
            textRect.offsetMax = new Vector2(-TextPadding, -TextPadding);
            performanceText.fontSize = FontSize;
            performanceText.enableAutoSizing = false;
            performanceText.alignment = TextAlignmentOptions.TopLeft;
            performanceText.raycastTarget = false;
        }

        void OnEnable()
        {
            if (IsOpen) StartRecorders();
        }

        void OnDisable() => StopRecorders();

        void StartRecorders()
        {
            StopRecorders();
            cpuMainRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Main Thread Frame Time");
            cpuRenderRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Render Thread Frame Time");
            gpuFrameRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "GPU Frame Time");
            gcAllocRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            batchesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPassRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            trianglesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            verticesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            textureMemRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
            meshMemRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Mesh Memory");
            updateRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "BehaviourUpdate");
            lateUpdateRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "LateBehaviourUpdate");
        }

        void StopRecorders()
        {
            cpuMainRecorder.Dispose();
            cpuRenderRecorder.Dispose();
            gpuFrameRecorder.Dispose();
            gcAllocRecorder.Dispose();
            batchesRecorder.Dispose();
            setPassRecorder.Dispose();
            trianglesRecorder.Dispose();
            verticesRecorder.Dispose();
            textureMemRecorder.Dispose();
            meshMemRecorder.Dispose();
            updateRecorder.Dispose();
            lateUpdateRecorder.Dispose();
        }

        public void Toggle() => SetOpen(!IsOpen);

        void SetOpen(bool open)
        {
            if (panel != null) panel.SetActive(open);
            if (toggleLabel != null) toggleLabel.text = open ? "PERF off" : "PERF";
            if (open && isActiveAndEnabled) StartRecorders();
            else StopRecorders();
            ResetInterval();
            ResetRun();
        }

        void ResetRun()
        {
            runTime = 0f;
            runFrames = 0;
            runMaxFrameMs = 0f;
            runHitches = 0;
            runGcCount0 = System.GC.CollectionCount(0);
            runPaths0 = StaffMover.PathRequests;
            runNoPath0 = StaffMover.NoPathCount;
        }

        void ResetInterval()
        {
            elapsedTime = 0f;
            frameCount = 0;
            maxFrameMs = 0f;
            maxGcAlloc = 0;
            sumGcAlloc = 0;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame) Toggle();
            if (!IsOpen) return;

            var frameMs = Time.unscaledDeltaTime * 1000f;
            elapsedTime += Time.unscaledDeltaTime;
            frameCount++;
            maxFrameMs = Mathf.Max(maxFrameMs, frameMs);
            runTime += Time.unscaledDeltaTime;
            runFrames++;
            runMaxFrameMs = Mathf.Max(runMaxFrameMs, frameMs);
            if (frameMs > HitchMs) runHitches++;
            var gcAlloc = ReadRecorder(gcAllocRecorder);
            if (gcAlloc >= 0)
            {
                maxGcAlloc = System.Math.Max(maxGcAlloc, gcAlloc);
                sumGcAlloc += gcAlloc;
            }
            if (elapsedTime < updateInterval) return;

            sb.Clear();
            // ── 프레임: 지금(0.5초) · 연 뒤 누적 · 끊김
            sb.AppendLine($"FPS {frameCount / elapsedTime:F1}  {elapsedTime / frameCount * 1000f:F1}ms (max {maxFrameMs:F0}) / {Application.targetFrameRate}");
            sb.AppendLine($"[{runTime:F0}s] avg {runFrames / runTime:F1}fps  max {runMaxFrameMs:F0}ms  >{HitchMs:0}ms x{runHitches:N0}");
            // ── 병목: CPU 메인 · 렌더 스레드 · GPU 중 가장 긴 것
            var main = ReadTimeMs(cpuMainRecorder);
            var render = ReadTimeMs(cpuRenderRecorder);
            var gpu = ReadGpuMs();
            sb.AppendLine($"CPU {FormatTime(main)}  Rend {FormatTime(render)}  GPU {FormatTime(gpu)}");
            sb.AppendLine($"Bound: {Bottleneck(main, render, gpu)}");
            sb.AppendLine($"Script Upd {FormatTime(ReadTimeMs(updateRecorder))}  Late {FormatTime(ReadTimeMs(lateUpdateRecorder))}");
            sb.AppendLine();
            // ── 렌더링 (저사양 기기 기준 = 배치 · SetPass 수)
            sb.AppendLine($"Batches {FormatCount(batchesRecorder)}  SetPass {FormatCount(setPassRecorder)}");
            sb.AppendLine($"Tris {FormatK(trianglesRecorder)}  Verts {FormatK(verticesRecorder)}");
            sb.AppendLine($"Screen {Screen.width}x{Screen.height}");
            sb.AppendLine();
            // ── 메모리 (기기 RAM 8GB 판단용, 에디터 값은 에디터 몫이 섞여 큼)
            sb.AppendLine($"Mem {Profiler.GetTotalAllocatedMemoryLong() / Mb:F0}/{Profiler.GetTotalReservedMemoryLong() / Mb:F0}MB  Heap {Profiler.GetMonoUsedSizeLong() / Mb:F0}MB");
            sb.AppendLine($"Tex {FormatMb(textureMemRecorder)}  Mesh {FormatMb(meshMemRecorder)}");
            var gcCount = System.GC.CollectionCount(0) - runGcCount0;
            sb.AppendLine(gcAlloc >= 0
                ? $"GC {sumGcAlloc / elapsedTime / 1024f:F1}KB/s (frame max {maxGcAlloc / 1024f:F1}KB)  collect +{gcCount:N0}"
                : $"GC alloc N/A (dev build)  collect +{gcCount:N0}");
            sb.AppendLine();
            // ── 게임 쪽 부하
            sb.AppendLine($"Cutout scan {Visuals.WallCutout.LastScanMs:F1}ms (max {Visuals.WallCutout.MaxScanMs:F1}) x{Visuals.WallCutout.ScanCount}");
            sb.AppendLine((vfx != null ? $"VFX live {vfx.Active}  made {vfx.Created}  capped {vfx.Capped}" : "VFX pool none"));
            sb.Append(Visuals.BlobShadow.Hidden ? "Shadows off" : Visuals.GraphicsTier.Low ? "Shadows blob" : "Shadows realtime");

            if (performanceText != null) performanceText.text = sb.ToString();
            ResetInterval();
        }

        /// <summary>가장 긴 쪽 = 병목. GPU를 못 재면 CPU 둘만 비교.</summary>
        static string Bottleneck(double main, double render, double gpu)
        {
            if (main < 0 && render < 0 && gpu < 0) return "N/A";
            if (gpu >= main && gpu >= render) return "GPU (fill · shader · tris)";
            return render > main ? "Render thread (batches · SetPass)" : "CPU main (scripts · anim · physics)";
        }

        readonly FrameTiming[] frameTimings = new FrameTiming[1];

        /// <summary>
        /// GPU 시간 (ms). 프로파일러 카운터가 없으면 FrameTimingManager로 (Player Settings `Frame Timing Stats` 켬, 2026-11-26).
        /// 기기 · 그래픽 API가 지원하지 않으면 -1 (N/A).
        /// </summary>
        double ReadGpuMs()
        {
            var recorded = ReadTimeMs(gpuFrameRecorder);
            if (recorded > 0) return recorded;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, frameTimings) == 0) return -1;
            var gpu = frameTimings[0].gpuFrameTime;
            return gpu > 0 ? gpu : -1;
        }

        static long ReadRecorder(ProfilerRecorder recorder) => !recorder.Valid || recorder.Count == 0 ? -1 : recorder.LastValue;

        // 나노초 → 밀리초
        static double ReadTimeMs(ProfilerRecorder recorder)
        {
            var value = ReadRecorder(recorder);
            return value <= 0 ? -1 : value / 1_000_000.0;
        }

        static string FormatTime(double value) => value < 0 ? "N/A" : $"{value:F1}ms";

        static string FormatCount(ProfilerRecorder recorder)
        {
            var value = ReadRecorder(recorder);
            return value < 0 ? "N/A" : value.ToString("N0");
        }

        static string FormatK(ProfilerRecorder recorder)
        {
            var value = ReadRecorder(recorder);
            return value < 0 ? "N/A" : $"{value / 1000f:F0}K";
        }

        static string FormatMb(ProfilerRecorder recorder)
        {
            var value = ReadRecorder(recorder);
            return value < 0 ? "N/A" : $"{value / Mb:F0}MB";
        }
    }
}
