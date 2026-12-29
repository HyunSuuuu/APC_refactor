using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using APC.Cameras;
using APC.Characters;
using APC.Core;
using APC.Data;
using APC.Economy;
using APC.Staff;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using Random = UnityEngine.Random;

namespace APC.Debugging
{
    /// <summary>
    /// 알바 이동 방식 비교 (2026-12-28): 최종 형태 맵 · 알바 100명에서 방식을 번갈아 켜며 잰다. 에디터와 기기에서 같은 코드.
    /// 시작 = 디버그 메뉴 버튼, 또는 실행 인자 `-staffbench`(측정 초를 바꾸려면 `-staffbench=20`, 5보다 짧으면 1분짜리 동작 확인. 장면 하나만 재려면 `-staffbench=8:walk`).
    /// 기기: `adb shell am start -n 앱ID/액티비티 -e unity -staffbench`.
    /// 장면 = idle(트럭이 없어 할 일 없음) → busy(트럭 최대) → walk(100명이 맵 전체를 쉬지 않고 걷기) → crowd(한곳에 모여 걷기 — 알바가 화면에 많이 잡혀 그리는 비용까지 보임) → scale100 · 200 · 400(알바를 늘리며 A*와 Flow만, 줌아웃만), 화면 = near(기본 거리) · far(최대 줌아웃).
    /// 이동에 드는 몫 = walk 장면의 base − moveOff.
    /// 개발 빌드는 메인 스레드에서 오래 걸린 항목 25개도 `시각-top.csv`에 (묶음이 겹치므로 더하지 않는다).
    /// 결과 = `persistentDataPath/StaffBench/시각.csv`와 로그 `[StaffBench]`. 이번 실행은 저장하지 않는다.
    /// </summary>
    public sealed class StaffMoveBench : MonoBehaviour
    {
        const int Workers = 100;       // scale 장면만 더 늘린다
        const int FullRounds = 3;      // 방식을 번갈아 도는 횟수 — 발열로 느려지는 몫을 고르게 나눈다
        const float FullSettle = 2f;   // 방식 · 화면을 바꾼 뒤 버리는 시간
        const float IdleSettle = 30f;  // 전원이 대기 위치까지 걸어갈 시간
        const float BusySettle = 60f;  // 상자가 퍼져 직무 넷이 다 일할 시간
        const float QuickBelow = 5f;   // 측정 초가 이보다 짧으면 동작 확인용 — 한 바퀴만, 기다림도 짧게 (값은 믿지 않는다)
        const float WalkSettle = 15f;  // 한곳에 몰려 있던 알바가 흩어질 시간
        const string Argument = "-staffbench";
        static readonly StaffRole[] Roles = { StaffRole.Unload, StaffRole.Scan, StaffRole.Sort, StaffRole.Pick }; // DebugMenu [Hire 100 mixed]와 같음

        // 개발 빌드 · 에디터에서만 값이 있다. 못 찾은 마커는 NA
        static readonly (string column, string marker, double unit)[] Tracks =
        {
            ("playerLoop", "PlayerLoop", 1e6),
            ("staffTick", "Tick.StaffWorker", 1e6),
            ("think", "Staff.Think", 1e6),
            ("waitSpot", "Staff.WaitSpot", 1e6),
            ("chooseStand", "Staff.ChooseStand", 1e6),
            ("navPath", "Nav.Path", 1e6),
            ("navFlow", "Nav.Flow", 1e6),                                               // Flow 깔기 (구역마다 한 번)
            ("navMove", "Nav.Move", 1e6),
            ("particles", "ParticleSystem.Update", 1e6),                                // 발자국 · 먼지
            ("moveCollect", "ObjectDispatcher.CollectInstancesAndTransforms", 1e6),     // 움직인 트랜스폼을 GPU Resident Drawer에 알림
            ("rendererBounds", "UpdateRendererBoundingVolumes", 1e6),                    // 일꾼 스레드까지 더한 값 — 메인 ms와 견주지 않는다
            ("charAnim", "Tick.CharacterAnimator", 1e6),
            ("animBegin", "PreLateUpdate.DirectorUpdateAnimationBegin", 1e6),
            ("animEnd", "PreLateUpdate.DirectorUpdateAnimationEnd", 1e6),
            ("skinning", "PostLateUpdate.UpdateAllSkinnedMeshes", 1e6),
            ("drawCalls", "Draw Calls Count", 1),
            ("batches", "Batches Count", 1),
            ("gcKB", "GC Allocated In Frame", 1024),
        };

        /// <summary>방식 하나. 알바 전원에게 켜고 끈다. 첫 방식 = 지금 그대로.</summary>
        static readonly (string name, Action<StaffWorker, bool> set)[] Variants =
        {
            ("base", null),
            ("moveOff", (_, on) => StaffNav.Frozen = on),                 // 이동을 막음 = 길찾기 · 몸 옮기기 · 걷는 애니가 빠진 값
            ("managerFlow", (_, on) => StaffNav.Mode = on ? StaffNav.MoveMode.ManagerFlow : StaffNav.MoveMode.AStar), // 구역의 첫 알바만 A*, 나머지는 그가 깐 Flow
            ("boneSkin", SetBoneSkin), // 본 베이킹 (유니폼 idle · walk)
            ("animOff", SetAnimation),                                   // 본 베이킹으로 줄일 수 있는 최대 (CPU 애니)
            ("bodyOff", (w, on) => { SetAnimation(w, on); SetBody(w, on); }), // + 알바를 그리는 몫 전부
        };

        static float measureSeconds = 8f;
        static string onlyScene = "";
        static bool Quick => measureSeconds < QuickBelow;
        static StaffMoveBench running;

        readonly List<double> frame = new(), main = new(), render = new(), gpu = new(), wait = new();
        readonly FrameTiming[] timings = new FrameTiming[8];
        readonly ProfilerRecorder[] recorders = new ProfilerRecorder[Tracks.Length];
        readonly double[] sums = new double[Tracks.Length];
        readonly List<(string name, ProfilerRecorder recorder)> all = new(); // 매니저별 Tick · 플레이어 루프 단계
        double[] allSums;
        readonly float[] states = new float[5]; // 작업 중 · 일하러 가는 중 · 대기하러 가는 중 · 서 있음 · 쉼
        int crew = Workers;
        StaffService staff;
        StaffThinkBudget budget;
        string path;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => running = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            var args = LaunchArguments();
            var at = args.IndexOf(Argument, StringComparison.Ordinal);
            if (at < 0) return;
            var value = args.Substring(at + Argument.Length).Split(' ')[0].TrimStart('=');
            var colon = value.IndexOf(':');
            onlyScene = colon < 0 ? "" : value.Substring(colon + 1);
            if (colon >= 0) value = value.Substring(0, colon);
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && seconds > 0f) measureSeconds = seconds;
            Run();
        }

        static string LaunchArguments()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            return intent.Call<string>("getStringExtra", "unity") ?? "";
#else
            return string.Join(" ", Environment.GetCommandLineArgs());
#endif
        }

        public static void Run()
        {
            if (running != null) return;
            GameSave.DebugBlockSave = true;
            running = new GameObject("StaffMoveBench").AddComponent<StaffMoveBench>();
        }

        IEnumerator Start()
        {
            var giveUp = Time.realtimeSinceStartup + 60f;
            while (DebugServices.Get<GameManager>() == null || FindAnyObjectByType<DebugMenu>() == null)
            {
                if (Time.realtimeSinceStartup > giveUp)
                {
                    Debug.LogError("[StaffBench] Game 씬이 아닙니다 (GameManager · DebugMenu 없음)");
                    Destroy(gameObject);
                    yield break;
                }
                yield return null;
            }
            yield return new WaitForSecondsRealtime(5f); // 세이브 · 튜토리얼 시작이 끝나게

            var gm = DebugServices.Get<GameManager>();
            var menu = FindAnyObjectByType<DebugMenu>();
            var rig = DebugServices.Get<CameraRig>();
            staff = DebugServices.Get<StaffService>();
            budget = DebugServices.Get<StaffThinkBudget>();
            yield return BuildSite(gm, menu);

            // 측정을 흐리는 화면 도구는 끈다
            menu.enabled = false;
            foreach (var hud in FindObjectsByType<PerformanceHUD>(FindObjectsSortMode.None)) hud.gameObject.SetActive(false);
            foreach (var fps in FindObjectsByType<FpsCounter>(FindObjectsSortMode.None)) fps.gameObject.SetActive(false);
            OpenCsv();
            OpenRecorders();

            var controls = gm.Database.Controls;

            var targets = new List<Vector3>();
            var zones = new List<Component>();
            foreach (var slot in FindObjectsByType<Interaction.WorkSlot>(FindObjectsSortMode.InstanceID))
            {
                targets.Add(slot.transform.position);
                zones.Add(slot.GetComponentInParent<Interaction.InteractionZone>());
            }
            var crowdTargets = new List<Vector3>(targets);
            var crowdZones = new List<Component>(zones);
            foreach (var scene in new[] { "idle", "busy", "walk", "crowd", "scale100", "scale200", "scale400" })
            {
                if (onlyScene.Length > 0 && !scene.StartsWith(onlyScene, StringComparison.Ordinal)) continue;
                var scale = scene.StartsWith("scale", StringComparison.Ordinal);
                if (scale)
                {
                    crew = int.Parse(scene.Substring(5));
                    yield return Fill();
                }
                var roam = scale || scene is "walk" or "crowd";
                if (scene == "crowd") KeepDensest(crowdTargets, crowdZones);
                var (goals, goalZones) = scene == "crowd" ? (crowdTargets, crowdZones) : (targets, zones);
                if (roam) foreach (var worker in staff.Workers) worker.DebugRoam(goals, goalZones);
                SetTrucks(gm, scene != "idle");
                yield return new WaitForSecondsRealtime(Quick ? 5f : scene == "idle" ? IdleSettle : scale || scene == "walk" ? WalkSettle : BusySettle);
                var center = Busiest(); // 장면마다 한 번 — 방식끼리 같은 곳을 본다
                for (var round = 0; round < (Quick ? 1 : FullRounds); round++)
                for (var i = 0; i < Variants.Length; i++)
                {
                    var variant = Variants[(i + round) % Variants.Length]; // 도는 순서를 바꿔 앞뒤 차이를 지운다
                    if (scale && variant.name is not ("base" or "managerFlow")) continue;
                    if (scene == "idle" && variant.name is ("moveOff" or "managerFlow" or "boneSkin" or "animOff")) continue; // 서 있기만 하므로 이동은 0, 애니는 다른 장면에서
                    yield return Fill();
                    if (roam) foreach (var worker in staff.Workers) worker.DebugRoam(goals, goalZones); // 새로 채운 알바도
                    foreach (var far in new[] { false, true })
                    {
                        if (scale && !far) continue;
                        rig.LookAt(center, far ? controls.MaxDistance : controls.DefaultDistance);
                        Apply(variant.set, true);
                        yield return new WaitForSecondsRealtime(Quick ? 1f : FullSettle);
                        yield return Measure($"{scene},{(far ? "far" : "near")},{variant.name},{round + 1}");
                        Apply(variant.set, false);
                        yield return null; // 끄고 바로 켜면 CharacterAnimator가 못 알아채 본 베이킹이 꺼진 채 남는다
                    }
                }
            }

            menu.enabled = true;
            FrameLimit.Apply();
            Debug.Log($"[StaffBench] 끝 {path}");
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            foreach (var r in recorders) r.Dispose();
            foreach (var r in all) r.recorder.Dispose();
        }

        /// <summary>최종 형태 · 1배속 · 파트 시계 멈춤 · 늘 근무하는 알바 100명.</summary>
        IEnumerator BuildSite(GameManager gm, DebugMenu menu)
        {
            Application.runInBackground = true;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (Application.isEditor) OptimizationProbe.PrepareStandard(0); // 기기와 같은 품질 설정
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 120; // 모바일의 −1은 30이다
            Random.InitState(1234);
            PartService.AlwaysOpen = true; // 교대 · 정산 창이 뜨지 않게
            gm.SetGameSpeed(1f);

            menu.StartCoroutine(menu.FinalForm(gm));
            SetTrucks(gm, false); // 첫 트럭이 오기 전에 — 할 일 없는 장면부터 잰다
            yield return new WaitForSecondsRealtime(12f);
            DebugServices.Get<Wallet>().Add(1000000); // 파산 · 밀린 일급으로 흐름이 바뀌지 않게
            foreach (var worker in new List<StaffWorker>(staff.Workers)) // 파트마다 나눠 일하는 최종 형태 알바 대신
            {
                worker.Fire();
                if (worker != null) Destroy(worker.gameObject);
            }
            yield return null;
            yield return Fill();
            Debug.Log($"[StaffBench] 준비 끝 — 알바 {staff.Workers.Count}명");
        }

        /// <summary>100명까지 채운다 (그만둔 알바 자리도). 스탯은 모두 보통, 세 파트 모두 근무, 전원 유니폼 (2026-12-29부터 — 본 베이킹이 유니폼만이라. 옛 Before는 절반이 코스튬).</summary>
        IEnumerator Fill()
        {
            while (staff.Workers.Count < crew)
            {
                var role = Roles[staff.Workers.Count % Roles.Length];
                var worker = staff.Spawn(role, new StaffStats(3, 3, 3, 3), costume: false);
                if (worker == null)
                {
                    Debug.LogError("[StaffBench] 알바를 놓을 바닥이 없습니다");
                    yield break;
                }
                for (var p = 1; p <= PartService.PartsPerDay; p++) staff.SetShift(worker, p, true);
                yield return new WaitForSecondsRealtime(0.1f); // 생성 지점에 몰리지 않게
            }
        }

        /// <summary>둘레 10m에 알바가 가장 많은 알바의 자리 — 그리는 비용이 화면에 잡히게.</summary>
        Vector3 Busiest()
        {
            var best = Vector3.zero;
            var most = -1;
            foreach (var worker in staff.Workers)
            {
                var near = 0;
                foreach (var other in staff.Workers) if ((other.transform.position - worker.transform.position).sqrMagnitude < 100f) near++;
                if (near <= most) continue;
                most = near;
                best = worker.transform.position;
            }
            return best;
        }

        /// <summary>둘레 8m에 작업 자리가 가장 많은 곳만 남긴다.</summary>
        static void KeepDensest(List<Vector3> targets, List<Component> zones)
        {
            const float RadiusSqr = 8f * 8f;
            var center = Vector3.zero;
            var most = -1;
            foreach (var a in targets)
            {
                var near = 0;
                foreach (var b in targets) if ((a - b).sqrMagnitude < RadiusSqr) near++;
                if (near <= most) continue;
                most = near;
                center = a;
            }
            for (var i = targets.Count - 1; i >= 0; i--)
            {
                if ((targets[i] - center).sqrMagnitude < RadiusSqr) continue;
                targets.RemoveAt(i);
                zones.RemoveAt(i);
            }
        }

        static void SetTrucks(GameManager gm, bool on)
        {
            var player = gm.Database.Player;
            DebugServices.Get<PlayerUpgrades>().RestoreTrucks(
                new[] { player.OutboundTruckMax[^1], on ? 18 : 0 }, new[] { player.TruckSteps.Length, 4 }); // 켬 = DebugMenu [최종 형태]와 같음
        }

        void Apply(Action<StaffWorker, bool> set, bool on)
        {
            if (set == null) return;
            foreach (var worker in staff.Workers) if (worker != null) set(worker, on);
        }

        static void SetBoneSkin(StaffWorker worker, bool on)
        {
            APC.Visuals.BoneSkin.Enabled = on;
            if (on) return;
            foreach (var skin in worker.GetComponentsInChildren<APC.Visuals.BoneSkin>()) skin.Play(0); // 바로 Animator로 — 다음 방식이 animOff면 구운 채로 굳는다
        }

        static void SetAnimation(StaffWorker worker, bool off)
        {
            if (worker.TryGetComponent<CharacterAnimator>(out var driver)) driver.enabled = !off; // 켜 두면 꺼진 Animator를 매 프레임 찾는다
            foreach (var animator in worker.GetComponentsInChildren<Animator>()) animator.enabled = !off;
        }

        static void SetBody(StaffWorker worker, bool off)
        {
            foreach (var skin in worker.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceRenderingOff = off;
        }

        IEnumerator Measure(string label)
        {
            frame.Clear(); main.Clear(); render.Clear(); gpu.Clear(); wait.Clear();
            Array.Clear(sums, 0, sums.Length);
            Array.Clear(states, 0, states.Length);
            Array.Clear(allSums, 0, allSums.Length);
            int paths = StaffMover.PathRequests, parks = StaffMover.ParkRequests, thinks = budget.TotalThinks, paused = 0, samples = 0, inView = 0;
            int flowTrips = StaffNav.FlowTrips, flowBuilds = StaffNav.FlowBuilds;
            ulong lastStamp = 0;
            var primed = false; // 첫 묶음은 재기 전 프레임이라 버린다
            var start = Time.realtimeSinceStartupAsDouble;
            var nextSample = start;
            while (Time.realtimeSinceStartupAsDouble - start < measureSeconds)
            {
                yield return null;
                frame.Add(Time.unscaledDeltaTime * 1000.0);
                if (Time.timeScale == 0f) paused++;
                for (var i = 0; i < recorders.Length; i++) if (recorders[i].Valid) sums[i] += recorders[i].LastValue;
                for (var i = 0; i < allSums.Length; i++) allSums[i] += all[i].recorder.LastValue;

                FrameTimingManager.CaptureFrameTimings();
                var count = (int)FrameTimingManager.GetLatestTimings((uint)timings.Length, timings);
                var newest = lastStamp;
                for (var i = 0; i < count; i++)
                {
                    var t = timings[i];
                    if (t.frameStartTimestamp <= lastStamp) continue; // 이미 센 프레임
                    newest = Math.Max(newest, t.frameStartTimestamp);
                    if (!primed) continue;
                    main.Add(t.cpuMainThreadFrameTime);
                    render.Add(t.cpuRenderThreadFrameTime);
                    wait.Add(t.cpuMainThreadPresentWaitTime);
                    if (t.gpuFrameTime > 0) gpu.Add(t.gpuFrameTime);
                }
                lastStamp = newest;
                primed |= count > 0;

                if (Time.realtimeSinceStartupAsDouble < nextSample) continue;
                nextSample += 0.5;
                samples++;
                foreach (var worker in staff.Workers)
                {
                    states[StateOf(worker)]++;
                    if (InView(worker.transform.position)) inView++;
                }
            }
            var seconds = Time.realtimeSinceStartupAsDouble - start;

            var row = new StringBuilder(label);
            void Add(double value) => row.Append(',').Append(double.IsNaN(value) ? "NA" : value.ToString("0.###", CultureInfo.InvariantCulture));
            Add(staff.Workers.Count);
            Add(frame.Count);
            Add(paused);
            Add(Mean(frame)); Add(P99(frame));
            Add(Mean(main)); Add(P99(main));
            Add(Mean(wait));
            Add(Mean(render)); Add(P99(render));
            Add(Mean(gpu));
            foreach (var n in states) Add(n / Mathf.Max(1, samples));
            Add((StaffMover.PathRequests - paths) / seconds);
            Add((StaffMover.ParkRequests - parks) / seconds);
            Add((budget.TotalThinks - thinks) / seconds);
            Add((StaffNav.FlowTrips - flowTrips) / seconds);
            Add((StaffNav.FlowBuilds - flowBuilds) / seconds);
            Add((double)inView / Mathf.Max(1, samples));
            for (var i = 0; i < Tracks.Length; i++) Add(recorders[i].Valid ? sums[i] / frame.Count / Tracks[i].unit : double.NaN);
            File.AppendAllText(path, row.Append('\n').ToString());
            Debug.Log($"[StaffBench] {row}");
            WriteTop(label);
        }

        void WriteTop(string label)
        {
            if (all.Count == 0) return;
            var order = new List<int>();
            for (var i = 0; i < all.Count; i++) order.Add(i);
            order.Sort((a, b) => allSums[b].CompareTo(allSums[a]));
            var text = new StringBuilder();
            for (var i = 0; i < Mathf.Min(25, order.Count); i++)
                text.Append(label).Append(',').Append(all[order[i]].name).Append(',')
                    .Append((allSums[order[i]] / frame.Count / 1e6).ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
            File.AppendAllText(path.Replace(".csv", "-top.csv"), text.ToString());
        }

        static bool IsTop(string name)
        {
            if (name is "GC.Collect" or "WaitForTargetFPS" or "Gfx.WaitForPresentOnGfxThread" or "GUI.Repaint" or "Canvas.SendWillRenderCanvases") return true;
            foreach (var head in new[] { "Tick.", "Initialization.", "EarlyUpdate.", "FixedUpdate.", "PreUpdate.", "Update.", "PreLateUpdate.", "PostLateUpdate." })
                if (name.StartsWith(head, StringComparison.Ordinal)) return true;
            return false;
        }

        static bool InView(Vector3 at)
        {
            var p = Camera.main.WorldToViewportPoint(at);
            return p.z > 0f && p.x is > 0f and < 1f && p.y is > 0f and < 1f;
        }

        static int StateOf(StaffWorker worker) => worker.State switch
        {
            StaffWorker.Phase.Working => 0,
            StaffWorker.Phase.Moving => worker.Parking ? 2 : 1,
            StaffWorker.Phase.Resting => 4,
            _ => 3,
        };

        static double Mean(List<double> values)
        {
            if (values.Count == 0) return double.NaN;
            var sum = 0.0;
            foreach (var v in values) sum += v;
            return sum / values.Count;
        }

        /// <summary>느린 1%의 경계. 값을 정렬해 둔다.</summary>
        static double P99(List<double> values)
        {
            if (values.Count == 0) return double.NaN;
            values.Sort();
            return values[Mathf.CeilToInt(values.Count * 0.99f) - 1];
        }

        void OpenCsv()
        {
            var folder = Path.Combine(Application.persistentDataPath, "StaffBench");
            Directory.CreateDirectory(folder);
            path = Path.Combine(folder, DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
            var columns = "scene,view,variant,round,workers,frames,paused,frameMs,frameP99,mainMs,mainP99,presentWait,renderMs,renderP99,gpuMs,"
                + "working,toWork,toWait,standing,resting,paths/s,parks/s,thinks/s,flowTrips/s,flowBuilds/s,inView";
            foreach (var t in Tracks) columns += "," + t.column;
            var device = $"# {SystemInfo.deviceModel} · {SystemInfo.operatingSystem} · RAM {SystemInfo.systemMemorySize}MB · {SystemInfo.graphicsDeviceType} · {Screen.width}x{Screen.height}"
                + $" · 저사양 {Visuals.GraphicsTier.Low} · {(Application.isEditor ? "에디터" : Debug.isDebugBuild ? "개발" : "릴리즈")} · {measureSeconds}초";
            File.WriteAllText(path, $"{device}\n{columns}\n");
            Debug.Log($"[StaffBench] {device}");
            Debug.Log($"[StaffBench] {columns}");
        }

        void OpenRecorders()
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (var handle in handles)
            {
                var found = ProfilerRecorderHandle.GetDescription(handle);
                var i = Array.FindIndex(Tracks, t => t.marker == found.Name);
                if (i >= 0 && !recorders[i].Valid) recorders[i] = ProfilerRecorder.StartNew(found.Category, found.Name);
                if (found.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds && IsTop(found.Name)) all.Add((found.Name, ProfilerRecorder.StartNew(found.Category, found.Name)));
            }
            allSums = new double[all.Count];
        }
    }
}
