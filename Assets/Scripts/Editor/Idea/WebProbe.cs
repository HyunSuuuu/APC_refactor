using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using APC.Core;
using APC.Data;
using APC.Debugging;
using APC.Economy;
using APC.Interaction;
using APC.Logistics;
using APC.Orders;
using APC.Site;
using APC.Staff;
using APC.UI;
using APC.Workshop;
using R3;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace APC.EditorTools
{
    /// <summary>
    /// 성 맵 작업장 자동 검사 (NewGame Play): 냉장고 · 온장고 열기, 작업대 놓기 · 옮기기 · 빼기, 상자 → 재료 → 조합 → 상차, 퇴근 없는 알바, 교육을 돌리고 항목마다 통과 / 실패를 적는다.
    /// 배치 실행: `-executeMethod APC.EditorTools.WebProbe.Batch -ideaTest Place|Flow|Grow|Stay|Train|Hud|Hand|Stats|Rate|Final|Cycle|Fun|FunDay|PlainDay|Shots|Layout|Report -ideaShots 폴더` (그래픽 켬, -quit 없이). 쉼표로 이으면 Play를 새로 켜며 차례로 돈다. 끝나면 스스로 닫고 실패 수를 돌려준다.
    /// 열려 있는 에디터에서는 `Begin("Place,Flow", 폴더)` — 끝나면 Play만 멈추고, 결과는 콘솔 `[WebProbe]`.
    /// </summary>
    static partial class WebProbe
    {
        const string Key = "WebProbe", ShotKey = "WebProbeShots";

        static readonly StringBuilder report = new();
        static readonly List<string> errors = new();
        static int failed;
        static float speed = 1f;

        static T Get<T>() where T : class => DebugServices.Get<T>();
        static StaffService Staff => Get<StaffService>();
        static WorkshopService Workshop => Get<WorkshopService>();
        static SiteExpansion Site => Get<SiteExpansion>();
        static PartService Parts => Get<PartService>();
        static Characters.PlayerMover Player => Get<Characters.PlayerMover>();
        static Interactor Hands => Player.GetComponentInChildren<Interactor>();

        static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string name, string normal) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : normal;
            Begin(Arg("-ideaTest", "Flow"), Arg("-ideaShots", ""));
        }

        internal static bool Batched => Array.IndexOf(Environment.GetCommandLineArgs(), "-ideaTest") >= 0;

        static void Begin(string tests, string shots)
        {
            SessionState.SetString(Key, tests);
            SessionState.SetString(ShotKey, shots);
            SessionState.SetInt(Key + "Failed", 0);
            EditorSceneManager.OpenScene("Assets/Scenes/NewGame.unity");
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Resume()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(Key, ""))) return;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode) Run(SessionState.GetString(Key, "").Split(',')[0]);
                else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetString(Key, "").Length > 0) EditorApplication.update += Next;
            };
            Application.logMessageReceived += Watch;
        }

        /// <summary>다음 검사로. 에디터가 뒤에 있으면 delayCall은 돌지 않아서 update를 쓴다.</summary>
        internal static void Next()
        {
            EditorApplication.update -= Next;
            EditorApplication.EnterPlaymode();
        }

        /// <summary>검사 동안 게임 화면만 크게 — Hierarchy 창이 보이면 오브젝트가 바뀔 때마다 에디터가 20 ~ 700ms씩 멈춰 측정이 흔들린다 (Optimization 4장).</summary>
        internal static void OnlyGame(bool on)
        {
            var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (Batched || Resources.FindObjectsOfTypeAll(type).FirstOrDefault() is not EditorWindow view || view.maximized == on) return;
            view.maximized = on;
        }

        static void Watch(string text, string stack, LogType type)
        {
            if ((type is LogType.Error or LogType.Exception or LogType.Assert) && !stack.Contains("UnityEditor.Search")) errors.Add($"{text}\n{stack}");
        }

        static async void Run(string name)
        {
            report.Clear();
            failed = 0;
            try
            {
                GameSave.DebugBlockSave = true;
                OnlyGame(true);
                await Awaitable.WaitForSecondsAsync(3f); // 시작 배치 · 대포가 선 뒤
                Get<Wallet>().Add(200000);
                await (name switch { "Shots" => Shots(), "Layout" => Layout(), "Final" => Final(), "Stay" => Stay(), "Grow" => GrowTest(), "Place" => PlaceTest(), "Train" => Train(), "Hud" => Hud(), "Cycle" => Cycle(), "Report" => Report(), "Hand" => Hand(), "Rate" => Rate(), "Stats" => StatsTest(), "Floor" => FloorLines(), "Fun" => FunTest(), "FunDay" => FunDay(true), "PlainDay" => FunDay(false), "Thief" => ThiefTest(), "FunBig" => FunBig(), _ => Flow() });
            }
            catch (Exception e)
            {
                Check(false, $"검사가 멈춤: {e}");
            }
            Check(errors.Count == 0, $"오류 · 예외 {errors.Count}건{(errors.Count > 0 ? "\n" + string.Join("\n", errors.Take(3)) : "")}");
            Debug.Log($"[WebProbe] {name} 끝 — {(failed == 0 ? "모두 통과" : $"{failed}건 실패")}\n{report}");
            Application.logMessageReceived -= Watch;
            OnlyGame(false);
            failed += SessionState.GetInt(Key + "Failed", 0);
            SessionState.SetInt(Key + "Failed", failed);
            var left = SessionState.GetString(Key, "").Split(',').Skip(1).ToArray();
            SessionState.SetString(Key, string.Join(',', left));
            if (left.Length == 0 && Batched) EditorApplication.Exit(failed);
            else EditorApplication.ExitPlaymode();
        }

        static void Check(bool ok, string what)
        {
            if (!ok)
            {
                failed++;
                Debug.Log($"[WebProbe] 실패 · {what}"); // 끝까지 못 가도 로그에 남게
            }
            report.AppendLine($"{(ok ? "통과" : "실패")} · {what}");
        }

        static void Note(string what) => report.AppendLine($"기록 · {what}");

        // ── 기다리기 ─────────────────────────────

        static async Awaitable Frame()
        {
            await Awaitable.NextFrameAsync();
            if (!EditorApplication.isPlaying) throw new OperationCanceledException("Play가 끝남");
            Parts.Confirm(); // 하루가 끝나면 영수증을 바로 확인
            var game = Get<GameManager>();
            if (!Mathf.Approximately(game.GameSpeed.CurrentValue, speed)) game.SetGameSpeed(speed);
        }

        /// <summary>조건이 될 때까지. 실제 seconds초를 넘으면 false.</summary>
        static async Awaitable<bool> Until(Func<bool> done, float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) return false;
                await Frame();
            }
            return true;
        }

        static async Awaitable Pass(float seconds, Action tick = null)
        {
            var end = Time.time + seconds;
            var limit = Time.realtimeSinceStartup + seconds + 20f;
            while (Time.time < end)
            {
                if (Time.realtimeSinceStartup > limit) throw new TimeoutException($"게임 시간이 멈춤 (timeScale {Time.timeScale}, 배치 화면 {Placer.IsActive})");
                await Frame();
                tick?.Invoke();
            }
        }

        // ── 준비 ─────────────────────────────

        static AnnexLandmark Annex(CargoBranch branch) => Object.FindObjectsByType<AnnexLandmark>(FindObjectsSortMode.None).FirstOrDefault(a => a.GetComponent<LandmarkSorter>().Branch == branch);
        static StationWeb Web(CargoBranch branch) => Object.FindObjectsByType<StationWeb>(FindObjectsSortMode.None).FirstOrDefault(w => w.Branch == branch);

        static ObjectPlacer Placer => Get<ObjectPlacer>();
        static IObjectPlacing Placing => Placer;

        static async Awaitable Real(float seconds) => await Until(() => false, seconds); // 배치 화면은 게임을 멈춘다 — 실제 시간으로

        /// <summary>돈 없이 열고, 배치 화면은 닫고, 공짜 작업대 둘을 가까운 자리에 놓는다.</summary>
        static async Awaitable<StationWeb> OpenShop(CargoBranch branch)
        {
            var annex = Annex(branch);
            Unlock(annex);
            await Until(() => Placer.IsActive, 10f);
            Placer.End();
            var web = Web(branch);
            web.AutoPlace(StationKind.Open);
            web.AutoPlace(StationKind.Pack);
            await Pass(0.5f);
            return web;
        }

        static void Unlock(AnnexLandmark annex)
        {
            annex.Unlock();
            foreach (var pad in annex.GetComponentsInChildren<PurchasePad>()) Object.Destroy(pad.gameObject); // 돈으로 사지 않았으니 [열기] 발판이 남는다
        }

        static Workstation Bench(StationWeb web, StationKind kind) => web.Benches.First(b => b.Kind == kind);

        /// <summary>그 단계까지 성을 키운다 (돈 없이).</summary>
        static async Awaitable Stage(int stage)
        {
            while (Site.Stage.CurrentValue < stage)
            {
                Site.Expand();
                await Pass(0.5f);
            }
            await Pass(2f); // 새 건물의 Start · 커지는 연출 뒤
        }

        static async Awaitable Hire(int unload, int sort, int pick, params StationWeb[] webs)
        {
            Staff.SetHeadcount(StaffRole.Unload, unload);
            Staff.SetHeadcount(StaffRole.Sort, sort);
            Staff.SetHeadcount(StaffRole.Pick, pick);
            foreach (var web in webs) Staff.SetHeadcount(StaffRole.Fresh, Staff.WebSlots, web);
            await Until(() => Staff.Workers.All(w => w.gameObject.activeInHierarchy), 60f);
        }

        static string State(StationWeb web)
        {
            var line = web.Line;
            var stations = string.Join(" ", web.Benches.Select(s => $"{s.Kind}{s.Made}({s.Block})"));
            var stock = string.Join(" ", line.goods.Concat(line.packs).Append(line.packBox).Append(line.product).Distinct().Select(i => $"{i.Id}{Workshop.Stock(i)}"));
            var people = string.Join(" ", Staff.Workers.Where(w => w.Web == web).GroupBy(w => w.State).Select(g => $"{g.Key}{g.Count()}"));
            return $"{web.DisplayName}: 투입구 {web.Intake.Stored} · 가운데 {web.Hub.Made}({web.Hub.Block}) · {stations} · 재고 {stock} · 알바 {people}";
        }

        // ── 흐름 ─────────────────────────────

        /// <summary>2단계: 큰 냉장고만 열고 공짜 작업대 2대로 상자가 재료 → 냉동식품 → 상차까지 가는가.</summary>
        static async Awaitable Flow()
        {
            speed = 4f;
            await Stage(2);
            var annex = Annex(CargoBranch.Cold);
            var web = Web(CargoBranch.Cold);
            Check(annex != null && web != null, "2단계에 큰 냉장고가 섰다");
            Check(!web.Opened && !annex.Unlocked, "사기 전엔 닫혀 있다");
            await OpenShop(CargoBranch.Cold);
            Check(web.Opened && web.BenchCount == 2 && web.Waiting == 0, $"열면 받는 작업대 {web.BenchCount}대 (개봉대 · 조합대)");
            Check(web.Line != null && web.Line.product != null, $"만드는 것: {web.Line?.product?.DisplayName}");
            var product = web.Line.product;
            var sent = 0;
            using var orders = Get<OrderService>().OnRemoved.Subscribe(order => { foreach (var line in order.Lines) if (line.Item == product) sent += line.Loaded; });
            await Hire(Staff.SlotCount(StaffRole.Unload), Staff.SlotCount(StaffRole.Sort), Staff.SlotCount(StaffRole.Pick), web);
            Check(Staff.CountWeb(web) == Staff.WebSlots, $"작업대 알바 {Staff.CountWeb(web)}명 (자리 {Staff.WebSlots})");
            var began = Time.time;
            float first = -1f;
            Workstation open = Bench(web, StationKind.Open), pack = Bench(web, StationKind.Pack);
            for (var i = 0; i < 10 && (i < 3 || sent == 0); i++) // 트럭은 10개를 채워야 떠난다 — 기본 트럭으로는 분당 3개쯤이라 4분 넘게 걸리기도 한다
            {
                await Pass(45f, () => { if (first < 0f && pack.Made > 0) first = Time.time - began; });
                Note($"{Time.time - began:0}초 · 보냄 {sent} · {State(web)}");
            }
            Check(open.Made > 0, $"개봉대가 뜯은 팩 {open.Made}개");
            Check(web.Hub.Made > 0, $"큰 냉장고가 얼린 팩 {web.Hub.Made}개");
            Check(pack.Made > 0, $"조합대가 만든 {product.DisplayName} {pack.Made}개 (첫 것 {first:0}초)");
            Check(sent > 0, $"트럭에 실어 보낸 {product.DisplayName} {sent}개 ({Time.time - began:0}초)");
            Check(Staff.Workers.Where(w => w.Web == web).All(w => web.Land.Contains(new Vector2(w.transform.position.x, w.transform.position.z))), "작업대 알바는 작업장 땅 안에 있다");
            await Shot("flow-cold");
        }

        // ── 작업대를 발판으로 사기 ─────────────────────────────

        static PurchasePad PadIn(Component root, string title) => root.GetComponentsInChildren<PurchasePad>().FirstOrDefault(p => p.isActiveAndEnabled && p.GetComponentsInChildren<TMPro.TMP_Text>(true).Any(t => t.text.Contains(title)));

        static async Awaitable<bool> Buy(Func<PurchasePad> find, float seconds)
        {
            PurchasePad pad = null;
            if (!await Until(() => (pad = find()) != null, seconds)) return false;
            var at = pad.transform.position;
            at.y = Player.transform.position.y;
            Player.Teleport(at, Player.transform.rotation);
            var ok = await Until(() => pad == null || pad.Remaining <= 0, seconds);
            Player.Teleport(CastleStages.PlayerStart, Player.transform.rotation); // 비켜야 다음 발판이 나온다
            return ok;
        }

        static async Awaitable GrowTest()
        {
            speed = 3f;
            await Stage(2);
            var annex = Annex(CargoBranch.Cold);
            var web = Web(CargoBranch.Cold);
            var wallet = Get<Wallet>();
            var cash = wallet.Cash.CurrentValue;
            Check(await Buy(() => PadIn(annex, "열기"), 20f) && await Until(() => web.Opened, 5f), $"발판에 돈을 내고 냉장고 열기 (₩{cash - wallet.Cash.CurrentValue})");
            Check(await PlaceAll() && web.BenchCount == 2, $"배치 화면이 저절로 열리고, 제안된 자리에 [확인]만 눌러도 {web.BenchCount}대가 놓인다");
            foreach (var name in new[] { "조합대", "개봉대", "조합대" })
            {
                var (count, before) = (web.BenchCount, wallet.Cash.CurrentValue);
                Check(await Buy(() => PadIn(annex, name), 20f) && await PlaceAll() && web.BenchCount == count + 1, $"{name} +1을 골라 사서 놓기 (₩{before - wallet.Cash.CurrentValue}, 모두 {web.BenchCount}대)");
            }
            await Pass(3f);
            Check(PadIn(annex, "+1") == null, "2단계 최대(개봉대 2 · 조합대 3)까지 놓으면 작업대 발판은 3단계까지 없다");
            await Shot("grow-stage2");
            await Stage(3);
            Check(await Until(() => PadIn(annex, "조합대") != null, 20f) && PadIn(annex, "개봉대") == null, "3단계가 되면 조합대 발판이 다시 나온다 (개봉대는 2대가 최대)");
            await Look("grow-stage3", web.transform.position, 34f, 52f, 14f);
        }

        // ── 배치 화면: 놓기 · 옮기기 · 돌리기 · 빼기 ─────────────────────────────

        static object Part(string field) => typeof(ObjectPlacer).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Placer);
        static object Editor(string method, params object[] args) => Part("editor") is var editor ? editor.GetType().GetMethod(method)!.Invoke(editor, args) : null;
        static PlacedObject Selected => (PlacedObject)Editor("get_Selected");
        static string Hint => ((TMPro.TMP_Text)Part("hintLabel")).text;
        /// <summary>[확인]이 막혔을 때 어디가 막혔나 (작업장 건물 기준).</summary>
        static string Trouble(StationWeb web)
        {
            var blocked = (List<Rect>)Part("edits").GetType().GetField("BlockedRects")!.GetValue(Part("edits"));
            var names = string.Join(" · ", Get<Registry<InteractionZone>>().Where(z => blocked.Contains(z.WorldRect)).Select(z => $"{z.transform.root.name}/{z.transform.parent?.name}/{z.name} {z.transform.position - web.transform.position}"));
            return $"고른 것 {(Selected != null ? $"{Selected.name} {Spot(web, Selected)} {Selected.transform.eulerAngles.y:0}°" : "없음")} · 막힌 곳 {names}";
        }

        static void Click(string button) => ((UnityEngine.UI.Button)Part(button)).onClick.Invoke();

        /// <summary>배치 화면이 열리면 제안된 자리에 그대로 [확인], 다 놓으면 [닫기].</summary>
        static async Awaitable<bool> PlaceAll()
        {
            if (!await Until(() => Placer.IsActive, 15f)) return false;
            for (var i = 0; i < 6 && Selected != null; i++)
            {
                Click("confirmButton");
                await Real(0.15f);
            }
            Click("closeButton");
            return await Until(() => !Placer.IsActive, 5f);
        }

        /// <summary>손가락으로 끌듯이: 고른 것을 잡아 건물 기준 그 자리로.</summary>
        static async Awaitable Drag(StationWeb web, Vector3 to)
        {
            Vector2 Screen(Vector3 at) => Camera.main.WorldToScreenPoint(at);
            Editor("Press", Screen(Selected.transform.position));
            Editor("DragTo", Screen(web.transform.position + to));
            await Real(0.1f);
            Editor("EndDrag");
        }

        static Vector3 Spot(StationWeb web, Component bench) => bench.transform.position - web.transform.position;

        static async Awaitable PlaceTest()
        {
            speed = 2f;
            await Stage(2);
            var annex = Annex(CargoBranch.Cold);
            var web = Web(CargoBranch.Cold);
            Unlock(annex);
            Check(await Until(() => Placer.IsActive, 10f) && Selected != null && Selected.Id == web.BenchId(StationKind.Open), "열면 배치 화면이 저절로 열리고 개봉대를 들고 있다");
            await Real(1f);
            var icons = ((GameObject)Part("selectPanel")).transform.position;
            Check(((GameObject)Part("selectPanel")).activeInHierarchy && icons.x > 0f && icons.x < UnityEngine.Screen.width && icons.y > UnityEngine.Screen.height * 0.27f && icons.y < UnityEngine.Screen.height, $"작업대 위 [확인] · [돌리기] · [빼기]가 카드 줄 위 화면 안에 보인다 ({icons.x / UnityEngine.Screen.width:P0} · {icons.y / UnityEngine.Screen.height:P0})");
            await Shot("place-1-open");
            await Drag(web, new Vector3(-6f, 0f, 9f));
            Check((Spot(web, Selected) - new Vector3(-6f, 0f, 9f)).magnitude < 0.6f, $"끌어서 원하는 자리에 ({Spot(web, Selected)})");
            var kept = Selected.transform.position;
            await Drag(web, new Vector3(-6f, 0f, 19f));
            Check(web.Land.Contains(new Vector2(Selected.transform.position.x, Selected.transform.position.z)) && Hint.Contains("작업장 땅 안"), $"땅 밖에는 못 놓는다 — '{Hint.Replace('\n', ' ')}'");
            await Drag(web, new Vector3(0f, 0f, -8f));
            Check(!web.Pads.Contains(new Vector2(Selected.transform.position.x, Selected.transform.position.z)) && Hint.Contains("발판"), $"발판 위에는 못 놓는다 — '{Hint.Replace('\n', ' ')}'");
            await Drag(web, new Vector3(0f, 0f, 1f));
            Check(Hint.Contains("겹쳐요"), $"냉장고 위에는 못 놓는다 — '{Hint.Replace('\n', ' ')}'");
            await Drag(web, new Vector3(-6f, 0f, 9f));
            Click("rotateButton");
            Check(Mathf.Approximately(Mathf.Repeat(Selected.transform.eulerAngles.y, 360f), 90f), "돌리기 90°");
            Click("confirmButton");
            await Real(0.2f);
            Check(web.BenchCount >= 1 && Selected != null && Selected.Id == web.BenchId(StationKind.Pack), $"[확인]하면 다음 작업대(조합대)를 바로 든다 — '{Hint.Replace('\n', ' ')}' {Trouble(web)}");
            await Drag(web, new Vector3(5.5f, 0f, -8f));
            await Shot("place-2-pack");
            Click("confirmButton");
            await Real(0.2f);
            Check(Selected == null && web.Waiting == 0 && Hint.Contains("다 놓았어요"), "받은 것을 다 놓았다");
            Click("closeButton");
            Check(await Until(() => !Placer.IsActive, 5f) && web.BenchCount == 2 && web.Benches.All(b => b.transform.parent == web.transform), "[닫기]로 게임에 돌아온다 — 작업대는 냉장고에 딸렸다");
            await Pass(1f);

            Workstation open = Bench(web, StationKind.Open), pack = Bench(web, StationKind.Pack);

            // 다시 배치: 화면 왼쪽 [작업대 배치]
            var button = Object.FindFirstObjectByType<IdeaHud>().GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b => b.GetComponentInChildren<TMPro.TMP_Text>() is { } t && t.text.Contains("작업대"));
            Check(button != null, "화면 왼쪽에 [작업대 배치] 버튼");
            if (button != null) button.onClick.Invoke();
            Check(await Until(() => Placer.IsActive, 5f) && Selected == null, "버튼을 누르면 배치 화면");
            await Real(0.8f);
            Editor("Select", pack.GetComponent<PlacedObject>());
            await Drag(web, new Vector3(5.5f, 0f, 9.5f));
            Click("confirmButton");
            await Real(0.2f);
            Check((Spot(web, pack) - new Vector3(5.5f, 0f, 9.5f)).magnitude < 0.6f && web.BenchCount == 2, $"놓은 조합대를 다른 자리로 옮긴다 ({Spot(web, pack)})");
            Editor("Select", (PlacedObject)null);
            Editor("Press", (Vector2)Camera.main.WorldToScreenPoint(web.transform.position + Vector3.forward * 2f));
            Check(Selected == null, "냉장고는 못 잡는다 — 작업대만");
            Editor("EndDrag");
            Editor("Select", open.GetComponent<PlacedObject>());
            Click("removeButton");
            await Real(0.2f);
            Check(web.BenchCount == 1 && web.Waiting == 1, "빼면 보관함으로 (다시 놓을 수 있다)");
            Editor("PickCard", web.BenchId(StationKind.Open), 1);
            await Drag(web, new Vector3(-7f, 0f, -8f));
            Click("confirmButton");
            await Real(0.2f);
            await Shot("place-3-moved");
            Click("closeButton");
            await Until(() => !Placer.IsActive, 5f);
            Check(web.BenchCount == 2 && web.Waiting == 0, "보관함에서 꺼내 다시 놓았다");

            // 성이 자라면: 냉장고가 옮겨지고 놓은 작업대가 그대로 따라온다
            await Hire(4, 4, 4, web);
            var before = web.Benches.ToDictionary(b => b, b => Spot(web, b));
            var (at, land) = (web.transform.position, web.Land);
            await Stage(3);
            Check((web.transform.position - at).magnitude > 1f && web.Benches.Count() == before.Count && before.All(p => p.Key != null && (Spot(web, p.Key) - p.Value).magnitude < 0.01f), $"3단계: 냉장고가 옮겨져도 작업대 {web.BenchCount}대가 같은 모양으로 따라온다");
            Check(web.Land.width * web.Land.height > land.width * land.height * 1.2f, $"작업장 땅이 넓어진다 ({land.width}×{land.height} → {web.Land.width}×{web.Land.height}m)");
            var edge = web.transform.position + new Vector3(7.5f, 0f, -8f); // 오른쪽 꺼내는 자리까지 2단계 땅(x 10)을 넘고 3단계 땅(x 12) 안
            Get<ObjectInventory>().Add(web.BenchId(StationKind.Pack));
            Check(Placing.PlaceAt(web.BenchId(StationKind.Pack), edge, 0f, out var why) != null, $"넓어진 땅 끝에도 놓인다 {why}");
            var made = Workshop.MadeTotal(web.Line.product);
            speed = 4f;
            Check(await Until(() => Workshop.MadeTotal(web.Line.product) > made, 60f), "옮긴 뒤에도 알바가 계속 만든다");
            await Look("place-4-stage3", web.transform.position, 34f, 52f, 16f);
        }

        // ── 바닥 선 ─────────────────────────────

        /// <summary>작업대마다 이어진 선이 맞는가: 개봉대 = 진열대에서 오는 것 · 건물로 가는 것, 조합대 = 건물에서 오는 것. 건물 · 작업대를 뚫고 지나가지 않는가.</summary>
        static void CheckLines(StationWeb web, string when)
        {
            var frames = web.Benches.ToDictionary(b => b, web.FrameOf);
            Rect Field(string name) => (Rect)typeof(StationWeb).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(web);
            Rect body = Field("body"), counter = Field("counter");
            bool On(Rect r, Vector2 p) => p.x > r.xMin - 0.02f && p.x < r.xMax + 0.02f && p.y > r.yMin - 0.02f && p.y < r.yMax + 0.02f;
            bool Has(Workstation bench, StationRoute kind) => web.Routes.Count(o => o.bench == bench && o.kind == kind) == 1;
            var joined = web.Benches.All(b => b.Kind == StationKind.Open ? Has(b, StationRoute.Supply) && Has(b, StationRoute.Return) : Has(b, StationRoute.Goods));
            var ends = web.Routes.All(o => o.kind switch
            {
                StationRoute.Supply => On(counter, o.path[0]) && On(frames[o.bench], o.path[^1]),
                StationRoute.Return => On(frames[o.bench], o.path[0]) && (On(body, o.path[^1]) || On(counter, o.path[^1])),
                _ => (On(body, o.path[0]) || On(counter, o.path[0])) && On(frames[o.bench], o.path[^1]),
            });
            int inside = 0, under = 0;
            var straight = true;
            foreach (var (_, bench, path) in web.Routes)
                for (var i = 1; i < path.Count; i++)
                {
                    var step = path[i] - path[i - 1];
                    straight &= Mathf.Abs(step.x) < 0.01f || Mathf.Abs(step.y) < 0.01f;
                    for (var d = 0.1f; d < step.magnitude - 0.1f; d += 0.1f)
                    {
                        var at = path[i - 1] + step.normalized * d;
                        if (body.Contains(at) || counter.Contains(at)) inside++;
                        else if (frames.Any(f => f.Value.Contains(at))) under++;
                    }
                }
            Check(joined && web.Routes.Count == web.Benches.Sum(b => b.Kind == StationKind.Open ? 2 : 1), $"{when}: {web.DisplayName} 작업대 {web.BenchCount}대에 선 {web.Routes.Count}개");
            Check(ends && straight, $"{when}: 선의 두 끝이 진열대 · 작업대 · 건물에 닿고 직각으로만 꺾인다");
            Check(inside == 0 && under == 0, $"{when}: 건물 · 작업대를 뚫지 않는다 (건물 {inside * 0.1f:0.0}m · 작업대 자리 {under * 0.1f:0.0}m)");
        }

        static async Awaitable FloorLines()
        {
            speed = 2f;
            await Stage(2);
            var web = await OpenShop(CargoBranch.Cold);
            CheckLines(web, "처음 둘");
            await Look("line-1-open", web.transform.position, 34f, 52f, 11f, false);

            Placer.OpenWorkshop(web);
            await Real(1f);
            foreach (var kind in new[] { StationKind.Open, StationKind.Pack })
            {
                var bench = Bench(web, kind);
                Editor("Select", bench.GetComponent<PlacedObject>());
                var to = kind == StationKind.Open ? new Vector3(-7f, 0f, 9f) : new Vector3(6f, 0f, -8f);
                Vector2 Screen(Vector3 at) => Camera.main.WorldToScreenPoint(at);
                Editor("Press", Screen(Selected.transform.position));
                Editor("DragTo", Screen(web.transform.position + to));
                await Real(0.1f);
                CheckLines(web, $"{bench.DisplayName}를 끄는 동안(게임 멈춤)");
                if (kind == StationKind.Pack) await Shot("line-2-drag");
                Editor("EndDrag");
                Click("confirmButton");
                await Real(0.2f);
            }
            Click("closeButton");
            await Until(() => !Placer.IsActive, 5f);
            await Pass(1f);
            await Look("line-3-moved", web.transform.position, 34f, 52f, 14f, false);
            var pack = Bench(web, StationKind.Pack);
            pack.gameObject.SetActive(false);
            await Real(0.1f);
            Check(web.Routes.All(o => o.bench != pack), "작업대를 빼면 그 선도 사라진다");
            pack.gameObject.SetActive(true);

            speed = 4f;
            await Build();
            await Until(() => Staff.Workers.All(w => w.gameObject.activeInHierarchy), 60f);
            await Pass(60f);
            speed = 1f;
            await Pass(1f);
            foreach (var branch in new[] { CargoBranch.Cold, CargoBranch.Green })
            {
                web = Web(branch);
                CheckLines(web, "다 키운 뒤");
                var draw = typeof(StationWeb).GetMethod("DrawLines", BindingFlags.Instance | BindingFlags.NonPublic)!;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (var i = 0; i < 10; i++) draw.Invoke(web, null);
                Note($"{web.DisplayName} 선 다시 긋기 {watch.Elapsed.TotalMilliseconds / 10:0.0}ms (작업대가 바뀔 때만)");
                await Look($"line-4-{branch}", web.transform.position, 34f, 52f, 14f, false);
                await Look($"line-5-{branch}", web.transform.position, 60f, 88f, 14f, false);
            }
            await Look("line-6-map", new Vector3(66f, 0f, -54f), 330f, 75f, 64f, false);
        }

        // ── 퇴근 없음 ─────────────────────────────

        static async Awaitable Stay()
        {
            speed = 4f;
            await Stage(2);
            var web = await OpenShop(CargoBranch.Cold);
            Staff.SetHeadcount(StaffRole.Unload, 2);
            Staff.SetHeadcount(StaffRole.Sort, 2);
            Staff.SetHeadcount(StaffRole.Pick, 2);
            Staff.SetHeadcount(StaffRole.Fresh, 2, web);
            var count = Staff.Workers.Count;
            Check(count == 8 && Staff.Workers.All(w => !w.gameObject.activeSelf), $"뽑은 알바 {count}명은 대포가 쏠 때까지 안 보인다");
            Check(await Until(() => Staff.Workers.All(w => w.gameObject.activeInHierarchy), 40f), "모두 대포로 한 번씩 배치됐다");
            await Until(() => Staff.Workers.All(w => !w.OffDuty), 20f);
            Check(Staff.Workers.All(w => !w.OffDuty), "모두 근무 중");
            var wage = 0;
            var days = 0;
            using var paid = Parts.OnSettlementReady.Subscribe(result => { days++; wage += result.Wages; });
            var (hidden, off) = (0, 0);
            for (var p = 0; p < 7; p++)
            {
                Parts.EndPart();
                await Pass(6f, () =>
                {
                    if (Staff.Workers.Any(w => !w.gameObject.activeSelf)) hidden++;
                    if (Staff.Workers.Any(w => w.OffDuty)) off++;
                });
            }
            Check(days >= 2, $"하루가 {days}번 지났다");
            Check(hidden == 0 && off == 0, $"파트 · 날이 바뀌어도 아무도 안 사라진다 (사라진 프레임 {hidden} · 퇴근한 프레임 {off})");
            Check(Staff.Workers.Count == count, $"알바 수 그대로 {Staff.Workers.Count}명");
            Check(wage > 0, $"일급은 그대로 하루 한 번 나간다 (합 ₩{wage})");
            Staff.SetHeadcount(StaffRole.Pick, 3);
            var fresh = Staff.Workers.Last();
            Check(!fresh.gameObject.activeSelf && await Until(() => fresh.gameObject.activeInHierarchy, 20f), "나중에 뽑은 알바도 처음 한 번은 대포로 온다");
        }

        // ── 교육 ─────────────────────────────

        static async Awaitable Train()
        {
            speed = 4f;
            await Stage(2);
            var traits = Get<TraitService>();
            Check(traits != null && traits.Rooms.Count == 1, $"2단계 교육장 {traits?.Rooms.Count}곳");
            await Hire(2, 2, 2);
            var (teacher, second, student) = (Staff.Workers[0], Staff.Workers[1], Staff.Workers[2]);
            teacher.Traits.Set(new[] { new TraitSlot(TraitId.QuickHands, TraitGrade.Gold) });
            second.Traits.Set(new[] { new TraitSlot(TraitId.FreshHand, TraitGrade.Silver) });
            student.Traits.Set(Array.Empty<TraitSlot>());
            var room = traits.FreeRoom();
            var why = traits.TryStart(room, new[] { teacher, second }, new[] { student });
            Check(why == null, $"교육 시작 {why}");
            if (why != null) return;
            var began = Time.time;
            await Pass(8f);
            if (Pack != null) await ClosePopups(); // 방침 팝업이 열려 있으면 수료증은 그 뒤에 뜬다
            await Shot("train");
            Check(await Until(() => student.Traits.Slots.Count > 0, 90f), $"교육 끝 ({Time.time - began:0}초)");
            var hud = Object.FindFirstObjectByType<IdeaHud>(); // 수료증은 화면이 바로 꺼내 보여 준다 — 목록이 아니라 화면을 본다
            Check(await Until(() => hud.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text.Contains("수료증")), 10f), "수료증 화면이 뜬다");
            Check(student.Traits.Slots.Count > 0, $"배운 특성 {string.Join(", ", student.Traits.Slots.Select(s => $"{s.Id} {s.Grade}"))}");
            Check(await Until(() => !teacher.OffDuty && !student.OffDuty && TraitService.Available(student), 20f), "둘 다 일터로 돌아갔다");
        }

        // ── 화면 ─────────────────────────────

        static async Awaitable Hud()
        {
            speed = 2f;
            var stage = Object.FindFirstObjectByType<CastleIdea>();
            var hud = Object.FindFirstObjectByType<IdeaHud>();
            Check(stage != null && hud != null && stage.Ready, "성 맵 아이디어 화면이 준비됐다");
            Check(stage.Places.Count == 3 && stage.Room == null, $"1단계 장소 {stage.Places.Count}곳 · 교육장 없음");
            await Stage(2);
            var web = await OpenShop(CargoBranch.Cold);
            Check(stage.Places.Count == 4 && stage.Places[3].Name == web.DisplayName, $"냉장고를 열면 장소 {stage.Places.Count}곳");
            Check(Get<GrowthPerks>().Pending == 1, $"성을 키우면 성장 카드 {Get<GrowthPerks>().Pending}장");
            Check(stage.FillSeat(stage.Places[3]) && stage.FillSeat(stage.Places[3]) && Staff.CountWeb(web) == 2, "[장소]에서 냉장고 알바 2명 채우기");
            Staff.SetHeadcount(StaffRole.Unload, 2);
            Staff.SetHeadcount(StaffRole.Pick, 2);
            Staff.SetHeadcount(StaffRole.Sort, 2);
            await Until(() => Staff.Workers.All(w => w.gameObject.activeInHierarchy && !w.OffDuty), 40f);
            Staff.Workers[0].Traits.Set(new[] { new TraitSlot(TraitId.FreshHand, TraitGrade.Gold), new TraitSlot(TraitId.QuickHands, TraitGrade.Silver) });
            var moved = Staff.Workers.First(w => w.Role == StaffRole.Unload);
            Check(stage.Move(moved, stage.Places[3]) && moved.Web == web && moved.Role == StaffRole.Fresh && !moved.OffDuty, "하차 알바를 냉장고로 옮기기");
            Check(stage.Move(moved, stage.Places[0]) && moved.Web == null && moved.Role == StaffRole.Unload && !moved.OffDuty, "다시 하차장으로");
            await Pass(20f);
            foreach (var tab in new[] { "Places", "Staff", "Training" })
            {
                OpenTab(tab);
                await Pass(1f);
                await Shot($"hud-{tab}");
            }
            IdeaProbe.portrait = true;
            await Pass(1f);
            await Shot("hud-portrait");
            IdeaProbe.portrait = false;
            OpenTab("None");
            HudCall("OpenPerks");
            await Pass(1f);
            await Shot("hud-perks");
            HudCall("ClosePopup");
            var perks = Get<GrowthPerks>();
            var hands = moved.GetComponentInChildren<Interactor>().Stack.Capacity;
            var (carry, walk) = (hands.CurrentValue, Walk(moved));
            Take(PerkKind.StaffCarry);
            Take(PerkKind.StaffWalk);
            Check(hands.CurrentValue == carry + perks.CarryBonus && Walk(moved) > walk * 1.05f, $"성장 카드가 일하는 알바에게 바로: 드는 상자 {carry} → {hands.CurrentValue}, 이동 {walk:0.00} → {Walk(moved):0.00}");
            var popup = Object.FindFirstObjectByType<ContractPopup>(FindObjectsInactive.Include);
            popup.Open(APC.Contracts.Desk.Hr);
            await Pass(1.5f);
            Check(popup.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text.Contains(web.DisplayName)), "인사 책상 알바 수 화면에 냉장고 줄");
            await Shot("hud-headcount");

            float Walk(StaffWorker worker) // mover는 다른 어셈블리에서 안 보인다
            {
                var mover = typeof(StaffWorker).GetField("mover", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(worker);
                return (float)mover.GetType().GetProperty("Speed", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(mover);
            }
            void Take(PerkKind kind) // 그 카드가 나올 때까지 뽑는다
            {
                for (var n = 0; n < 40 && perks.Taken(kind) == 0; n++)
                {
                    if (perks.Pending == 0) perks.Grant();
                    perks.Pick(perks.Offer.FirstOrDefault(p => p.kind == kind) ?? perks.Offer[0]);
                }
            }
            object HudCall(string method, params object[] args) => typeof(IdeaHud).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(hud, args);
            void OpenTab(string tab)
            {
                var type = typeof(IdeaHud).GetNestedType("Tab", BindingFlags.NonPublic);
                HudCall("Show", Enum.Parse(type, tab));
            }
        }

        // ── 최종 형태 ─────────────────────────────

        static async Awaitable Build()
        {
            var menu = Object.FindFirstObjectByType<DebugMenu>();
            var build = (IEnumerator)typeof(DebugMenu).GetMethod("FinalForm", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(menu, new object[] { Get<GameManager>() });
            var done = false;
            IEnumerator Track() { yield return build; done = true; }
            menu.StartCoroutine(Track());
            Check(await Until(() => done, 40f), "[최종 형태]가 끝남");
        }

        static async Awaitable Final()
        {
            speed = 4f;
            await Build();
            var webs = new[] { Web(CargoBranch.Cold), Web(CargoBranch.Green) };
            Check(webs.All(w => w != null && w.BenchCount == 7), $"두 작업장 모두 작업대 7대 ({string.Join(" · ", webs.Select(w => w.BenchCount))})");
            Check(await Until(() => Staff.Workers.All(w => w.gameObject.activeInHierarchy), 90f), $"알바 {Staff.Workers.Count}명 배치");
            var sent = new Dictionary<string, int>();
            var trucks = 0;
            using var orders = Get<OrderService>().OnRemoved.Subscribe(order => { trucks++; foreach (var line in order.Lines) sent[line.Item.Id] = sent.GetValueOrDefault(line.Item.Id) + line.Loaded; });
            var seen = new HashSet<ItemDefinition>();
            var began = Time.time;
            var (frames, start, idle, samples) = (0, Time.realtimeSinceStartup, new Dictionary<string, float>(), 0);
            for (var i = 0; i < 4; i++)
            {
                await Pass(60f, () =>
                {
                    if (++frames % 20 != 0) return;
                    foreach (var web in webs) foreach (var good in web.Line.goods) if (Workshop.Stock(good) > 0) seen.Add(good);
                    samples++;
                    foreach (var group in Staff.Workers.GroupBy(w => w.Web != null ? w.Web.DisplayName : w.WorkZone != WorkZone.None ? $"보관 {w.WorkZone}" : w.Role.ToString()))
                        idle[group.Key] = idle.GetValueOrDefault(group.Key) + (float)group.Count(w => w.State is StaffWorker.Phase.Idle or StaffWorker.Phase.Parked or StaffWorker.Phase.Waiting) / group.Count();
                });
                Note($"{Time.time - began:0}초 · 트럭 {trucks} · 나간 것 {string.Join(" ", sent.OrderBy(p => p.Key).Select(p => $"{p.Key}{p.Value}"))}");
                foreach (var web in webs) Note(State(web));
            }
            Note($"노는 비율 {string.Join(" · ", idle.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value / samples:P0}"))}");
            Note($"프레임 평균 {(Time.realtimeSinceStartup - start) * 1000f / frames:0.0}ms");
            speed = 1f;
            await Pass(2f);
            var (times, collected) = (new List<float>(), GC.CollectionCount(0));
            await Pass(30f, () => times.Add(Time.unscaledDeltaTime * 1000f));
            times.Sort();
            Note($"끊김 (1배속 30초 · 알바 {Staff.Workers.Count}명): 프레임 {times.Count} · 가운데 {times[times.Count / 2]:0.0}ms · 99% {times[times.Count * 99 / 100]:0.0}ms · 가장 긴 {times[^1]:0.0}ms · 50ms 넘음 {times.Count(t => t > 50f)}번 · GC {GC.CollectionCount(0) - collected}번");
            foreach (var web in webs) Check(sent.GetValueOrDefault(web.Line.product.Id) > 0, $"{web.Line.product.DisplayName} {sent.GetValueOrDefault(web.Line.product.Id)}개 보냄");
            Check(trucks >= 3, $"출고 {trucks}대 (3 이상 — `CastleFlowProbe` 기준 20분에 12대를 4분으로)");
            foreach (var web in webs) foreach (var good in web.Line.goods) Check(seen.Contains(good), $"{web.DisplayName}에서 {good.DisplayName}도 나옴");
        }

        /// <summary>성 물류 측정 (`CastleFlowProbe`, 4배속 5분): 20분 동안 막히지 않고 상자 수가 맞는가.</summary>
        static async Awaitable Cycle()
        {
            var text = await CastleFlowProbe.Run(300f);
            Check(text != null && !text.Contains("실패 ·"), $"성 물류 측정\n{text}");
        }

        // ── 손으로 한 바퀴 ─────────────────────────────

        static int Held(params ItemDefinition[] items) => Hands.Stack.Items.Count(c => items.Contains(c.Item));

        static void Go(InteractionZone zone)
        {
            var slot = zone.GetComponentInChildren<WorkSlot>();
            var at = slot != null ? slot.transform.position : zone.transform.position;
            at.y = Player.transform.position.y;
            Player.Teleport(at, Player.transform.rotation);
        }

        static async Awaitable<bool> PickAt(InteractionZone zone, float seconds, params ItemDefinition[] items)
        {
            Go(zone);
            return await Until(() => Held(items) > 0 && Hands.StillTime > 1.2f, seconds);
        }

        static async Awaitable<bool> DropAt(InteractionZone zone, float seconds, params ItemDefinition[] items)
        {
            Go(zone);
            return await Until(() => Held(items) == 0, seconds);
        }

        /// <summary>작업대 알바 없이 사장 혼자: 진열대 → 개봉대 → 가운데 → 조합대 → 냉동 상차 트럭.</summary>
        static async Awaitable Hand()
        {
            speed = 2f;
            await Stage(2);
            var web = await OpenShop(CargoBranch.Cold);
            SorterPart(3);
            await Hire(Staff.SlotCount(StaffRole.Unload), Staff.SlotCount(StaffRole.Sort), 0);
            var line = web.Line;
            Workstation hub = web.Hub, open = Bench(web, StationKind.Open), pack = Bench(web, StationKind.Pack);
            ItemDefinition cold = line.packs[0], frozen = line.packs[1];
            Check(await Until(() => Workshop.Stock(line.packBox) > 0 && line.goods.Any(g => Workshop.Stock(g) > 0), 90f), "진열대에 냉팩 상자와 상품이 나옴");
            var began = Time.time;
            Check(await PickAt(hub.OutputZone, 15f, line.packBox), $"진열대에서 냉팩 상자 집기 ({Held(line.packBox)}개, 상품 {Held(line.goods)}개)");
            Check(await DropAt(open.InputZone, 10f, line.packBox), "개봉대에 놓기");
            Check(await Until(() => open.Made >= 4, 15f), $"개봉대: 냉팩 {open.Made}개");
            Check(await PickAt(open.OutputZone, 10f, cold), $"냉팩 집기 ({Held(cold)}개)");
            Check(await DropAt(hub.InputZone, 10f, cold), "가운데에 넣기");
            Check(await Until(() => Workshop.Stock(frozen) > 0, 15f), "사람 없이 얼림");
            Check(await PickAt(hub.OutputZone, 15f, frozen), $"진열대에서 얼린 냉팩 집기 ({Held(frozen)}개, 상품 {Held(line.goods)}개)");
            if (Held(line.goods) == 0) Check(await PickAt(hub.OutputZone, 15f, line.goods), $"상품 집기 ({Held(line.goods)}개)");
            await DropAt(pack.InputZone, 10f, frozen, line.goods[0], line.goods[1]);
            Check(await Until(() => pack.Made >= 1, 20f), $"조합대: 냉동 상자 {pack.Made}개");
            await Until(() => pack.Block != StationBlock.None, 20f);
            Check(await PickAt(pack.OutputZone, 10f, line.product), $"냉동 상자 집기 ({Held(line.product)}개)");
            var market = Get<MarketService>();
            var loaded = market.CraftedLoaded;
            TruckLoadZone truck = null;
            Check(await Until(() => (truck = IdeaProbe.LoadZone(line.product)) != null, 60f), "냉동 상차 트럭이 옴");
            if (truck == null) return;
            Go(truck);
            Check(await Until(() => market.CraftedLoaded > loaded, 15f), $"냉동 트럭에 싣기 — 갓 만든 보너스 {market.JustMadeCount}개");
            Note($"손으로 한 바퀴 게임 시간 {Time.time - began:0}초");
        }

        // ── 힘 · 이동 속도 ─────────────────────────────

        /// <summary>벨트가 없으니 힘 · 이동 속도가 곧 생산량인가: 재료와 트럭은 늘 넉넉하게 두고 작업장 알바 4명의 능력만 바꿔 가며 잰다 (보고서 수치).</summary>
        static async Awaitable StatsTest()
        {
            speed = 4f;
            await Stage(2);
            var web = await OpenShop(CargoBranch.Cold);
            for (var i = 0; i < 2; i++) web.AutoPlace(StationKind.Pack);
            Staff.SetHeadcount(StaffRole.Fresh, 4, web);
            await Until(() => Staff.Workers.Count(w => w.Web == web && w.gameObject.activeInHierarchy && !w.OffDuty) == 4, 40f);
            var supply = typeof(Workstation).GetMethod("Supply", BindingFlags.Instance | BindingFlags.NonPublic);
            var room = typeof(Workstation).GetMethod("SupplyRoom", BindingFlags.Instance | BindingFlags.NonPublic);
            var stats = typeof(StaffWorker).GetProperty(nameof(StaffWorker.Stats));
            var apply = typeof(StaffWorker).GetMethod("ApplyTraits", BindingFlags.Instance | BindingFlags.NonPublic);
            var plain = typeof(StaffTraits).GetMethod("SetPersonality", BindingFlags.Instance | BindingFlags.NonPublic);

            var weak = await Measure(1, 1);
            var strong = await Measure(5, 1);
            var quick = await Measure(1, 5);
            var both = await Measure(5, 5);
            Check(strong > weak * 1.1f, $"힘이 세면 더 만든다 ({weak:0.0} → {strong:0.0}개)");
            Check(quick > weak * 1.1f, $"이동 속도가 빠르면 더 만든다 ({weak:0.0} → {quick:0.0}개)");
            Check(both >= Mathf.Max(strong, quick), $"둘 다 좋으면 가장 많이 ({both:0.0}개)");

            async Awaitable<float> Measure(int strength, int pace)
            {
                foreach (var worker in Staff.Workers.Where(w => w.Web == web))
                {
                    stats!.SetValue(worker, new StaffStats(pace, strength));
                    worker.Traits.Set(Array.Empty<TraitSlot>());
                    plain!.Invoke(worker.Traits, new object[] { null });
                    apply!.Invoke(worker, null);
                }
                await Pass(20f, Keep);
                var (made, began) = (Workshop.MadeTotal(web.Line.product), Time.time);
                await Pass(120f, Keep);
                var rate = (Workshop.MadeTotal(web.Line.product) - made) * 60f / (Time.time - began);
                Note($"[힘 {strength} · 이동 {pace}] 분당 {rate:0.0}개 · 한 번에 {Staff.Workers.First(w => w.Web == web).Stack.Capacity.CurrentValue}개 · {State(web)}");
                return rate;
            }

            void Keep()
            {
                foreach (var item in web.Line.goods.Append(web.Line.packBox))
                    while ((int)room!.Invoke(web.Hub, new object[] { item }) > 0) supply!.Invoke(web.Hub, new object[] { item });
                foreach (var pack in web.Benches.Where(b => b.Kind == StationKind.Pack))
                    for (var i = 0; i < pack.TrayCount; i++)
                        while (pack.TrayStock(i) > 0) pack.TakeFromTray(i).Release();
            }
        }

        // ── 생산량 ─────────────────────────────

        static void SorterPart(int level) => typeof(CastleWorks).GetMethod("Raise", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(Get<CastleWorks>(), new object[] { ZoneBuilding.Kind.Workshop, level });

        /// <summary>2단계 큰 냉장고가 1분에 몇 개 만드나: 하차 트럭 · 작업대 수를 바꿔 가며 게임 시간 2분씩 (보고서 수치).</summary>
        static async Awaitable Rate()
        {
            speed = 4f;
            await Stage(2);
            var web = await OpenShop(CargoBranch.Cold);
            await Hire(Staff.SlotCount(StaffRole.Unload), Staff.SlotCount(StaffRole.Sort), Staff.SlotCount(StaffRole.Pick), web);
            await Measure("기본 트럭 · 작업대 2", 1);
            var upgrades = Get<PlayerUpgrades>();
            while (upgrades.TryBuyUnloadTruck()) { }
            while (upgrades.TryUpgradeUnloadTrucks()) { }
            while (upgrades.TryBuyLoadTruck()) { }
            while (upgrades.TryUpgradeLoadTrucks()) { }
            Note($"하차 트럭 {upgrades.UnloadTrucks}대 {upgrades.UnloadStage}단계 · 상차 트럭 {upgrades.LoadTrucks}대 {upgrades.LoadStage}단계");
            await Measure("트럭 최대 · 작업대 2", 3);
            for (var i = 0; i < 2; i++) web.AutoPlace(StationKind.Pack);
            await Measure("트럭 최대 · 작업대 4", 3);

            async Awaitable Measure(string name, int part)
            {
                SorterPart(part);
                await Pass(40f);
                var (made, boxes, began, idle, samples) = (Workshop.MadeTotal(web.Line.product), web.Unpacked, Time.time, 0f, 0);
                await Pass(120f, () =>
                {
                    samples++;
                    idle += Staff.Workers.Count(w => w.Web == web && w.State is StaffWorker.Phase.Idle or StaffWorker.Phase.Parked or StaffWorker.Phase.Waiting) / (float)Staff.WebSlots;
                });
                var minutes = (Time.time - began) / 60f;
                Note($"[{name}] 분당 {(Workshop.MadeTotal(web.Line.product) - made) / minutes:0.0}개 · 들어온 상자 분당 {(web.Unpacked - boxes) / minutes:0.0}개 · 이론 {Workshop.MaxPerMinute(web.Line, out var stuck):0} ({stuck}) · 노는 비율 {idle / samples:P0} · {State(web)}");
                Check(Workshop.MadeTotal(web.Line.product) > made, $"[{name}] 만든 것이 있다");
            }
        }

        // ── 사진 ─────────────────────────────

        /// <summary>보고서(`IdeaReport.html`) 그림: 맵만 찍은 것(r-*)과 화면까지 찍은 것(rh-*).</summary>
        static async Awaitable Report()
        {
            const float Wide = 14f; // 작업장 땅 하나가 다 들어오는 넓이
            speed = 1f;
            await Stage(2);
            var cold = Web(CargoBranch.Cold);
            var at = cold.transform.position;
            await Look("r-1-closed", at, 34f, 52f, Wide, false);
            await OpenShop(CargoBranch.Cold);
            await Pass(2f);
            await Look("r-2-open", at, 34f, 52f, Wide, false);
            for (var i = 0; i < 2; i++) cold.AutoPlace(StationKind.Pack);
            await Pass(2f);
            await Look("r-3-stage2", at, 34f, 52f, Wide, false);

            SorterPart(3);
            Staff.SetHeadcount(StaffRole.Unload, 6);
            Staff.SetHeadcount(StaffRole.Sort, 6);
            Staff.SetHeadcount(StaffRole.Pick, 4);
            Staff.SetHeadcount(StaffRole.Fresh, 8, cold);
            for (var i = 0; i < 12; i++)
            {
                await Pass(0.35f);
                await Look($"r-cannon-{i:00}", new Vector3(64f, 5f, -50f), 34f, 40f, 11f, false);
            }
            speed = 4f;
            await Until(() => Staff.Workers.All(w => w.gameObject.activeInHierarchy && !w.OffDuty), 60f);

            var traits = Get<TraitService>();
            var people = Staff.Workers.Take(6).ToArray();
            people[0].Traits.Set(new[] { new TraitSlot(TraitId.QuickHands, TraitGrade.Gold), new TraitSlot(TraitId.Lecturer, TraitGrade.Silver) });
            people[1].Traits.Set(new[] { new TraitSlot(TraitId.FreshHand, TraitGrade.Gold), new TraitSlot(TraitId.Extra, TraitGrade.Silver) });
            for (var i = 2; i < 6; i++) people[i].Traits.Set(Array.Empty<TraitSlot>());
            var room = traits.FreeRoom();
            Check(traits.TryStart(room, people.Take(2).ToArray(), people.Skip(2).ToArray()) == null, "교육 시작");
            await Until(() => room.Session is { Elapsed: > 6f }, 40f);
            speed = 1f;
            await Pass(0.5f);
            await Look("r-class", room.transform.position, 34f, 52f, 8f, false);
            speed = 4f;
            await Until(() => room.Session == null, 40f);
            speed = 1f;
            await Pass(1f);
            foreach (var card in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).Where(b => b.GetComponentInChildren<TMPro.TMP_Text>() is { text: "?" })) card.onClick.Invoke();
            await Pass(2f);
            await Shot("rh-certificate");
            var hud = Object.FindFirstObjectByType<IdeaHud>();
            HudCall("ClosePopup");
            traits.Certificates.Clear();

            speed = 4f;
            await Build();
            await Until(() => Staff.Workers.All(w => w.gameObject.activeInHierarchy), 60f);
            await Pass(150f);
            speed = 1f;
            await Pass(1f);
            traits.Certificates.Clear();
            await Look("r-4-full", Web(CargoBranch.Cold).transform.position, 34f, 52f, Wide, false);
            await Look("r-warm", Web(CargoBranch.Green).transform.position, 34f, 52f, Wide, false);
            await Look("r-map", new Vector3(66f, 0f, -54f), 330f, 75f, 64f, false);
            HudCall("Show", Enum.Parse(typeof(IdeaHud).GetNestedType("Tab", BindingFlags.NonPublic), "Places"));
            await Pass(1f);
            await Shot("rh-places");
            HudCall("Show", Enum.Parse(typeof(IdeaHud).GetNestedType("Tab", BindingFlags.NonPublic), "Staff"));
            await Pass(1f);
            await Shot("rh-staff");
            HudCall("Show", Enum.Parse(typeof(IdeaHud).GetNestedType("Tab", BindingFlags.NonPublic), "None"));
            Player.Teleport(Web(CargoBranch.Cold).transform.position + new Vector3(-3f, 0.1f, -6.5f), Player.transform.rotation);
            await Pass(2f);
            await Shot("rh-play");

            object HudCall(string method, params object[] args) => typeof(IdeaHud).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(hud, args);
        }


        static async Awaitable Shots()
        {
            speed = 1f;
            await Stage(2);
            var cold = Web(CargoBranch.Cold);
            await Look("s2-closed", cold.transform.position, 34f);
            await OpenShop(CargoBranch.Cold);
            await Pass(2f);
            await Look("s2-open", cold.transform.position, 34f, 52f, 15f);
            await Look("s2-top", new Vector3(66f, 0f, -54f), 330f, 75f, 44f);
            foreach (var kind in new[] { StationKind.Open, StationKind.Pack, StationKind.Pack }) cold.AutoPlace(kind);
            await Pass(2f);
            await Look("s2-grown", cold.transform.position, 34f, 52f, 15f);
            speed = 4f;
            await Build();
            await Until(() => Staff.Workers.All(w => w.gameObject.activeInHierarchy), 60f);
            await Pass(90f);
            speed = 1f;
            await Pass(1f);
            await Look("s3-cold", Web(CargoBranch.Cold).transform.position, 34f);
            await Look("s3-warm", Web(CargoBranch.Green).transform.position, 34f);
            await Look("s3-cold-near", Web(CargoBranch.Cold).transform.position + Vector3.left * 5f, 18f);
            await Look("s3-top", new Vector3(66f, 0f, -54f), 330f, 75f, 66f);
            await Look("s3-academy", new Vector3(96f, 0f, -54f), 26f);
            Player.Teleport(Web(CargoBranch.Cold).transform.position + new Vector3(-7f, 0.1f, -6f), Player.transform.rotation);
            await Pass(2f);
            await Shot("s3-play");
        }

        /// <summary>[최종 형태] 배치만 본다: 위에서 한 장 + 구역마다 한 장. 선반이 차고 알바가 흩어진 뒤.</summary>
        static async Awaitable Layout()
        {
            speed = 4f;
            await Build();
            await Until(() => Staff.Workers.All(w => w.gameObject.activeInHierarchy), 60f);
            await Pass(90f);
            speed = 1f;
            await Pass(1f);
            foreach (var group in Object.FindObjectsByType<Shelf>(FindObjectsSortMode.None).GroupBy(s => $"{s.Item.Id}{(s.transform.position.z > -55f ? "위" : "아래")}").OrderBy(g => g.Key))
                Note($"적재함 {group.Key}: {string.Join(" ", group.OrderBy(s => -s.transform.position.z).ThenBy(s => s.transform.position.x).Select(s => s.Stored))}");
            await Look("lay-map", new Vector3(66f, 0f, -54f), 330f, 89.9f, 62f, false);
            await Look("lay-top", new Vector3(66f, 0f, -54f), 330f, 75f, 62f, false);
            foreach (var (name, x, z) in new[] { ("west-n", 24f, -28f), ("west", 24f, -54f), ("mid-n", 58f, -28f), ("mid", 58f, -54f), ("mid-s", 58f, -80f), ("east-n", 106f, -28f), ("east", 106f, -54f), ("east-s", 106f, -80f) })
                await Look($"lay-{name}", new Vector3(x, 0f, z), 60f, 52f, 17f, false);
        }

        /// <summary>카메라를 그 자리로 옮겨 한 장 (플레이어를 안 따라가게 잠깐 멈춤).</summary>
        static async Awaitable Look(string name, Vector3 at, float distance, float pitch = 52f, float size = 0f, bool hud = true)
        {
            var rig = Camera.main.GetComponent<Cameras.CameraRig>();
            rig.enabled = false;
            var turn = Quaternion.Euler(pitch, 0f, 0f);
            var (far, normal) = (Camera.main.farClipPlane, Camera.main.orthographicSize);
            if (size > 0f) Camera.main.orthographicSize = size; // 평행 투영이라 멀리 가도 넓게 안 보인다
            Camera.main.farClipPlane = 900f;
            Camera.main.transform.SetPositionAndRotation(at - turn * Vector3.forward * distance, turn);
            await Awaitable.NextFrameAsync();
            await Shot(name, hud);
            (Camera.main.farClipPlane, Camera.main.orthographicSize) = (far, normal);
            rig.enabled = true;
        }

        static Awaitable Shot(string name, bool hud = true) => IdeaProbe.Shot(name, SessionState.GetString(ShotKey, ""), hud);
    }
}
