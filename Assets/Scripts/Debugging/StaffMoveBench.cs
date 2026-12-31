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
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

namespace APC.Debugging
{
    /// <summary>
    /// 알바 이동 방식 비교 (2026-12-28): 최종 형태 맵 · 알바 100명에서 방식을 번갈아 켜며 잰다. 에디터와 기기에서 같은 코드.
    /// 시작 = 디버그 메뉴 버튼, 또는 실행 인자 `-staffbench`(측정 초를 바꾸려면 `-staffbench=20`, 5보다 짧으면 1분짜리 동작 확인. 장면을 고르려면 `-staffbench=8:fixed,empty`).
    /// 기기: `adb shell am start -n 앱ID/액티비티 -e unity -staffbench`.
    /// 장면 = idle(트럭이 없어 할 일 없음) → busy(트럭 최대) → walk(100명이 맵 전체를 쉬지 않고 걷기) → crowd(한곳에 모여 걷기 — 알바가 화면에 많이 잡혀 그리는 비용까지 보임) → fixed(100명이 한곳에 제자리 — `Toggles`를 하나씩 끄며 잼) → outline(〃, 가려진 알바 흰 테두리만 나눠서) → empty(알바 0명. fixed − empty = 서 있는 알바 몫) → mixed → scale100 · 200 · 400(알바를 늘리며 A*와 Flow만, 줌아웃만), 화면 = near(기본 거리) · far(최대 줌아웃).
    /// 이동에 드는 몫 = walk 장면의 base − moveOff. fixed · outline · empty는 최대 줌아웃만, 플레이어는 건물 옆을 계속 걷는다.
    /// `active` 열(실제로 켜진 알바)이 `workers`와 다르면 그 줄은 버린다.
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
            ("physics", "FixedUpdate.PhysicsFixedUpdate", 1e6),
            ("playerMove", "Player.Move", 1e6),
            ("syncTransforms", "Bench.SyncTransforms", 1e6),                            // physicsOff에서만
            ("decalFill", "DecalBatch.Fill", 1e6),
            ("cutoutGather", "Cutout.Gather", 1e6),
            ("cutoutCheck", "Cutout.Check", 1e6),
            ("zoneRects", "Zone.Rects", 1e6),
            ("zoneFind", "Zone.Find", 1e6),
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
            ("animator", SetAnimator), // 본 베이킹 전 (Animator + 스킨 메시)
            ("bodyOff", SetBody), // 알바를 그리는 몫 전부
        };

        /// <summary>fixed 장면에서 하나씩 끄는 것. 끄고, 되돌리는 일을 돌려준다.</summary>
        static readonly (string name, Func<StaffMoveBench, Action> off)[] Toggles =
        {
            ("base", null),
            ("decalOff", _ => DecalsOff()),
            ("ringBlock", _ => RingBlock()), // 원판 렌더러를 GPU Resident Drawer에서만 뺀다
            ("physicsOff", b => b.PhysicsOff()),
            ("obstacleOff", _ => Hide<UnityEngine.AI.NavMeshObstacle>(o => o.enabled, (o, on) => o.enabled = on)),
            ("cutoutOff", _ => Hide<Visuals.WallCutout>(c => c.enabled, (c, on) => c.enabled = on)),
            ("grdOff", _ => DrawerOff()),
            ("outlineOff", _ => HiddenOutlineOff()),
            ("tagOff", _ => Hide<Canvas>(c => c.enabled && c.isRootCanvas && c.renderMode == RenderMode.WorldSpace, (c, on) => c.enabled = on)
                + Hide<SpriteRenderer>(r => !r.forceRenderingOff, (r, on) => r.forceRenderingOff = !on)), // 머리 위 표시 · 보관 게이지
            ("textOff", _ => Hide<TMPro.TextMeshPro>(t => !t.renderer.forceRenderingOff, (t, on) => t.renderer.forceRenderingOff = !on)),
            ("canvasOff", _ => Hide<Canvas>(c => c.enabled && c.isRootCanvas && c.renderMode != RenderMode.WorldSpace, (c, on) => c.enabled = on)),
            // GPU를 기다리는지 가린다: 해상도만 낮춰도 빨라지면 GPU가 병목이라, 스크립트를 줄여도 프레임은 그대로다
            ("halfRes", _ => HalfResolution()),
            ("outline+scripts", b => HiddenOutlineOff() + DecalsOff() + b.PhysicsOff() + Hide<Visuals.WallCutout>(c => c.enabled, (c, on) => c.enabled = on)),
            ("outline+grd", _ => HiddenOutlineOff() + DrawerOff()),
        };

        /// <summary>outline 장면: 가려진 알바 흰 테두리 비용을 나눠 잰다.</summary>
        static readonly (string name, Func<StaffMoveBench, Action> off)[] OutlineToggles =
        {
            ("base", null),
            ("outlineOff", _ => HiddenOutlineOff()),
            ("maskOnly", _ => HiddenOutline(Visuals.OutlinePasses.HiddenDraw.MaskOnly)),
            ("lineOnly", _ => HiddenOutline(Visuals.OutlinePasses.HiddenDraw.LineOnly)),
            ("empty", _ => HiddenOutline(Visuals.OutlinePasses.HiddenDraw.Empty)), // 패스를 넣는 것만으로 드는 값
            ("quarter", b => b.OutlineQuarter()), // 넷 중 한 명만 = 가려진 알바만 그릴 때의 어림값
        };

        static readonly ProfilerMarker SyncMarker = new("Bench.SyncTransforms");
        const float WalkTurn = 4f; // 플레이어가 한 바퀴 도는 시간 (초)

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
        Action undo;             // 지금 꺼 둔 Toggles 되돌리기 (Play를 중간에 꺼도 렌더 에셋이 남지 않게 OnDestroy에서도)
        bool syncEachFrame;
        PlayerMover walker;
        Vector3 walkFrom;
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
            foreach (var scene in new[] { "idle", "busy", "walk", "crowd", "fixed", "outline", "empty", "mixed", "scale100", "scale200", "scale400" })
            {
                if (!Array.Exists(onlyScene.Split(','), s => scene.StartsWith(s, StringComparison.Ordinal))) continue; // 빈 글자 = 전부
                var scale = scene.StartsWith("scale", StringComparison.Ordinal);
                var still = scene is "fixed" or "outline" or "empty";
                crew = scale ? int.Parse(scene.Substring(5)) : scene == "empty" ? 0 : Workers;
                if (crew == 0) yield return Dismiss();
                yield return Fill();
                var gathered = still || scene is "crowd" or "mixed";
                var roam = scale || gathered || scene == "walk";
                if (gathered) KeepDensest(crowdTargets, crowdZones);
                var (goals, goalZones) = gathered ? (crowdTargets, crowdZones) : (targets, zones);
                if (scene == "mixed") Mix();
                if (roam) foreach (var worker in staff.Workers) worker.DebugRoam(goals, goalZones);
                else foreach (var worker in staff.Workers) worker.DebugShow(); // 성 맵: 대포를 기다리지 않게 (idle · busy)
                SetTrucks(gm, scene != "idle");
                yield return new WaitForSecondsRealtime(Quick ? 5f : scene == "idle" ? IdleSettle : scale || still || scene == "walk" ? WalkSettle : BusySettle);
                if (still)
                {
                    yield return MeasureStill(scene, Center(crowdTargets), rig, controls.MaxDistance, goals, goalZones);
                    continue;
                }
                var center = Busiest(); // 장면마다 한 번 — 방식끼리 같은 곳을 본다
                for (var round = 0; round < (Quick ? 1 : FullRounds); round++)
                for (var i = 0; i < Variants.Length; i++)
                {
                    var variant = Variants[(i + round) % Variants.Length]; // 도는 순서를 바꿔 앞뒤 차이를 지운다
                    if (scale && variant.name is not ("base" or "managerFlow")) continue;
                    if (scene == "idle" && variant.name is ("moveOff" or "managerFlow" or "animator")) continue; // 서 있기만 하므로 이동은 0, 애니는 다른 장면에서
                    yield return Fill();
                    foreach (var worker in staff.Workers) // 새로 채운 알바도
                        if (roam) worker.DebugRoam(goals, goalZones);
                        else worker.DebugShow();
                    foreach (var far in new[] { false, true })
                    {
                        if (scale && !far) continue;
                        rig.LookAt(center, far ? controls.MaxDistance : controls.DefaultDistance);
                        Apply(variant.set, true);
                        yield return new WaitForSecondsRealtime(Quick ? 1f : FullSettle);
                        yield return Measure($"{scene},{(far ? "far" : "near")},{variant.name},{round + 1}");
                        Apply(variant.set, false);
                        yield return null; // 갈아입은 옛 렌더러가 지워지게
                    }
                }
            }

            menu.enabled = true;
            FrameLimit.Apply();
            Debug.Log($"[StaffBench] 끝 {path}");
            Destroy(gameObject);
        }

        /// <summary>fixed · outline · empty: 알바를 제자리에 세우고 `Toggles`(outline은 `OutlineToggles`)를 하나씩 끄며 잰다 (empty는 base만).</summary>
        IEnumerator MeasureStill(string scene, Vector3 center, CameraRig rig, float distance, List<Vector3> goals, List<Component> goalZones)
        {
            StaffNav.Frozen = true;
            walker = FindAnyObjectByType<PlayerMover>();
            walkFrom = Nearest(goals, center);
            var toggles = scene == "outline" ? OutlineToggles : Toggles;
            var count = scene == "empty" ? 1 : toggles.Length;
            for (var round = 0; round < (Quick ? 1 : FullRounds); round++)
            for (var i = 0; i < count; i++)
            {
                var (name, off) = toggles[(i + round) % count]; // 도는 순서를 바꿔 앞뒤 차이를 지운다
                yield return Fill();
                foreach (var worker in staff.Workers) worker.DebugRoam(goals, goalZones);
                rig.LookAt(center, distance);
                if (walker != null) walker.Teleport(new Vector3(walkFrom.x, walker.transform.position.y, walkFrom.z), walker.transform.rotation);
                undo = off?.Invoke(this);
                yield return new WaitForSecondsRealtime(Quick ? 1f : FullSettle);
                yield return Measure($"{scene},far,{name},{round + 1}");
                if (scene == "outline" && name == "base") LogHidden();
                Restore();
                yield return null;
            }
            if (walker != null) walker.DebugInput = null;
            walker = null;
            StaffNav.Frozen = false;
        }

        void Update()
        {
            if (walker != null)
            {
                var angle = Time.time * Mathf.PI * 2f / WalkTurn;
                walker.DebugInput = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            if (!syncEachFrame) return;
            using var _ = SyncMarker.Auto();
            Physics.SyncTransforms(); // 물리를 끄면 이동 직전에 부를 값 (계획 2단계)
        }

        void Restore()
        {
            undo?.Invoke();
            undo = null;
        }

        static Vector3 Center(List<Vector3> points)
        {
            var sum = Vector3.zero;
            foreach (var p in points) sum += p;
            return sum / Mathf.Max(1, points.Count);
        }

        static Vector3 Nearest(List<Vector3> points, Vector3 to)
        {
            var best = to;
            var least = float.MaxValue;
            foreach (var p in points)
            {
                var d = (p - to).sqrMagnitude;
                if (d >= least) continue;
                least = d;
                best = p;
            }
            return best;
        }

        /// <summary>지금 켜진 T를 모두 끄고, 끈 것만 다시 켜는 일을 돌려준다.</summary>
        static Action Hide<T>(Predicate<T> isOn, Action<T, bool> set) where T : Component
        {
            var hidden = Array.FindAll(FindObjectsByType<T>(FindObjectsSortMode.None), isOn);
            foreach (var one in hidden) set(one, false);
            return () => { foreach (var one in hidden) if (one != null) set(one, true); };
        }

        static Action DecalsOff()
        {
            var batch = FindAnyObjectByType<Visuals.DecalBatch>();
            if (batch == null) return null;
            batch.enabled = false;
            foreach (var r in batch.GetComponentsInChildren<Renderer>()) r.enabled = false;
            return () => { if (batch != null) batch.enabled = true; }; // 렌더러는 다음 LateUpdate가 켠다
        }

        static Action RingBlock()
        {
            var batch = FindAnyObjectByType<Visuals.DecalBatch>();
            var ring = batch != null ? Array.Find(batch.GetComponentsInChildren<Renderer>(true), r => r.name == "RoleRings") : null;
            if (ring == null) return null;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", ring.sharedMaterial.GetColor("_BaseColor"));
            ring.SetPropertyBlock(block);
            return () => { if (ring != null) ring.SetPropertyBlock(null); };
        }

        Action PhysicsOff()
        {
            var mode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            syncEachFrame = true;
            return () =>
            {
                Physics.simulationMode = mode;
                syncEachFrame = false;
            };
        }

        static Action HiddenOutlineOff() => HiddenOutline(Visuals.OutlinePasses.HiddenDraw.Off);

        static Action HiddenOutline(Visuals.OutlinePasses.HiddenDraw draw)
        {
            Visuals.OutlinePasses.Hidden = draw;
            return () => Visuals.OutlinePasses.Hidden = Visuals.OutlinePasses.HiddenDraw.All;
        }

        static Renderer Body(StaffWorker worker) => worker.GetComponentInChildren<Visuals.BoneSkin>().GetComponent<Renderer>();

        /// <summary>넷 중 셋은 테두리 두 패스를 끈 재질 사본으로 바꾼다. 사본은 원본마다 하나 — 인스턴싱으로 묶이게.</summary>
        Action OutlineQuarter()
        {
            var copies = new Dictionary<Material, Material>();
            Action back = null;
            for (var i = 0; i < staff.Workers.Count; i++)
            {
                if ((i + i / 4) % 4 == 0) continue; // 직무가 넷씩 돌아가므로 고르게 섞는다
                var body = Body(staff.Workers[i]);
                var own = body.sharedMaterials;
                body.sharedMaterials = Array.ConvertAll(own, source =>
                {
                    if (copies.TryGetValue(source, out var copy)) return copy;
                    copy = new Material(source);
                    copy.SetShaderPassEnabled("OutlineHiddenMask", false);
                    copy.SetShaderPassEnabled("OutlineHidden", false);
                    return copies[source] = copy;
                });
                back += () => { if (body != null) body.sharedMaterials = own; };
            }
            back += () => { foreach (var copy in copies.Values) Destroy(copy); };
            return back;
        }

        /// <summary>몸 가운데로 쏜 선이 1m보다 앞에서 막힌 알바 수. 충돌체만 보므로 어림값이다.</summary>
        void LogHidden()
        {
            var eye = Camera.main.transform.position;
            int shown = 0, hidden = 0;
            long vertices = 0;
            foreach (var worker in staff.Workers)
            {
                var body = Body(worker);
                vertices += body.GetComponent<MeshFilter>().sharedMesh.vertexCount;
                if (!InView(body.bounds.center)) continue;
                shown++;
                var to = body.bounds.center - eye;
                var hits = Physics.RaycastAll(eye, to.normalized, to.magnitude - 1f, ~0, QueryTriggerInteraction.Ignore); // 1m = APC/Toon HIDDEN_GAP
                if (Array.Exists(hits, h => h.collider.GetComponentInParent<StaffWorker>() == null)) hidden++;
            }
            Debug.Log($"[StaffBench] 화면 안 {shown}명 중 가려진 알바 약 {hidden}명 · 몸 정점 합 {vertices}");
        }

        static Action HalfResolution()
        {
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset) return null;
            var scale = asset.renderScale;
            asset.renderScale = scale * 0.5f;
            return () => asset.renderScale = scale;
        }

        /// <summary>에셋 값이라 에디터에서는 꼭 되돌려야 한다.</summary>
        static Action DrawerOff()
        {
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset) return null;
            var mode = asset.gpuResidentDrawerMode;
            asset.gpuResidentDrawerMode = GPUResidentDrawerMode.Disabled;
            return () => asset.gpuResidentDrawerMode = mode;
        }

        void OnDestroy()
        {
            Restore();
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

            if (FindFirstObjectByType<UI.StartScreen>() is { } screen) screen.Enter(); // 새 물류센터의 시작 화면이 카메라를 잡고 있다
            menu.StartCoroutine(menu.FinalForm(gm));
            SetTrucks(gm, false); // 첫 트럭이 오기 전에 — 할 일 없는 장면부터 잰다
            yield return new WaitForSecondsRealtime(12f);
            DebugServices.Get<Wallet>().Add(1000000); // 파산 · 밀린 일급으로 흐름이 바뀌지 않게
            yield return Dismiss(); // 파트마다 나눠 일하는 최종 형태 알바 대신
            yield return Fill();
            Debug.Log($"[StaffBench] 준비 끝 — 알바 {staff.Workers.Count}명");
        }

        IEnumerator Dismiss()
        {
            foreach (var worker in new List<StaffWorker>(staff.Workers))
            {
                worker.Fire();
                if (worker != null) Destroy(worker.gameObject);
            }
            yield return null;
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

        static void SetAnimator(StaffWorker worker, bool on)
        {
            APC.Visuals.BoneSkin.Enabled = !on;
            worker.DebugRewear();
        }

        static void SetBody(StaffWorker worker, bool off) => Body(worker).forceRenderingOff = off;

        /// <summary>실제 게임에 가깝게: 절반은 코스튬, 절반은 상자를 든 자세.</summary>
        void Mix()
        {
            for (var i = 0; i < staff.Workers.Count; i++)
            {
                if (i % 2 == 0) staff.Workers[i].DebugWear(1 + i / 2 % 13);
                staff.Workers[i].GetComponent<CharacterAnimator>().UseCarrying = i % 4 < 2;
            }
        }

        IEnumerator Measure(string label)
        {
            frame.Clear(); main.Clear(); render.Clear(); gpu.Clear(); wait.Clear();
            Array.Clear(sums, 0, sums.Length);
            Array.Clear(states, 0, states.Length);
            Array.Clear(allSums, 0, allSums.Length);
            int paths = StaffMover.PathRequests, parks = StaffMover.ParkRequests, thinks = budget.TotalThinks, paused = 0, samples = 0, inView = 0, active = 0;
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
                    if (!worker.isActiveAndEnabled) continue;
                    active++;
                    states[StateOf(worker)]++;
                    if (InView(worker.transform.position)) inView++;
                }
            }
            var seconds = Time.realtimeSinceStartupAsDouble - start;

            var row = new StringBuilder(label);
            void Add(double value) => row.Append(',').Append(double.IsNaN(value) ? "NA" : value.ToString("0.###", CultureInfo.InvariantCulture));
            Add(staff.Workers.Count);
            var shown = (double)active / Mathf.Max(1, samples);
            Add(shown);
            if (shown < crew) Debug.LogWarning($"[StaffBench] 켜진 알바 {shown:0.#}명 / {crew}명 — 이 줄은 버린다: {label}");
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
            if (name is "Semaphore.WaitForSignal" || name.StartsWith("Gfx.Wait", StringComparison.Ordinal)) return true; // 렌더 스레드 · GPU 기다림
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
            var columns = "scene,view,variant,round,workers,active,frames,paused,frameMs,frameP99,mainMs,mainP99,presentWait,renderMs,renderP99,gpuMs,"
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
