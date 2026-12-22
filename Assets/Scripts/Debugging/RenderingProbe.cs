using System.Collections.Generic;
using APC.Logistics;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.InputSystem;

namespace APC.Debugging
{
    /// <summary>
    /// 렌더링 원인 가르기 (2026-12-04, `RenderingTest` 씬 전용). 트럭 모드를 Play 시작 전에 정한다 — 트럭이 처음 모델을 만들 때 모드가 적용되므로
    /// 모드를 바꾸려면 Play를 다시 한다. `measure`가 켜져 있으면 `settleSeconds` 뒤 `frames` 프레임을 ProfilerRecorder로 재서 콘솔에 한 줄 남긴다
    /// (Profiler 창 없이 — 창 자체 부하가 안 섞이게). 계획: docs/superpowers/plans/2026-12-04-rendering-test.md
    /// 빌드(`APC > Build > Windows — RenderingTest`)에서: F5 = 렌더 에셋 PC ↔ Mobile, 오른쪽 위에 지금 에셋. 실행 인수 `-rp=mobile`(처음부터 Mobile) ·
    /// `-measureView`(에디터 측정과 같은 시점: 카메라 모드 · 최대 거리 · 초점 (24, 0, −10)). 결과 줄은 Player.log에.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class RenderingProbe : MonoBehaviour
    {
        [SerializeField, Tooltip("Normal 지금 그대로 · NoRig 문 · 바퀴 안 돌림 + Animator 뺌 · Plain 큐브 1개 · Hidden 그리기만 끔")]
        TruckRig.DebugMode truckMode = TruckRig.DebugMode.Normal;
        [SerializeField] bool measure = true;
        [SerializeField, Min(0f), Tooltip("측정 전 대기 (실제 초)")] float settleSeconds = 30f;
        [SerializeField, Min(10)] int frames = 600;
        [SerializeField, Tooltip("기기와 같은 렌더 에셋 (Mobile_RPAsset). F5 · startMobile · -rp=mobile로 바꿔 끼운다 — 끝나면 되돌림")]
        UnityEngine.Rendering.RenderPipelineAsset mobilePipeline;
        [SerializeField, Tooltip("시작부터 Mobile 렌더 에셋 (에디터는 빌드 대상 Windows라 기본 PC_RPAsset)")] bool startMobile;
        [SerializeField] Key pipelineKey = Key.F5;

        static readonly Vector3 MeasureFocus = new(24f, 0f, -10f);

        const long SpikeNs = 10_000_000; // 10ms

        // D3D12 Present 대기 · 그 안의 GPU 대기 · 목표 프레임(30) 대기 · 에디터 창 갱신 (Play 중 에디터 몫)
        static readonly string[] WaitMarkers = { "GfxDeviceD3D12.WaitForLastPresentation", "GfxDeviceD3D12.WaitForLastPresentation.WaitForGPU", "WaitForTargetFPS", "EditorLoop" };
        static readonly string[] WaitLabels = { "present", "presentGpu", "targetFps", "editorLoop" };
        const long EditorBusyNs = 5_000_000; // 스파이크 프레임 직전 에디터가 5ms 넘게 돌았나

        ProfilerRecorder batches, setPass, verts, mainThread;
        readonly ProfilerRecorder[] waits = new ProfilerRecorder[WaitMarkers.Length];
        readonly double[] waitSum = new double[WaitMarkers.Length];
        readonly long[] waitMax = new long[WaitMarkers.Length];
        readonly int[] waitSpikes = new int[WaitMarkers.Length];
        int presentWithEditor; // Present 스파이크 프레임 중 EditorLoop도 5ms 넘은 수
        UnityEngine.Rendering.RenderPipelineAsset previousPipeline;
        bool pipelineSwapped;
        readonly FrameTiming[] timing = new FrameTiming[1];
        double sumBatches, sumSetPass, sumVerts, sumMain, sumGpu;
        long maxMain;
        int count, gpuCount;
        float startTime;

        /// <summary>마지막 측정 결과 한 줄 (측정 전이면 null).</summary>
        public static string LastResult { get; private set; }

        void Awake()
        {
            TruckRig.DebugView = truckMode;
            LastResult = null;
            previousPipeline = QualitySettings.renderPipeline;
            if (startMobile || HasArg("-rp=mobile")) SetMobile(true);
            startTime = Time.realtimeSinceStartup;
        }

        void OnEnable()
        {
            if (!measure) return;
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            verts = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread");
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (var h in handles)
            {
                var d = ProfilerRecorderHandle.GetDescription(h);
                var i = System.Array.IndexOf(WaitMarkers, d.Name);
                if (i >= 0 && !waits[i].Valid) waits[i] = ProfilerRecorder.StartNew(d.Category, d.Name);
            }
        }

        void OnDisable()
        {
            batches.Dispose(); setPass.Dispose(); verts.Dispose(); mainThread.Dispose();
            for (var i = 0; i < waits.Length; i++) waits[i].Dispose();
        }

        void OnDestroy()
        {
            TruckRig.DebugView = TruckRig.DebugMode.Normal; // 도메인 리로드 꺼져 있어도 다른 씬에 안 남게
            if (pipelineSwapped) QualitySettings.renderPipeline = previousPipeline;
        }

        bool measureViewPending;

        void Start() => measureViewPending = HasArg("-measureView");

        static bool HasArg(string arg) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), arg) >= 0;

        void SetMobile(bool on)
        {
            if (mobilePipeline == null) return;
            QualitySettings.renderPipeline = on ? mobilePipeline : previousPipeline;
            pipelineSwapped = on;
        }

        /// <summary>에디터 측정과 같은 시점 (CameraRig 비공개 값을 리플렉션으로 — 측정 전용).</summary>
        static void SetMeasureView()
        {
            var rig = Core.DebugServices.Get<Cameras.CameraRig>();
            if (rig == null) return;
            const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var type = typeof(Cameras.CameraRig);
            var config = type.GetField("config", Flags)?.GetValue(rig) as Data.ControlsConfig;
            if (config == null) return;
            if (rig.Mode.CurrentValue == Cameras.CameraMode.Follow) rig.ToggleMode();
            type.GetField("focus", Flags)?.SetValue(rig, MeasureFocus);
            type.GetField("distance", Flags)?.SetValue(rig, config.MaxDistance);
        }

        void OnGUI()
        {
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            GUI.Label(new Rect(Screen.width - 330f, 8f, 320f, 24f), $"RP: {(rp != null ? rp.name : "builtin")}  [{pipelineKey} 전환]");
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[pipelineKey].wasPressedThisFrame) SetMobile(!pipelineSwapped);
            // 시작 직후엔 CameraRig가 플레이어로 다시 맞추므로 5초 뒤에 (에디터 측정도 Play 10초쯤 맞춤)
            if (measureViewPending && Time.realtimeSinceStartup - startTime > 5f) { measureViewPending = false; SetMeasureView(); }
            if (!measure || count >= frames || Time.realtimeSinceStartup - startTime < settleSeconds) return;
            sumBatches += batches.LastValue;
            sumSetPass += setPass.LastValue;
            sumVerts += verts.LastValue;
            sumMain += mainThread.LastValue;
            if (mainThread.LastValue > maxMain) maxMain = mainThread.LastValue;
            for (var i = 0; i < waits.Length; i++)
            {
                if (!waits[i].Valid) continue;
                var v = waits[i].LastValue;
                waitSum[i] += v;
                if (v > SpikeNs) waitSpikes[i]++;
                if (v > waitMax[i]) waitMax[i] = v;
            }
            if (waits[0].Valid && waits[3].Valid && waits[0].LastValue > SpikeNs && waits[3].LastValue > EditorBusyNs) presentWithEditor++;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0) { sumGpu += timing[0].gpuFrameTime; gpuCount++; }
            if (++count == frames) Report();
        }

        void Report()
        {
            var trucks = 0;
            foreach (var rig in FindObjectsByType<TruckRig>(FindObjectsSortMode.None))
                foreach (var r in rig.GetComponentsInChildren<Renderer>())
                    if (r.isVisible && !r.forceRenderingOff) { trucks++; break; }
            var n = (double)count;
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            LastResult = $"[RenderingProbe] mode={truckMode} rp={(rp != null ? rp.name : "builtin")} api={SystemInfo.graphicsDeviceType} " +
                         $"frames={count} trucksVisible={trucks} batches={sumBatches / n:F0} setPass={sumSetPass / n:F0} verts={sumVerts / n:F0} " +
                         $"mainMs={sumMain / n / 1e6:F2} mainMaxMs={maxMain / 1e6:F1} gpuMs={(gpuCount > 0 ? (sumGpu / gpuCount).ToString("F2") : "n/a")}";
            for (var i = 0; i < waits.Length; i++)
                LastResult += waits[i].Valid
                    ? $" {WaitLabels[i]}: avg={waitSum[i] / n / 1e6:F2} max={waitMax[i] / 1e6:F1} >10ms={waitSpikes[i]}"
                    : $" {WaitLabels[i]}: n/a";
            LastResult += $" presentSpikesWithEditorLoop>5ms={presentWithEditor}";
            GameLog.Info(LastResult);
        }
    }
}
