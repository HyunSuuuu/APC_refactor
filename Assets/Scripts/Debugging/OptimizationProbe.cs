using Unity.Profiling;
using UnityEngine;

namespace APC.Debugging
{
    /// <summary>
    /// 최적화 2차 측정 (2026-12-05, docs/superpowers/specs/2026-12-04-optimization-design.md 5장). 씬에 두지 않고 `Run`으로 붙인다(MCP · 디버그).
    /// `frames` 프레임 동안 Batches · SetPass · 정점 · 메시 메모리 · PlayerLoop 평균/최대 · GC를 재 콘솔에 한 줄 남기고 스스로 지운다.
    /// 조건(세이브 · 렌더 에셋 · 알바 수 · 시점)은 부르는 쪽이 맞춘다 — 같은 조건으로 단계 전 · 후를 비교.
    /// </summary>
    public sealed class OptimizationProbe : MonoBehaviour
    {
        /// <summary>마지막 결과 한 줄 (측정 중이면 이전 값).</summary>
        public static string LastResult { get; private set; }

        /// <summary>지금부터 frames 프레임을 잰다. label은 결과 줄 머리.</summary>
        public static OptimizationProbe Run(string label, int frames = 300)
        {
            var probe = new GameObject("OptimizationProbe").AddComponent<OptimizationProbe>();
            probe.label = label;
            probe.frames = Mathf.Max(10, frames);
            return probe;
        }

        /// <summary>
        /// 측정 조건 맞추기: 저장 막기 · 품질 `Mobile`(기기와 같은 렌더 에셋 · 설정) · 알바를 workers명까지(하차 · 분류 · 피킹 · 스캔 차례, 스탯 씨앗 고정).
        /// </summary>
        public static void PrepareStandard(int workers = 40)
        {
            Core.GameSave.DebugBlockSave = true;
            var mobile = System.Array.IndexOf(QualitySettings.names, "Mobile");
            if (mobile >= 0) QualitySettings.SetQualityLevel(mobile, true);
            var staff = Core.DebugServices.Get<Staff.StaffService>();
            if (staff == null) return;
            Random.InitState(1234);
            Data.StaffRole[] roles = { Data.StaffRole.Unload, Data.StaffRole.Sort, Data.StaffRole.Pick, Data.StaffRole.Scan };
            for (var i = FindObjectsByType<Staff.StaffWorker>(FindObjectsSortMode.None).Length; i < workers; i++) staff.Spawn(roles[i % roles.Length]);
        }

        /// <summary>최대 줌아웃 시점: 자유 모드 · 최대 거리 · 초점 (24, 0, −10) (CameraRig 비공개 값을 리플렉션으로 — 측정 전용, RenderingProbe와 같음).</summary>
        public static void ZoomOutView()
        {
            var rig = Core.DebugServices.Get<Cameras.CameraRig>();
            if (rig == null) return;
            const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var type = typeof(Cameras.CameraRig);
            if (type.GetField("config", Flags)?.GetValue(rig) is not Data.ControlsConfig config) return;
            if (rig.Mode.CurrentValue == Cameras.CameraMode.Follow) rig.ToggleMode();
            type.GetField("focus", Flags)?.SetValue(rig, new Vector3(24f, 0f, -10f));
            type.GetField("distance", Flags)?.SetValue(rig, config.MaxDistance);
        }

        string label;
        int frames, count;
        ProfilerRecorder batches, setPass, verts, meshMemory, playerLoop, gcAlloc, gpu;
        double sumGpu, sumBatches, sumSetPass, sumVerts, sumLoop, sumGc;
        long maxLoop, maxMesh;

        void OnEnable()
        {
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            verts = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            meshMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Mesh Memory");
            playerLoop = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "PlayerLoop");
            gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            gpu = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "GPU Frame Time");
        }

        void OnDisable()
        {
            batches.Dispose(); setPass.Dispose(); verts.Dispose(); meshMemory.Dispose(); playerLoop.Dispose(); gcAlloc.Dispose(); gpu.Dispose();
        }

        void Update()
        {
            if (count++ == 0) return; // 붙은 프레임은 값이 아직 없다
            sumBatches += batches.LastValue;
            sumSetPass += setPass.LastValue;
            sumVerts += verts.LastValue;
            sumLoop += playerLoop.LastValue;
            sumGc += gcAlloc.LastValue;
            sumGpu += gpu.LastValue;
            maxLoop = System.Math.Max(maxLoop, playerLoop.LastValue);
            maxMesh = System.Math.Max(maxMesh, meshMemory.LastValue);
            if (count <= frames) return;
            var n = (double)frames;
            LastResult = $"[OptimizationProbe] {label} frames={frames} batches={sumBatches / n:F0} setPass={sumSetPass / n:F0} verts={sumVerts / n:F0} " +
                         $"meshMB={maxMesh / 1048576.0:F1} loopMs={sumLoop / n / 1e6:F2} loopMaxMs={maxLoop / 1e6:F1} gcKB={sumGc / n / 1024.0:F2} gpuMs={sumGpu / n / 1e6:F2}";
            GameLog.Info(LastResult);
            Destroy(gameObject);
        }
    }
}
