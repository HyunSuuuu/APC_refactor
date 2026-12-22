using System.Collections.Generic;
using System.Text;
using APC.Logistics;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 상자 부하 측정 (R9 완료 확인 · G7 비교): Play 중 메뉴 → 선반은 정량의 85%(넘침 경고 90% 아래), 보관소는 정량까지 상자를 채우고(프레임마다 100개)
    /// 10초 기다린 뒤 10초 동안 프레임 · 주요 구간을 재서 콘솔에 남긴다. 세이브는 막는다(DebugBlockSave). 1배속 · 프레임 캡 끔.
    /// </summary>
    static class CargoStressMeasure
    {
        const int PerFrame = 100;
        const float ShelfFill = 0.85f;
        const double Settle = 10, Window = 10;

        static readonly (ProfilerCategory category, string name)[] Stats =
        {
            (ProfilerCategory.Internal, "Main Thread"),
            (new ProfilerCategory("PlayerLoop"), "BehaviourUpdate"),
            (new ProfilerCategory("PlayerLoop"), "LateBehaviourUpdate"),
            (ProfilerCategory.Scripts, "CargoRenderer.LateTick"),
            (ProfilerCategory.Scripts, "Ticker.Update"),          // R9-4 (옛 코드엔 없음)
            (ProfilerCategory.Scripts, "Ticker.LateUpdate"),
            (ProfilerCategory.Scripts, "Tick.ConveyorBelt"),      // R9-3 판단 — 벨트 이동 몫
            (ProfilerCategory.Scripts, "Billboards.PostLateTick"), // R9-5
            (new ProfilerCategory("PlayerLoop"), "PostLateUpdate.UpdateAllRenderers"),
            (ProfilerCategory.Memory, "GC Allocated In Frame"),
            (ProfilerCategory.Render, "Draw Calls Count"),
        };

        [MenuItem("APC/측정/상자 부하 (R9)")]
        static void Run()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[상자 부하] Play 중에만 잽니다.");
                return;
            }
            var blockSave = typeof(Core.GameSave).GetProperty("DebugBlockSave", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            blockSave?.SetValue(null, true);
            Application.targetFrameRate = -1;
            Time.timeScale = 1f;

            var pool = Object.FindAnyObjectByType<CargoPool>();
            var targets = new List<Component>();
            Data.ItemDefinition any = null;
            foreach (var s in Object.FindObjectsByType<Shelf>(FindObjectsSortMode.None))
            {
                if (s.Item == null) continue;
                targets.Add(s);
                any ??= s.Item;
            }
            foreach (var s in Object.FindObjectsByType<SharedStorage>(FindObjectsSortMode.None))
                if (s.isActiveAndEnabled) targets.Add(s);

            var index = 0;
            var added = 0;
            var start = EditorApplication.timeSinceStartup;
            var phaseStart = start;
            var phase = 0;
            var frame0 = 0;
            var fill = 0.0;
            var recorders = new ProfilerRecorder[Stats.Length];
            EditorApplication.CallbackFunction tick = null;
            tick = () =>
            {
                if (!EditorApplication.isPlaying)
                {
                    EditorApplication.update -= tick;
                    foreach (var r in recorders) r.Dispose();
                    return;
                }
                var now = EditorApplication.timeSinceStartup;
                if (phase == 0)
                {
                    for (var budget = PerFrame; budget > 0 && index < targets.Count;)
                    {
                        var shelf = targets[index] as Shelf;
                        var storage = targets[index] as SharedStorage;
                        var before = shelf != null ? shelf.Stored : storage.Stored;
                        var room = before < (shelf != null ? (int)(shelf.Capacity * ShelfFill) : storage.Capacity); // 선반은 넘침 경고(90%) 아래 — 흔들림 · 터짐 없이
                        if (!room) { index++; continue; }
                        var cargo = pool.Spawn(shelf != null ? shelf.Item : any, CargoState.Normal, null, targets[index].transform.position + Vector3.up * 2f);
                        if (shelf != null) { cargo.Origin = CargoOrigin.Shelf; shelf.Store(cargo); }
                        else { cargo.Origin = CargoOrigin.Storage; storage.Store(cargo); }
                        added++;
                        budget--;
                        if ((shelf != null ? shelf.Stored : storage.Stored) <= before) index++; // 다른 곳으로 넘어감 (분류 작업대 → 라인)
                    }
                    if (index < targets.Count) return;
                    fill = now - start;
                    phase = 1;
                    phaseStart = now;
                }
                else if (phase == 1 && now - phaseStart > Settle)
                {
                    for (var i = 0; i < Stats.Length; i++) recorders[i] = ProfilerRecorder.StartNew(Stats[i].category, Stats[i].name, 4000);
                    frame0 = Time.frameCount;
                    phase = 2;
                    phaseStart = now;
                }
                else if (phase == 2 && now - phaseStart > Window)
                {
                    EditorApplication.update -= tick;
                    Report(recorders, Time.frameCount - frame0, now - phaseStart, targets.Count, added, fill);
                }
            };
            EditorApplication.update += tick;
            Debug.Log($"[상자 부하] 시작 — 대상 {targets.Count}곳");
        }

        static void Report(ProfilerRecorder[] recorders, int frames, double seconds, int targets, int added, double fill)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[상자 부하] 대상 {targets} · 넣음 {added} · 채우기 {fill:F1}s · {frames}프레임 / {seconds:F1}s = {seconds * 1000 / frames:F2}ms");
            var samples = new List<ProfilerRecorderSample>();
            var values = new List<double>();
            for (var i = 0; i < recorders.Length; i++)
            {
                var r = recorders[i];
                samples.Clear();
                values.Clear();
                if (r.Valid) r.CopyTo(samples);
                var sum = 0.0;
                foreach (var s in samples)
                {
                    var v = r.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds ? s.Value / 1e6 : s.Value;
                    values.Add(v);
                    sum += v;
                }
                r.Dispose();
                if (values.Count == 0) { sb.AppendLine($"  {Stats[i].name}: 없음"); continue; }
                values.Sort();
                sb.AppendLine($"  {Stats[i].name}: 평균 {sum / values.Count:F2} · p99 {values[Mathf.Min(values.Count - 1, (int)(values.Count * 0.99))]:F2}");
            }
            var stored = 0;
            foreach (var s in Object.FindObjectsByType<Shelf>(FindObjectsSortMode.None)) stored += s.Stored;
            foreach (var s in Object.FindObjectsByType<SharedStorage>(FindObjectsSortMode.None)) stored += s.Stored;
            var renderers = 0;
            foreach (var m in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (m.enabled) renderers++;
            sb.Append($"  쌓인 상자 {stored} · Cargo GameObject {Object.FindObjectsByType<Cargo>(FindObjectsSortMode.None).Length} · MeshRenderer {renderers} · Transform {Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length}");
            Debug.Log(sb.ToString());
            SessionState.SetString("APC.CargoStress", sb.ToString());
        }
    }
}
