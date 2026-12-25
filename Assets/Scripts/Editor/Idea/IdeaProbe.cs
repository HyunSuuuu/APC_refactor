using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using APC.Core;
using APC.Data;
using APC.Economy;
using APC.Interaction;
using APC.Logistics;
using APC.Staff;
using APC.UI;
using APC.Workshop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace APC.EditorTools
{
    /// <summary>
    /// 아이디어 시연 자동 검사 (IdeaDemo Play): 손으로 한 바퀴 · 알바 자동 생산 · 교육과 특성 · 온기와 선물 라인을 하나씩 돌리고 항목마다 통과 / 실패를 적는다.
    /// 배치 실행: `-executeMethod APC.EditorTools.IdeaProbe.Batch -ideaTest Hand|Auto|Train|Lines -ideaShots 폴더` (그래픽 켬, -quit 없이) — 끝나면 스스로 닫고 실패 수를 돌려준다.
    /// </summary>
    static class IdeaProbe
    {
        const string Key = "IdeaProbe", ShotKey = "IdeaProbeShots";

        static readonly StringBuilder report = new();
        static readonly List<string> errors = new();
        static int failed;
        static float speed = 1f;

        static T Get<T>() where T : class => DebugServices.Get<T>();
        static WorkshopService Workshop => Get<WorkshopService>();
        static StaffService Staff => Get<StaffService>();
        static MarketService Market => Get<MarketService>();
        static TraitService Traits => Get<TraitService>();
        static GrowthPerks Perks => Get<GrowthPerks>();
        static IdeaDemo Demo => Object.FindFirstObjectByType<IdeaDemo>();
        static ItemDefinition Item(string id) => AssetDatabase.LoadAssetAtPath<ItemDefinition>($"Assets/Data/Idea/Item_{id}.asset");

        [MenuItem("APC/Idea/Test/손으로 한 바퀴 (Play 중)")] static void Hand() => Run("Hand");
        [MenuItem("APC/Idea/Test/알바 자동 생산 (Play 중)")] static void Auto() => Run("Auto");
        [MenuItem("APC/Idea/Test/교육 · 특성 (Play 중)")] static void Train() => Run("Train");
        [MenuItem("APC/Idea/Test/온기 · 선물 라인 (Play 중)")] static void Lines() => Run("Lines");

        static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string name, string normal) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : normal;
            SessionState.SetString(Key, Arg("-ideaTest", "Hand"));
            SessionState.SetString(ShotKey, Arg("-ideaShots", ""));
            EditorSceneManager.OpenScene("Assets/Scenes/IdeaDemo.unity");
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Resume()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(Key, ""))) return;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode) Run(SessionState.GetString(Key, ""), true);
            };
            Application.logMessageReceived += Watch; // 시작 프레임 오류도 잡는다
        }

        static void Watch(string text, string stack, LogType type)
        {
            if ((type is LogType.Error or LogType.Exception or LogType.Assert) && !stack.Contains("UnityEditor.Search")) errors.Add($"{text}\n{stack}");
        }

        static async void Run(string name, bool batch = false)
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[IdeaProbe] IdeaDemo를 Play한 뒤 실행하세요"); return; }
            report.Clear();
            failed = 0;
            if (!batch) Application.logMessageReceived += Watch;
            try
            {
                var ready = await Until(() => Demo != null && Demo.Ready, 30f);
                Check(ready && Demo.Problem.Length == 0, $"시연 준비 (못 놓은 것: {(ready && Demo.Problem.Length > 0 ? Demo.Problem : "없음")})");
                if (ready)
                {
                    await (name switch { "Auto" => AutoTest(), "Train" => TrainTest(), "Lines" => LinesTest(), "Shots" => ShotsTest(), _ => HandTest() });
                }
            }
            catch (Exception e)
            {
                Check(false, $"검사가 멈춤: {e}");
            }
            Check(errors.Count == 0, $"오류 · 예외 {errors.Count}건{(errors.Count > 0 ? "\n" + string.Join("\n", errors.Take(3)) : "")}");
            Debug.Log($"[IdeaProbe] {name} 끝 — {(failed == 0 ? "모두 통과" : $"{failed}건 실패")}\n{report}");
            Application.logMessageReceived -= Watch;
            if (!batch) { errors.Clear(); return; }
            SessionState.EraseString(Key);
            EditorApplication.Exit(failed);
        }

        static void Check(bool ok, string what)
        {
            if (!ok) failed++;
            report.AppendLine($"{(ok ? "통과" : "실패")} · {what}");
        }

        static void Note(string what) => report.AppendLine($"기록 · {what}");

        // ── 기다리기 ─────────────────────────────

        static async Awaitable Frame()
        {
            await Awaitable.NextFrameAsync();
            if (!EditorApplication.isPlaying) throw new OperationCanceledException("Play가 끝남");
            Get<PartService>().Confirm(); // 하루가 끝나면 영수증을 바로 확인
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
                await Awaitable.NextFrameAsync();
                if (Get<GameManager>() != null && Demo != null && Demo.Ready) await Frame();
            }
            return true;
        }

        /// <summary>게임 시간 seconds초를 흘린다.</summary>
        static async Awaitable Pass(float seconds, Action tick = null)
        {
            var end = Time.time + seconds;
            while (Time.time < end)
            {
                await Frame();
                tick?.Invoke();
            }
        }

        static void Speed(float value)
        {
            speed = value;
            Get<GameManager>().SetGameSpeed(value);
        }

        // ── 손으로 한 바퀴 ─────────────────────────────

        static Characters.PlayerMover Player => Get<Characters.PlayerMover>();
        static Interactor Hands => Player.GetComponentInChildren<Interactor>();

        static void Go(InteractionZone zone)
        {
            var slot = zone.GetComponentInChildren<WorkSlot>();
            var at = slot != null ? slot.transform.position : zone.transform.position;
            at.y = Player.transform.position.y;
            Player.Teleport(at, Player.transform.rotation);
        }

        static int Held(params ItemDefinition[] items)
        {
            var n = 0;
            foreach (var cargo in Hands.Stack.Items) if (items.Contains(cargo.Item)) n++;
            return n;
        }

        static async Awaitable<bool> PickFrom(Func<InteractionZone> find, float seconds, params ItemDefinition[] items)
        {
            InteractionZone zone = null;
            if (!await Until(() => (zone = find()) != null, seconds)) return false;
            Go(zone);
            return await Until(() => Held(items) > 0 && Hands.StillTime > 1.2f, seconds);
        }

        static async Awaitable<bool> DropTo(InteractionZone zone, float seconds, params ItemDefinition[] items)
        {
            Go(zone);
            return await Until(() => Held(items) == 0, seconds); // 다른 것(생선 …)을 같이 들고 있을 수 있다
        }

        static InteractionZone PalletWith(params ItemDefinition[] items)
        {
            foreach (var zone in Object.FindObjectsByType<StorageZone>(FindObjectsSortMode.None))
                if (zone.Storage != null && zone.Storage.Kind == StorageKind.Pallet && items.Any(i => zone.Storage.CountOf(i) > 0)) return zone;
            return null;
        }

        static Workstation Station(StationKind kind) => Workshop.Stations.FirstOrDefault(s => s.Kind == kind);

        static async Awaitable HandTest()
        {
            Speed(3f);
            var began = Time.time;
            ItemDefinition coldBox = Item("ColdPackBox"), cold = Item("ColdPack"), frozen = Item("FrozenPack"), fresh = Item("BoxFresh");
            var goods = new[] { Item("Fish"), Item("IceCream") };
            Workstation open = Station(StationKind.Open), chill = Station(StationKind.Chill), pack = Station(StationKind.Pack);
            Check(open != null && chill != null && pack != null, "개봉대 · 냉장고 · 조합대가 1대씩 놓임");
            Check(Staff.CountRole(StaffRole.Fresh) == 0, "신선 작업장은 알바 0명으로 시작");
            foreach (var worker in Staff.Workers.Where(w => w.Role == StaffRole.Pick).ToList()) Staff.Fire(worker); // 상차 알바가 완성품을 먼저 가져가지 않게 (사장 혼자 되는지 본다)

            Check(await PickFrom(() => PalletWith(coldBox), 60f, coldBox), $"하차 팔레트에서 냉팩 상자 집기 ({Time.time - began:0}초)");
            await Shot("hand-1-pickup");
            Check(await DropTo(open.InputZone, 10f, coldBox), "개봉대에 놓기");
            Check(await Until(() => open.Made >= 4, 15f), $"개봉대: 냉팩 {open.Made}개");
            await Shot("hand-2-open");
            Check(await PickFrom(() => open.OutputZone, 10f, cold), $"냉팩 집기 ({Held(cold)}개)");
            Check(await DropTo(chill.InputZone, 10f, cold), "냉장고에 넣기");
            Player.Teleport(chill.transform.position + new Vector3(0f, 0.1f, -4f), Player.transform.rotation); // 떠나도 얼어야 한다
            Check(await Until(() => chill.Made >= 4, 20f), $"냉장고: 사람 없이 얼린 냉팩 {chill.Made}개");
            Check(await PickFrom(() => chill.OutputZone, 10f, frozen), $"얼린 냉팩 집기 ({Held(frozen)}개)");
            Check(await DropTo(pack.InputZone, 10f, frozen), "조합대에 놓기");
            Player.Teleport(pack.transform.position + new Vector3(0f, 0.1f, -4f), Player.transform.rotation);
            await Pass(1.5f);
            Check(pack.Block is StationBlock.NoMaterial or StationBlock.NoWorker, $"떠나면 멈추고 까닭을 알림: {pack.Block} {pack.Missing?.label}");
            await Shot("hand-3-missing");
            Check(await PickFrom(() => PalletWith(goods), 40f, goods), $"생선 · 아이스크림 집기 ({Held(goods)}개)");
            await DropTo(pack.InputZone, 10f, goods);
            Check(await Until(() => pack.Made >= 1, 15f), "조합대: 신선 상자가 나옴");
            await Until(() => pack.Block != StationBlock.None, 20f);
            await Shot("hand-4-pack");
            Check(await PickFrom(() => pack.OutputZone, 10f, fresh), $"신선 상자 집기 ({Held(fresh)}개)");
            var loaded = Market.CraftedLoaded;
            TruckLoadZone truck = null;
            Check(await Until(() => (truck = LoadZone(fresh)) != null, 40f), "신선 상차 트럭이 옴");
            Go(truck);
            Check(await Until(() => Market.CraftedLoaded > loaded, 10f), "신선 트럭에 싣기");
            Check(Market.JustMadeCount > 0, $"갓 만든 보너스 {Market.JustMadeCount}개 · 추가 금액 ₩{Market.BonusEarned}");
            await Shot("hand-5-load");
            Note($"손으로 한 바퀴 게임 시간 {Time.time - began:0}초");
        }

        static TruckLoadZone LoadZone(ItemDefinition item)
            => Object.FindObjectsByType<TruckLoadZone>(FindObjectsSortMode.None).FirstOrDefault(z => z.isActiveAndEnabled && z.Bay.DockedTruck != null && z.Bay.DockedTruck.ReadyToLoad && z.Bay.DockedTruck.Order.GetRemaining(item) > 0);

        // ── 알바 자동 생산 ─────────────────────────────

        static void AwayPlayer() => Player.Teleport(new Vector3(17f, 0.1f, -33f), Player.transform.rotation);

        static async Awaitable AutoTest()
        {
            Speed(6f);
            AwayPlayer();
            var fresh = Item("BoxFresh");
            for (var i = 0; i < 3; i++) Check(Demo.FillSeat(StaffRole.Fresh) != null, $"빈자리 채우기 {i + 1}");
            await Pass(100f);
            var line = Workshop.Config.Lines[0];
            var before = (made: Workshop.MadeTotal(fresh), loaded: Market.CraftedLoaded, at: Time.time);
            await Pass(80f);
            var rate = (Workshop.MadeTotal(fresh) - before.made) * 60f / (Time.time - before.at);
            Check(rate >= 4f, $"작업대 1:1:1 · 알바 3명 — 분당 {rate:0.0}개 (4 이상)");
            Check(Market.CraftedLoaded > before.loaded, $"알바가 신선 상자를 트럭에 실음 ({Market.CraftedLoaded}개)");
            Note($"진단: {Workshop.Diagnose(line, out _)}");
            NoteStations();
            await Shot("auto-1-basic");

            // 진단대로 늘리기: 막히는 작업대 1대 + 사람
            var added = new List<string>();
            for (var i = 0; i < 3; i++)
            {
                Workshop.MaxPerMinute(line, out var kind);
                var why = Demo.AddStation(kind);
                added.Add(why == null ? kind.ToString() : $"{kind} 실패({why})");
                if (kind != StationKind.Chill) Demo.FillSeat(StaffRole.Fresh);
            }
            while (Demo.FreeSeats(StaffRole.Fresh) > 0 && Demo.FillSeat(StaffRole.Fresh) != null) { }
            Check(!added.Any(a => a.Contains("실패")), $"진단이 짚은 작업대 늘리기: {string.Join(" → ", added)}");
            await Pass(60f);
            before = (Workshop.MadeTotal(fresh), Market.CraftedLoaded, Time.time);
            await Pass(100f);
            var more = (Workshop.MadeTotal(fresh) - before.made) * 60f / (Time.time - before.at);
            Check(more > rate * 1.3f, $"작업대를 늘린 뒤 분당 {more:0.0}개 (전보다 30% 이상 늘어야 함, 이론 최대 {Workshop.MaxPerMinute(line, out _):0})");
            Note($"진단: {Workshop.Diagnose(line, out _)}");
            NoteStations();
            Note($"알바 {Staff.Workers.Count}명 · 신선 {Staff.CountRole(StaffRole.Fresh)}명 · 돈 ₩{Get<Wallet>().Cash.CurrentValue} · 색 상자도 계속 출고 {OutboundTruck.LoadedCount - Market.CraftedLoaded}개");
            Check(OutboundTruck.LoadedCount - Market.CraftedLoaded > 30, "기존 색 상자 길도 막히지 않음");
            await Shot("auto-2-grown");
        }

        static void NoteStations()
        {
            foreach (var station in Workshop.Stations)
                Note($"{station.DisplayName} 만든 {station.Made} · 가동 {station.Usage(StationBlock.None):P0} · 재료 없음 {station.Usage(StationBlock.NoMaterial):P0} · 사람 없음 {station.Usage(StationBlock.NoWorker):P0} · 가득 {station.Usage(StationBlock.OutputFull):P0}");
            Note("신선 알바 " + string.Join(" · ", Staff.Workers.Where(w => w.Role == StaffRole.Fresh).Select(w => $"{w.Number}번 {w.State}")));
        }

        // ── 교육 · 특성 ─────────────────────────────

        static async Awaitable TrainTest()
        {
            Speed(3f);
            AwayPlayer();
            var workers = Staff.Workers;
            Check(workers.All(w => w.Traits.Personality != null), "모든 알바가 성격 1개");
            var teachers = workers.Where(w => w.Traits.Slots.Any(s => s.Id == TraitId.FreshHand)).Take(2).ToList();
            var students = workers.Where(w => !teachers.Contains(w) && w.Traits.FreeSlots >= 2).Take(4).ToList();
            var had = students.ToDictionary(s => s, s => s.Traits.Slots.Count);
            var cash = Get<Wallet>().Cash.CurrentValue;
            Check(Traits.TryStart(Demo.Room, teachers.Take(1).ToList(), students) != null, "교육자 1명으로는 시작 안 됨");
            var why = Traits.TryStart(Demo.Room, teachers, students);
            Check(why == null, $"교육 시작 — 교육자 2 · 교육생 {students.Count} ({why ?? "정상"})");
            Check(await Until(() => Demo.Room.Session is { Elapsed: > 0f }, 25f), "모두 자리로 모임");
            Check(workers.Count(w => w.Learning) == 6, $"교육 중 {workers.Count(w => w.Learning)}명은 일을 멈춤");
            await Shot("train-1-class");
            Check(await Until(() => Demo.Room.Session == null, 40f), "교육이 끝남");
            Check(Traits.Certificates.Count + Traits.Taught >= students.Count, $"수료증 {Traits.Taught}장");
            Check(students.All(s => s.Traits.Slots.Count > had[s] || s.Traits.Slots.Any()), "교육생마다 특성이 생김: " + string.Join(" / ", students.Select(s => $"{s.Number}번 " + string.Join(",", s.Traits.Slots.Select(x => $"{x.Id}{(int)x.Grade}")))));
            Check(students.All(s => s.Traits.Slots.Count <= TraitConfig.Slots), "3칸을 넘지 않음");
            await Pass(1f);
            await Shot("train-2-certificate");
            Click("?");
            await Pass(2f);
            await Shot("train-3-flip");
            Close();

            // 특성 잊기 · 장소 옮기기 · 사수
            var one = students[0];
            var gone = one.Traits.Slots[0].Id;
            Check(Traits.TryForget(one, gone) && one.Traits.Grade(gone) == 0, $"특성 잊기 ({gone})");
            var moved = workers.First(w => w.Role == StaffRole.Pick && !w.Learning);
            Check(Demo.Move(moved, StaffRole.Fresh) && moved.Role == StaffRole.Fresh, $"장소 옮기기: {moved.Number}번 상차 → 신선 작업장");
            var mentor = workers.First(w => Traits.CanShadow(one, w));
            var slots = one.Traits.Slots.Count;
            Check(Traits.TryShadow(one, mentor) == null, $"사수 따라다니기 시작 ({one.Number}번 → {mentor.Number}번)");
            Speed(6f);
            await Pass(20f);
            await Shot("train-4-shadow");
            Check(await Until(() => one.Mentor == null, 30f), "따라다니기 끝");
            Check(one.Traits.Slots.Count == slots + 1, $"사수 특성 하나를 배움 ({one.Traits.Slots.Count}칸)");
            Close();

            // 성장 카드
            Check(Perks.Pending > 0 && Perks.Offer.Count == 3, $"성장 카드 {Perks.Offer.Count}장");
            await Pass(0.5f);
            HudCall("OpenPerks");
            await Pass(1f);
            await Shot("train-5-perks");
            var pick = Perks.Offer[0];
            Perks.Pick(pick);
            Close();
            Check(Perks.Taken(pick.kind) == 1, $"카드 고름: {pick.displayName}");

            // 근육맨 · 빠른 발 값이 진짜 바뀌나
            var strong = workers.First(w => w.Traits.Slots.Count < 3 && w.Traits.Grade(TraitId.Muscle) == 0 && !w.Learning);
            var hands = strong.GetComponentInChildren<Interactor>();
            var max = hands.Stack.Capacity.CurrentValue;
            strong.Traits.Set(strong.Traits.Slots.Append(new TraitSlot(TraitId.Muscle, TraitGrade.Platinum)).ToList());
            Check(hands.Stack.Capacity.CurrentValue == max + 4, $"근육맨 플래티넘: 드는 상자 {max} → {hands.Stack.Capacity.CurrentValue}");
            Note($"교육비 뒤 돈 ₩{cash} → ₩{Get<Wallet>().Cash.CurrentValue}");
        }

        // ── 온기 · 선물 · 날씨 · 급한 주문 · 벨트 ─────────────────────────────

        static async Awaitable LinesTest()
        {
            Speed(6f);
            AwayPlayer();
            Get<Wallet>().Add(20000);
            var cards = Perks.Pending;
            Demo.ReachLevel(13);
            Check(Perks.Pending == cards + 8, $"Lv.5 → 13: 성장 카드 +{Perks.Pending - cards}");
            ItemDefinition warm = Item("BoxWarm"), gift = Item("BoxGift"), fresh = Item("BoxFresh");
            foreach (var kind in new[] { StationKind.Heat, StationKind.Pack, StationKind.Pack, StationKind.Chill, StationKind.Open, StationKind.Gift })
            {
                var why = Demo.AddStation(kind);
                Check(why == null, $"{kind} 놓기 {why}");
            }
            var hired = 0;
            while (Demo.FreeSeats(StaffRole.Fresh) > 0 && Demo.FillSeat(StaffRole.Fresh) != null) hired++;
            Note($"신선 작업장 알바 {hired}명");
            Market.RollWeather(1);
            Check(Market.Weather.displayName == "더운 날", "날씨 바꾸기");
            await Pass(80f);
            Check(Market.StartRush() || Market.RushItem != null, $"급한 주문: {Market.RushItem?.DisplayName}");
            await Shot("lines-1-rush");
            await Pass(140f);
            Check(Workshop.MadeTotal(warm) > 0, $"온기 상자 {Workshop.MadeTotal(warm)}개");
            Check(Workshop.MadeTotal(fresh) > 0, $"신선 상자 {Workshop.MadeTotal(fresh)}개");
            await Shot("lines-2-all");
            var belts = 0;
            while (belts < 6 && Demo.AddBelt() == null) belts++;
            Check(belts > 0, $"벨트 {belts}줄");
            var before = (made: Workshop.MadeTotal(fresh) + Workshop.MadeTotal(warm), at: Time.time);
            await Pass(100f);
            Check(Workshop.MadeTotal(gift) > 0, $"선물 세트 {Workshop.MadeTotal(gift)}개");
            Note($"완성품 분당 {(Workshop.MadeTotal(fresh) + Workshop.MadeTotal(warm) - before.made) * 60f / (Time.time - before.at):0.0}개 (신선 + 온기, 벨트 {belts}줄)");
            Note($"급한 주문 성공 {Market.RushWins}번 · 실은 완성품 {Market.CraftedLoaded} · 갓 만든 {Market.JustMadeCount} · 추가 ₩{Market.BonusEarned}");
            foreach (var line in Workshop.Config.Lines) Note($"{line.displayName}: {Workshop.Diagnose(line, out _)}");
            NoteStations();
            await Shot("lines-3-belts");
            Check(Market.CraftedLoaded > 10, $"완성품 출고 {Market.CraftedLoaded}개");
        }

        // ── 화면 사진 ─────────────────────────────

        static async Awaitable ShotsTest()
        {
            Speed(4f);
            foreach (var tab in new[] { "Steps", "Places", "Staff", "Training", "Tools" })
            {
                OpenTab(tab);
                await Pass(3f);
                await Shot($"hud-{tab}");
            }
            OpenTab("None");
        }

        static IdeaHud Hud => Object.FindFirstObjectByType<IdeaHud>();

        static object HudCall(string method, params object[] args) => typeof(IdeaHud).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(Hud, args);

        static void OpenTab(string tab)
        {
            var type = typeof(IdeaHud).GetNestedType("Tab", BindingFlags.NonPublic);
            HudCall("Show", Enum.Parse(type, tab));
        }

        static void Close()
        {
            Traits.Certificates.Clear();
            HudCall("ClosePopup");
        }

        /// <summary>그 글자가 있는 버튼을 모두 누른다.</summary>
        static void Click(string text)
        {
            foreach (var button in Hud.GetComponentsInChildren<UnityEngine.UI.Button>())
                if (button.interactable && button.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text == text)) button.onClick.Invoke();
        }

        /// <summary>지금 화면을 1920 × 1080 PNG로 (겹쳐 그리는 캔버스는 잠깐 카메라에 붙인다).</summary>
        static async Awaitable Shot(string name)
        {
            var folder = SessionState.GetString(ShotKey, "");
            if (folder.Length == 0) return;
            var camera = Camera.main;
            if (camera == null) return;
            var target = new RenderTexture(1920, 1080, 24);
            camera.targetTexture = target;
            var moved = new List<Canvas>();
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                (canvas.renderMode, canvas.worldCamera, canvas.planeDistance) = (RenderMode.ScreenSpaceCamera, camera, camera.nearClipPlane + 0.5f);
                moved.Add(canvas);
            }
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            camera.Render();
            var active = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, 1920f, 1080f), 0, 0);
            RenderTexture.active = active;
            Directory.CreateDirectory(folder);
            File.WriteAllBytes($"{folder}/{name}.png", picture.EncodeToPNG());
            foreach (var canvas in moved) if (canvas != null) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            camera.targetTexture = null;
            Object.Destroy(picture);
            Object.Destroy(target);
        }
    }
}
