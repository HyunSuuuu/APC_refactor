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
    /// 배치 실행: `-executeMethod APC.EditorTools.IdeaProbe.Batch -ideaTest Hand|Auto|Train|Lines|Effects|Staff|Shots -ideaShots 폴더` (그래픽 켬, -quit 없이) — 쉼표로 이으면 차례로, 끝나면 스스로 닫고 실패 수를 돌려준다.
    /// 열려 있는 에디터에서는 `Begin("Hand,Auto", 폴더)` — 끝나면 Play만 멈춘다.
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
        [MenuItem("APC/Idea/Test/특성 · 성격 효과 · 붙잡기 · 끌어 놓기 (Play 중)")] static void Effects() => Run("Effects");

        static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string name, string normal) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : normal;
            Begin(Arg("-ideaTest", "Hand"), Arg("-ideaShots", ""));
        }

        static void Begin(string tests, string shots)
        {
            SessionState.SetString(Key, tests);
            SessionState.SetString(ShotKey, shots);
            SessionState.SetInt(Key + "Failed", 0);
            EditorSceneManager.OpenScene("Assets/Scenes/IdeaDemo.unity");
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Resume()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(Key, ""))) return;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode) Run(SessionState.GetString(Key, "").Split(',')[0], true);
                else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetString(Key, "").Length > 0) EditorApplication.update += WebProbe.Next;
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
            WebProbe.OnlyGame(true);
            try
            {
                var ready = await Until(() => Demo != null && Demo.Ready, 30f);
                Check(ready && Demo.Problem.Length == 0, $"시연 준비 (못 놓은 것: {(ready && Demo.Problem.Length > 0 ? Demo.Problem : "없음")})");
                if (ready)
                {
                    await (name switch { "Auto" => AutoTest(), "Train" => TrainTest(), "Lines" => LinesTest(), "Shots" => ShotsTest(), "Staff" => StaffTest(), "Effects" => EffectsTest(), _ => HandTest() });
                }
            }
            catch (Exception e)
            {
                Check(false, $"검사가 멈춤: {e}");
            }
            Check(errors.Count == 0, $"오류 · 예외 {errors.Count}건{(errors.Count > 0 ? "\n" + string.Join("\n", errors.Take(3)) : "")}");
            Debug.Log($"[IdeaProbe] {name} 끝 — {(failed == 0 ? "모두 통과" : $"{failed}건 실패")}\n{report}");
            Application.logMessageReceived -= Watch;
            WebProbe.OnlyGame(false);
            if (!batch) { errors.Clear(); return; }
            failed += SessionState.GetInt(Key + "Failed", 0);
            SessionState.SetInt(Key + "Failed", failed);
            var left = SessionState.GetString(Key, "").Split(',').Skip(1).ToArray();
            SessionState.SetString(Key, string.Join(',', left));
            if (left.Length == 0 && WebProbe.Batched) EditorApplication.Exit(failed);
            else EditorApplication.ExitPlaymode();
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
            var limit = Time.realtimeSinceStartup + seconds + 30f;
            while (Time.time < end)
            {
                if (Time.realtimeSinceStartup > limit) throw new TimeoutException($"게임 시간이 멈춤 (timeScale {Time.timeScale})");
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
            Check(Hands.Stack.Items.All(c => c.Item.IsMaterial), "팔레트에 색 상자가 섞여 있어도 작업대 재료를 먼저 집음");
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
            if (pack.Block == StationBlock.NoMaterial) // 처음 팔레트에서 상품까지 같이 집었으면 이미 놓여 있다 (조합대가 차면 더 안 집힌다)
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

        internal static TruckLoadZone LoadZone(ItemDefinition item)
            => Object.FindObjectsByType<TruckLoadZone>(FindObjectsSortMode.None).FirstOrDefault(z => z.isActiveAndEnabled && z.Bay.DockedTruck != null && z.Bay.DockedTruck.ReadyToLoad && z.Bay.DockedTruck.Order.GetRemaining(item) > 0);

        // ── 알바 자동 생산 ─────────────────────────────

        static void AwayPlayer(float x = 34f, float z = -25.5f) => Player.Teleport(new Vector3(x, 0.1f, z), Player.transform.rotation); // 작업대 사이 빈 길 — 화면 가운데에 작업장이 오게

        static async Awaitable AutoTest()
        {
            Speed(6f);
            AwayPlayer();
            var fresh = Item("BoxFresh");
            for (var i = 0; i < 3; i++) Check(Demo.FillSeat(StaffRole.Fresh) != null, $"빈자리 채우기 {i + 1}");
            await Pass(100f);
            var line = Workshop.Config.Lines[0];
            var before = (made: Workshop.MadeTotal(fresh), loaded: Market.CraftedLoaded, at: Time.time);
            var flow = new Flow();
            await Pass(150f, flow.Tick); // 완성품이 4개씩 묶여 나와 짧게 재면 들쭉날쭉하다
            var rate = (Workshop.MadeTotal(fresh) - before.made) * 60f / (Time.time - before.at);
            Check(rate >= 4f, $"작업대 1:1:1 · 알바 3명 — 분당 {rate:0.0}개 (4 이상)");
            Check(Market.CraftedLoaded > before.loaded, $"알바가 신선 상자를 트럭에 실음 ({Market.CraftedLoaded}개)");
            Note($"진단: {Workshop.Diagnose(line, out _)}");
            Note(flow.ToString());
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
            flow = new Flow();
            await Pass(150f, flow.Tick);
            var more = (Workshop.MadeTotal(fresh) - before.made) * 60f / (Time.time - before.at);
            Check(more > rate * 1.3f, $"작업대를 늘린 뒤 분당 {more:0.0}개 (전보다 30% 이상 늘어야 함, 이론 최대 {Workshop.MaxPerMinute(line, out _):0})");
            Note($"진단: {Workshop.Diagnose(line, out _)}");
            Note(flow.ToString());
            NoteStations();
            Note($"알바 {Staff.Workers.Count}명 · 신선 {Staff.CountRole(StaffRole.Fresh)}명 · 돈 ₩{Get<Wallet>().Cash.CurrentValue} · 색 상자도 계속 출고 {OutboundTruck.LoadedCount - Market.CraftedLoaded}개");
            Check(OutboundTruck.LoadedCount - Market.CraftedLoaded > 30, "기존 색 상자 길도 막히지 않음");
            await Shot("auto-2-grown");
        }

        /// <summary>재료가 어디서 끊기나: 1초마다 모아 평균 — 트럭에서 내린 수 · 팔레트에 있는 재료 · 신선 알바가 무엇을 하나.</summary>
        sealed class Flow
        {
            readonly float began = Time.time;
            readonly int taken = InboundTruck.TakenCount;
            readonly Dictionary<string, int> doing = new();
            readonly MaterialLine line = Workshop.Config.Lines[0];
            readonly Dictionary<StaffWorker, int> peak = new();
            readonly Dictionary<StaffWorker, string> carrying = new();
            readonly Dictionary<string, (int trips, int items)> trips = new();
            float next, goods, packs, color, stockGoods, stockPacks;
            int samples, people;

            public void Tick()
            {
                foreach (var worker in Staff.Workers.Where(w => w.Role == StaffRole.Fresh)) // 한 번에 몇 개씩 나르나
                {
                    var held = worker.Stack.Count.CurrentValue;
                    if (held > peak.GetValueOrDefault(worker))
                    {
                        peak[worker] = held;
                        carrying[worker] = worker.Stack.Items[0].Item.DisplayName;
                    }
                    if (held > 0 || peak.GetValueOrDefault(worker) == 0) continue;
                    var trip = trips.GetValueOrDefault(carrying[worker]);
                    trips[carrying[worker]] = (trip.trips + 1, trip.items + peak[worker]);
                    peak[worker] = 0;
                }
                if (Time.time < next) return;
                next = Time.time + 1f;
                samples++;
                foreach (var storage in Get<Registry<SharedStorage>>())
                {
                    if (storage.Kind != StorageKind.Pallet) continue;
                    var g = line.goods.Sum(storage.CountOf);
                    var p = storage.CountOf(line.packBox);
                    goods += g;
                    packs += p;
                    color += storage.Stored - g - p;
                }
                stockGoods += line.goods.Sum(Workshop.Stock);
                stockPacks += Workshop.Stock(line.packBox) * line.packPerBox + line.packs.Sum(Workshop.Stock);
                foreach (var worker in Staff.Workers.Where(w => w.Role == StaffRole.Fresh))
                {
                    people++;
                    var what = worker.State == StaffWorker.Phase.Moving ? worker.Stack.Count.CurrentValue > 0 ? "나르는 중" : "빈손 이동" : worker.State.ToString();
                    doing[what] = doing.GetValueOrDefault(what) + 1;
                }
            }

            public override string ToString() => $"하차 분당 {(InboundTruck.TakenCount - taken) * 60f / (Time.time - began):0.0}개 · 팔레트 평균 상품 {goods / samples:0.0} · 냉팩 상자 {packs / samples:0.0} · 색 {color / samples:0.0} · 라인 재고 상품 {stockGoods / samples:0} · 팩 {stockPacks / samples:0} · 신선 알바 {string.Join(" · ", doing.OrderByDescending(d => d.Value).Select(d => $"{d.Key} {(float)d.Value / people:P0}"))} · 한 번에 {string.Join(" · ", trips.Select(t => $"{t.Key} {(float)t.Value.items / t.Value.trips:0.0}개×{t.Value.trips}번"))}";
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
            AwayPlayer(18f, -34f);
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

        // ── 온기 · 선물 · 날씨 · 급한 주문 ─────────────────────────────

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
            Market.StartRush();
            var rush = Market.RushItem;
            var before = (made: Workshop.MadeTotal(fresh) + Workshop.MadeTotal(warm), at: Time.time);
            await Pass(100f);
            Check(Workshop.MadeTotal(gift) > 0, $"선물 세트 {Workshop.MadeTotal(gift)}개");
            Note($"완성품 분당 {(Workshop.MadeTotal(fresh) + Workshop.MadeTotal(warm) - before.made) * 60f / (Time.time - before.at):0.0}개 (신선 + 온기)");
            Check(Market.RushWins > 0, $"급한 주문 성공 {Market.RushWins}번 (마지막: {rush?.DisplayName})");
            Note($"급한 주문 {Market.RushCount}개 / {Workshop.Config.RushSeconds:0}초 · 실은 완성품 {Market.CraftedLoaded} · 갓 만든 {Market.JustMadeCount} · 추가 ₩{Market.BonusEarned}");
            foreach (var line in Workshop.Config.Lines) Note($"{line.displayName}: {Workshop.Diagnose(line, out _)}");
            NoteStations();
            await Shot("lines-3-end");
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

        /// <summary>기존 인사 화면(공고 · 배치 · 목록 · 알바 명찰)에서 특성과 신선 작업장 알바가 문제없는지.</summary>
        static async Awaitable StaffTest()
        {
            Speed(1f);
            for (var i = 0; i < 2; i++) Demo.FillSeat(StaffRole.Fresh);
            var popup = Object.FindFirstObjectByType<ContractPopup>(FindObjectsInactive.Include);
            popup.Open(APC.Contracts.Desk.Hr);
            Check(Staff.TryPost(), "공고 올리기");
            await Pass(1f);
            Check(Staff.Candidates.All(c => c.Stats.personalities is { Length: 1 }), "후보마다 성격 1개");
            Check(Staff.Candidates.SelectMany(c => c.Traits).All(t => t.Grade == TraitGrade.Silver), "후보 특성은 실버까지");
            await Shot("staff-1-hire");
            var people = Staff.Workers.Count;
            Check(Staff.TryHire(Staff.Candidates[0], out var block) && Staff.Workers.Count == people + 1, $"고용 ({block})");
            var recruit = Staff.Workers[people];
            Check(Demo.Move(recruit, StaffRole.Fresh), "대기 명단 → 신선 작업장");
            foreach (var tab in new[] { ContractPopup.Tab.Roster, ContractPopup.Tab.List })
            {
                typeof(ContractPopup).GetMethod("SelectTab", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.Invoke(popup, new object[] { tab, false });
                await Pass(0.8f);
                await Shot($"staff-2-{tab}");
            }
            popup.Close();
            await Pass(1f);
            StaffInfoSheet.Show(Staff.Workers.First(w => w.Role == StaffRole.Fresh && !w.OffDuty));
            await Pass(1.5f);
            await Shot("staff-3-sheet");
            StaffInfoSheet.Hide();

            // 세로 화면
            portrait = true;
            foreach (var tab in new[] { "Places", "Training" })
            {
                OpenTab(tab);
                await Pass(1f);
                await Shot($"portrait-{tab}");
            }
            OpenTab("None");
            HudCall("OpenPerks");
            await Pass(1f);
            await Shot("portrait-perks");
            Close();
            portrait = false;
        }

        // ── 특성 · 성격 효과 하나씩, 끌어 놓기, 붙잡기 ─────────────────────────────

        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>감춰진 값 읽기 (`mover.Speed`처럼 점으로 잇는다).</summary>
        static object Read(object from, string path)
        {
            foreach (var name in path.Split('.'))
            {
                var type = from.GetType();
                from = type.GetProperty(name, Any) is { } property ? property.GetValue(from) : type.GetField(name, Any)!.GetValue(from);
            }
            return from;
        }

        static object Call(object on, string method, params object[] args) => on.GetType().GetMethod(method, Any)!.Invoke(on, args);

        static async Awaitable EffectsTest()
        {
            Speed(2f);
            AwayPlayer(18f, -34f);
            var workers = Staff.Workers;
            var parts = Get<PartService>();

            // 특성 하나씩 플래티넘으로 — 값이 진짜 바뀌나
            var one = workers.First(w => w.Role == StaffRole.Sort);
            Call(one.Traits, "SetPersonality", new object[] { Array.Empty<Personality>() });
            void Give(params TraitId[] ids) => one.Traits.Set(ids.Select(i => new TraitSlot(i, TraitGrade.Platinum)).ToList());
            float Now(string path) => Convert.ToSingle(Read(one, path));
            Give();
            float walk = Now("mover.Speed"), stress = one.Stress.Max, work = Now("interactor.WorkSpeed");
            var wage = one.Traits.ApplyWage(100);
            Give(TraitId.SwiftFoot);
            Check(Mathf.Approximately(Now("mover.Speed"), walk * 1.35f), $"빠른 발: 이동 {walk:0.00} → {Now("mover.Speed"):0.00} m/s");
            Give(TraitId.IronMental);
            Check(Mathf.Approximately(one.Stress.Max, stress + 80f), $"강철 멘탈: 스트레스 최대 {stress} → {one.Stress.Max}");
            Give(TraitId.FreshHand);
            Check(Mathf.Approximately(Now("interactor.WorkSpeed"), work * 1.7f), $"신선 담당: 작업 속도 {work} → {Now("interactor.WorkSpeed")}배");
            Give(TraitId.Handy);
            Check(Mathf.Approximately(one.Traits.RepairSeconds(60f), 15f), $"뚝딱이: 수리 60 → {one.Traits.RepairSeconds(60f)}초");
            Give(TraitId.Thrifty);
            Check(one.Traits.ApplyWage(100) == Mathf.RoundToInt((100 + 6) * 0.7f) && wage == 100, $"짠돌이: 일급 100 → {one.Traits.ApplyWage(100)} (등급값 +6 뒤 −30%)");
            Give(TraitId.Mindless);
            var skipped = Enumerable.Range(0, 2000).Count(_ => (bool)Call(one.Traits, "RollNoStress")) / 2000f;
            Check(Mathf.Abs(skipped - 0.35f) < 0.05f, $"무념무상: 스트레스 안 오름 {skipped:P0} (35%)");
            Give();

            // 성격: 야행성은 새벽에만 빠르다 · 도벽은 가끔 값의 절반을 슬쩍한다
            Call(one.Traits, "SetPersonality", new object[] { new[] { Personality.Nocturnal } });
            int day = Convert.ToInt32(Read(one, "Traits.MoveSteps")), dayPart = parts.Part.CurrentValue;
            Check(day == -1, $"야행성: {dayPart}파트(낮) 이동 {day}단계");

            Call(one.Traits, "SetPersonality", new object[] { new[] { Personality.Kleptomaniac } });
            Check(Now("interactor.TheftChance") > 0f && one.Traits.ApplyWage(100) == 80, $"도벽: 슬쩍할 확률 {Now("interactor.TheftChance"):P0} · 일급 100 → {one.Traits.ApplyWage(100)}");
            var red = workers.First(w => w.Role == StaffRole.Pick);
            foreach (var worker in workers.Where(w => w.Role == StaffRole.Pick && w != red).ToList()) Staff.Fire(worker);
            var hand = (Interactor)Read(red, "interactor");
            Orders.Order order = null;
            int count = 0, money = 0;
            Check(await Until(() =>
            {
                hand.TheftChance = 1f; // 늘 슬쩍하게
                foreach (var o in Get<Orders.OrderService>().Orders)
                    if (order == null && o.State.CurrentValue == Orders.OrderState.Docked && o.LoadedCount == 0 && o.Lines.All(l => l.Company.name.Length == "Company_A".Length)) order = o;
                if (order == null) return false;
                (count, money) = (order.LoadedCount, order.GetReward());
                return count >= 3;
            }, 60f), $"도벽 알바가 트럭에 실음 ({count}개)");
            var full = order == null ? 0 : order.Lines.Sum(l => l.Loaded * l.Company.ContractUnitPrice);
            Check(money > 0 && Mathf.Abs(money - full * 0.5f) <= count, $"도벽(늘 슬쩍하게 바꾼 값): ₩{full} → ₩{money}");
            Call(red.Traits, "SetPersonality", new object[] { Array.Empty<Personality>() });

            // 끌어 놓기: 손가락 대신 놓는 순간부터 (놓은 자리 → 장소 바꾸기 → 그 작업대에서 일하기)
            var dragger = Object.FindFirstObjectByType<Controls.StaffDragger>();
            void DropAt(StaffWorker worker, Vector3 at)
            {
                Call(worker, "BeginDrag");
                foreach (var (field, value) in new (string, object)[] { ("dragged", worker), ("startPosition", worker.transform.position), ("lastGround", at) })
                    typeof(Controls.StaffDragger).GetField(field, Any)!.SetValue(dragger, value);
                Call(dragger, "Drop");
            }
            var moved = workers.First(w => w.Role == StaffRole.Scan);
            DropAt(moved, new Vector3(18f, 0f, -30f));
            Check(moved.Role == StaffRole.Scan, "빈 바닥에 놓으면 장소가 그대로");
            var open = Station(StationKind.Open);
            DropAt(moved, open.InputZone.transform.position);
            Check(moved.Role == StaffRole.Fresh, $"알바를 개봉대에 놓으면 신선 작업장으로 ({moved.Number}번)");
            Check(await Until(() => (InteractionZone)Read(moved, "job.ScanStation") is StationInputZone || moved.GetComponentInChildren<Interactor>().Stack.Items.Any(), 60f), "놓은 알바가 신선 작업장 일을 시작");
            await Shot("effects-1-drop");

            // 조건 특성: 위기 감지 = 하차 팔레트 90%
            var alert = workers.First(w => w.Traits.Grade(TraitId.Alert) > 0);
            foreach (var worker in workers.Where(w => w.Role is StaffRole.Scan or StaffRole.Sort or StaffRole.Fresh).ToList()) Staff.Fire(worker);
            Speed(6f);
            var off = Convert.ToSingle(Read(alert, "mover.Speed"));
            Check(await Until(() => alert.Traits.Active != null && alert.Traits.Active.id == TraitId.Alert, 60f), $"위기 감지가 켜짐 — 이동 {off:0.00} → {Convert.ToSingle(Read(alert, "mover.Speed")):0.00} m/s · {alert.Number}번 {alert.Role} {alert.State} 퇴근 {alert.OffDuty} · 팔레트 {string.Join(" ", Object.FindObjectsByType<SharedStorage>(FindObjectsSortMode.None).Where(p => p.Kind == StorageKind.Pallet).Select(p => $"{p.Stored}/{p.Limit}"))} · 하차 알바 {Staff.CountRole(StaffRole.Unload)}명");
            await Shot("effects-2-alert");

            // 붙잡기: 소파가 다 차 못 쉬는 특성 알바
            Speed(2f);
            foreach (var worker in workers.ToList()) if (worker != alert) Staff.Fire(worker);
            var guests = new List<StaffWorker>();
            for (var i = 0; i < 12; i++) if (Demo.FillSeat(i % 2 == 0 ? StaffRole.Pick : StaffRole.Sort) is { } guest) guests.Add(guest);
            foreach (var guest in guests) guest.Traits.Set(new[] { new TraitSlot(TraitId.IronMental, TraitGrade.Silver) });
            StaffWorker leaving = null;
            void Tire(StaffWorker worker) => Call(worker.Stress, "Restore", 999f);
            foreach (var guest in guests) Tire(guest);
            Check(await Until(() =>
            {
                foreach (var guest in guests) if (!guest.Fired && guest.State == StaffWorker.Phase.Resting) Tire(guest); // 쉬는 알바가 자리를 안 비우게
                return (leaving = Traits.Leaving) != null;
            }, 60f), $"쉴 자리가 다 차서 특성 알바가 그만두려 함 ({leaving?.Number}번 · {string.Join(",", guests.Where(g => !g.Fired).GroupBy(g => g.State).Select(g => $"{g.Key} {g.Count()}명"))})");
            if (leaving == null) return;
            await Shot("effects-3-leaving");
            var cash = Get<Wallet>().Cash.CurrentValue;
            Click("붙잡기", false); // 화면 단추로
            Check(leaving.Traits.Held && !leaving.Stress.Full, $"붙잡기: ₩{cash - Get<Wallet>().Cash.CurrentValue} · 스트레스 {leaving.Stress.Value:0}/{leaving.Stress.Max:0}");
            await Pass(3f);
            Check(!leaving.Fired && Traits.Leaving != leaving, "붙잡은 알바가 남아 있음"); // 줄에 있던 다음 알바가 이어서 뜰 수 있다
            Check(!(bool)Call(Traits, "Excuse", leaving) && (bool)Call(Traits, "Excuse", guests.First(g => !g.Fired && !g.Traits.Held)), "일급이 밀려도 특성 알바는 한 번만 참음");

            // 야행성: 새벽 파트까지 흘린다
            Speed(8f);
            Call(alert.Traits, "SetPersonality", new object[] { new[] { Personality.Nocturnal } });
            Check(await Until(() => parts.Part.CurrentValue == 3, 80f), "새벽 파트가 됨");
            Check(Convert.ToInt32(Read(alert, "Traits.MoveSteps")) == 3, $"야행성: 새벽 이동 +{Read(alert, "Traits.MoveSteps")}단계");
        }

        internal static bool portrait;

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
        static void Click(string text, bool whole = true)
        {
            foreach (var button in Hud.GetComponentsInChildren<UnityEngine.UI.Button>())
                if (button.interactable && button.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => whole ? t.text == text : t.text.Contains(text))) button.onClick.Invoke();
        }

        /// <summary>지금 화면을 1920 × 1080 PNG로 (겹쳐 그리는 캔버스는 잠깐 카메라에 붙인다).</summary>
        static Awaitable Shot(string name) => Shot(name, SessionState.GetString(ShotKey, ""));

        /// <param name="hud">false = 화면 글씨 · 버튼 없이 맵만.</param>
        internal static async Awaitable Shot(string name, string folder, bool hud = true)
        {
            if (folder.Length == 0) return;
            var camera = Camera.main;
            if (camera == null) return;
            var (width, height) = portrait ? (1080, 1920) : (1920, 1080);
            var target = new RenderTexture(width, height, 24);
            camera.targetTexture = target;
            var moved = new List<Canvas>(); // 상자는 프레임마다 따로 그린다(CargoRenderer) — 카메라를 직접 부르지 않고 게임이 그리게 둔다
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!hud || !canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                (canvas.renderMode, canvas.worldCamera, canvas.planeDistance) = (RenderMode.ScreenSpaceCamera, camera, camera.nearClipPlane + 0.5f);
                canvas.sortingOrder += 1000; // 월드 말풍선보다 위
                moved.Add(canvas);
            }
            var panel = moved.SelectMany(c => c.GetComponentsInChildren<RectTransform>()).FirstOrDefault(t => t.name == "SelectPanel"); // 배치 화면이 화면 좌표로 옮기는 아이콘 → 카메라 앞 좌표로
            void Bring()
            {
                if (panel != null && Mathf.Approximately(panel.position.z, 0f)) panel.position = camera.ScreenToWorldPoint(new Vector3(panel.position.x, panel.position.y, camera.nearClipPlane + 0.5f));
            }
            Canvas.preWillRenderCanvases += Bring;
            for (var i = 0; i < 12; i++) await Awaitable.NextFrameAsync(); // 배치가 새 크기에 맞을 때까지
            Canvas.preWillRenderCanvases -= Bring;
            var active = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            RenderTexture.active = active;
            Directory.CreateDirectory(folder);
            File.WriteAllBytes($"{folder}/{name}.png", picture.EncodeToPNG());
            foreach (var canvas in moved) if (canvas != null) (canvas.renderMode, canvas.sortingOrder) = (RenderMode.ScreenSpaceOverlay, canvas.sortingOrder - 1000);
            camera.targetTexture = null;
            Object.Destroy(picture);
            Object.Destroy(target);
        }
    }
}
