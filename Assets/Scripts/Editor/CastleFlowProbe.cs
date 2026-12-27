using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using APC.Core;
using APC.Data;
using APC.Debugging;
using APC.Interaction;
using APC.Logistics;
using APC.Orders;
using APC.Rail;
using APC.Site;
using APC.Staff;
using R3;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 성 물류 측정 (NewGame Play용): [최종 형태]로 만들고 4배속 · 실제 5분을 돌려 막히는 곳이 없는지 잰다. 끝나면 항목마다 통과 / 실패를 적는다.
    /// 저장은 막고 시작한다. 30초마다 어디에 상자가 있는지도 적는다.
    /// R15: 원본 정적 Instance · All → 디버그 조회(`DebugServices`).
    /// </summary>
    static class CastleFlowProbe
    {
        const float Speed = 4f;

        static StaffService Staff => DebugServices.Get<StaffService>();
        static OrderService Orders => DebugServices.Get<OrderService>();
        static TrainService Trains => DebugServices.Get<TrainService>();
        static Warehouse Store => DebugServices.Get<Warehouse>();
        static FullMap Map => DebugServices.Get<FullMap>();
        static Registry<T> All<T>() where T : class => DebugServices.Get<Registry<T>>();

        [MenuItem("APC/Test/성 물류 측정 (4배속 5분)")]
        static void Full() => _ = Run(300f);

        [MenuItem("APC/Test/성 물류 훑어보기 (4배속 1분)")]
        static void Quick() => _ = Run(60f);

        [MenuItem("APC/Test/성 물류 적은 인원 (보관 1명 · 4배속 1분)")]
        static void One() => Few(1, false);

        [MenuItem("APC/Test/성 물류 적은 인원 (하차 · 보관 · 상차 1명씩 · 4배속 1분)")]
        static void OneEach() => Few(1, true);

        [MenuItem("APC/Test/성 물류 적은 인원 (보관 3명 · 4배속 1분)")]
        static void Three() => Few(3, false);

        /// <summary>보관 알바를 몇 명만 남겨도 흐름이 멈추지 않고 구역을 오가며 집는가.</summary>
        static async void Few(int keep, bool everyRole)
        {
            if (!await Ready()) return;
            foreach (var role in Staff.Workers.Where(w => everyRole || w.Role == StaffRole.Sort).GroupBy(w => w.Role).ToList())
                foreach (var worker in role.OrderBy(w => w.OffDuty).Skip(keep)) Staff.Fire(worker);
            var held = new Dictionary<StaffWorker, int>();
            var picked = new Dictionary<WorkZone, int>();
            var lastAt = 0f;
            var start = Time.realtimeSinceStartup;
            Time.timeScale = Speed;
            var began = Time.time;
            var gap = 0f; // 가장 오래 아무도 안 집은 시간
            while (EditorApplication.isPlaying && Time.realtimeSinceStartup - start < 60f)
            {
                await Awaitable.NextFrameAsync();
                if (!EditorApplication.isPlaying) return;
                if (Time.timeScale == 1f) Time.timeScale = Speed;
                foreach (var worker in Staff.Workers)
                {
                    if (worker.Role != StaffRole.Sort) continue;
                    var hand = worker.GetComponentInChildren<Interactor>(true);
                    var count = hand.Stack.Count.CurrentValue;
                    if (count > held.GetValueOrDefault(worker) && hand.CurrentZone is CargoZone at)
                    {
                        var zone = DebugServices.Get<StaffZones>().Of(at);
                        picked[zone] = picked.GetValueOrDefault(zone) + count - held.GetValueOrDefault(worker);
                        lastAt = Time.time - began;
                    }
                    held[worker] = count;
                }
                gap = Mathf.Max(gap, Time.time - began - lastAt);
            }
            Time.timeScale = 1f;
            var ok = picked.Count(p => p.Key != WorkZone.None) >= 2 && gap < 90f;
            Debug.Log($"[물류] 측정 끝 — 보관 {keep}명 {(ok ? "통과" : "실패")}\n{(ok ? "통과" : "실패")} · 집은 상자 {string.Join(" ", picked.Select(p => $"{p.Key}{p.Value}"))} (두 구역 이상 — 1분에 다섯 곳을 다 돌지는 못한다) · 아무도 안 집은 가장 긴 시간 {gap:0}초 (90 안)\n기록 · {Snapshot()}");
        }

        /// <summary>짧게 돌리면 출고 수 · 첫 출고는 실패로 나온다 — 막힌 곳을 찾을 때만.</summary>
        internal static async Awaitable<string> Run(float seconds)
        {
            if (!await Ready()) return null;
            var (departed, wrong, firstAt) = (0, 0, -1f);
            var sent = new Dictionary<string, int>();
            var began = Time.time;
            using var orders = Orders.OnRemoved.Subscribe(order =>
            {
                if (firstAt < 0f) firstAt = Time.time - began;
                departed++;
                foreach (var line in order.Lines) sent[line.Item.Id] = sent.GetValueOrDefault(line.Item.Id) + line.Loaded;
            });
            void Watch(string text, string _, LogType type)
            {
                if (text.StartsWith("[OutboundTruck]") || type is LogType.Error or LogType.Exception) wrong++;
            }
            Application.logMessageReceived += Watch;

            var (startCount, taken, loaded, over) = (Everywhere(), InboundTruck.TakenCount, OutboundTruck.LoadedCount, Trains.OverTwoLaps);
            var (unpacked, made, stolen) = (Unpacked(), Made(), Stolen());
            var idle = new Dictionary<string, (float share, int samples, int people, float train, int total)>();
            var (frames, worst) = (0, 0f);
            var start = Time.realtimeSinceStartup;
            var (nextSample, nextReport) = (start, start + 30f);
            Time.timeScale = Speed;
            while (EditorApplication.isPlaying && Time.realtimeSinceStartup - start < seconds)
            {
                await Awaitable.NextFrameAsync();
                if (!EditorApplication.isPlaying) break;
                if (Time.timeScale == 1f) Time.timeScale = Speed; // 하루가 바뀌면 1배로 돌아간다
                frames++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                if (Time.realtimeSinceStartup >= nextSample)
                {
                    nextSample += 1f;
                    foreach (var group in Staff.Workers.Where(w => !w.OffDuty).GroupBy(NameOf))
                    {
                        idle.TryGetValue(group.Key, out var one);
                        idle[group.Key] = (one.share + (float)group.Count(Idles) / group.Count(), one.samples + 1, Mathf.Max(one.people, group.Count()), one.train + (float)group.Count(AwaitsTrain) / group.Count(), one.total + group.Count());
                    }
                }
                if (Time.realtimeSinceStartup >= nextReport)
                {
                    nextReport += 30f;
                    Debug.Log($"[물류] 게임 {Time.time - began:0}초 · 출고 {departed}대 · {Snapshot()}");
                }
            }
            Application.logMessageReceived -= Watch;
            if (!EditorApplication.isPlaying) return null;
            Time.timeScale = 1f;

            var failed = 0;
            var text = new StringBuilder();
            void Line(bool ok, string what)
            {
                if (!ok) failed++;
                text.AppendLine($"{(ok ? "통과" : "실패")} · {what}");
            }
            Line(firstAt >= 0f && firstAt <= 240f, $"첫 출고 {firstAt:0}초 (240 안)");
            Line(departed >= 12, $"출고 {departed}대 (12 이상)");
            over = Trains.OverTwoLaps - over;
            Line(over == 0, $"두 바퀴 넘게 돈 상자 {over}개");
            foreach (var pair in idle.OrderBy(p => p.Key))
                if (pair.Value.people > 2) Line(pair.Value.share / pair.Value.samples <= 0.5f, $"{pair.Key} 평균 {(float)pair.Value.total / pair.Value.samples:0.0}명 · 최대 {pair.Value.people}명 노는 비율 {pair.Value.share / pair.Value.samples:P0} (50% 이하, 그중 기차 기다림 {pair.Value.train / pair.Value.samples:P0})");
            var expected = startCount + InboundTruck.TakenCount - taken - (OutboundTruck.LoadedCount - loaded) - (Unpacked() - unpacked) + Made() - made - (Stolen() - stolen); // 작업장: 뜯은 상자는 없어지고 만든 상자가 생긴다. 너구리가 안고 간 상자는 없어진다
            Line(Everywhere() == expected, $"상자 총수 {Everywhere()} / {expected} (내림 {InboundTruck.TakenCount - taken}, 실음 {OutboundTruck.LoadedCount - loaded}, 뜯음 {Unpacked() - unpacked}, 만듦 {Made() - made}, 너구리 {Stolen() - stolen})");
            Line(sent.GetValueOrDefault("E") > 0 && sent.GetValueOrDefault("F") > 0, $"나간 상자 {string.Join(" ", sent.OrderBy(p => p.Key).Select(p => $"{p.Key}{p.Value}"))} (E · F 1개 이상)");
            Line(wrong == 0, $"잘못 실은 상자 · 에러 {wrong}건");
            text.AppendLine($"기록 · 프레임 평균 {seconds * 1000f / frames:0.0}ms · 최대 {worst * 1000f:0}ms · {Snapshot()}");
            Debug.Log($"[물류] 측정 끝 — {(failed == 0 ? "모두 통과" : $"{failed}건 실패")}\n{text}");
            return text.ToString();
        }

        /// <summary>저장을 막고 [최종 형태]로 만든다.</summary>
        static async Awaitable<bool> Ready()
        {
            if (!EditorApplication.isPlaying || Map == null || !Map.Config.Castle)
            {
                Debug.LogWarning("[물류] NewGame Play에서 실행하세요");
                return false;
            }
            GameSave.DebugBlockSave = true;
            if (!GameSave.DebugBlockSave) return false;
            var gm = DebugServices.Get<GameManager>();
            var menu = Object.FindFirstObjectByType<DebugMenu>();
            var build = (IEnumerator)typeof(DebugMenu).GetMethod("FinalForm", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(menu, new object[] { gm });
            menu.StartCoroutine(build);
            var giveUp = Time.realtimeSinceStartup + 20f;
            while ((Staff.Workers.Count < 60 || All<RailStation>().Count < CastleStages.Stations.Length) && Time.realtimeSinceStartup < giveUp) await Awaitable.NextFrameAsync();
            await Awaitable.WaitForSecondsAsync(1f);
            DebugServices.Get<Wallet>().Add(5000); // 일급이 밀려 멈추지 않게
            return true;
        }

        static string NameOf(StaffWorker worker) => worker.WorkZone != WorkZone.None ? $"보관 {worker.WorkZone}" : worker.Role.ToString();

        /// <summary>서 있거나, 승강장에서 기차를 기다린다.</summary>
        static bool Idles(StaffWorker worker)
            => worker.State is StaffWorker.Phase.Idle or StaffWorker.Phase.Parked or StaffWorker.Phase.Waiting || AwaitsTrain(worker);

        static bool AwaitsTrain(StaffWorker worker)
            => worker.State == StaffWorker.Phase.Working && worker.GetComponentInChildren<Interactor>().CurrentZone is PlatformZone platform && !Trains.StoppedAt(platform.Station);

        static IEnumerable<ItemDefinition> Products => DebugServices.Get<Workshop.WorkshopService>().Config.Lines.Select(l => l.product);
        static int Unpacked() => Object.FindObjectsByType<Workshop.StationWeb>(FindObjectsSortMode.None).Sum(w => w.Unpacked);
        static int Made() => Products.Sum(p => DebugServices.Get<Workshop.WorkshopService>().MadeTotal(p));

        static int Stolen() => DebugServices.Get<Fun.FunPack>().Thief.Taken;

        /// <summary>더미 + 선반 + 손 + 기차 + 조합대에 놓인 완성품의 상자 수 (작업대 재료는 뺌).</summary>
        static int Everywhere()
        {
            var n = Object.FindObjectsByType<SharedStorage>(FindObjectsSortMode.None).Sum(s => s.Stored) + Store.Shelves.Sum(s => s.Count.CurrentValue);
            foreach (var who in All<Interactor>()) if (who.Stack != null) n += who.Stack.Items.Count(c => !c.Item.IsMaterial);
            foreach (var product in Products) foreach (var station in All<Workshop.Workstation>()) n += station.Stock(product);
            Trains.ForEachCargo(_ => n++);
            return n;
        }

        static string Snapshot()
        {
            var text = new StringBuilder();
            foreach (var sorter in All<LandmarkSorter>())
                text.Append($"{sorter.Branch} 입구 {sorter.Intake.Stored} 나옴 {string.Join("/", sorter.Lines.Select(l => l.Stored))} · ");
            text.Append("선반 ").Append(string.Join(" ", Store.Shelves.Where(s => s.Item != null).GroupBy(s => $"{s.Item.Id}{(s.transform.position.z > -55f ? "가운데" : "아래")}").OrderBy(g => g.Key).Select(g => $"{g.Key}{g.Sum(s => s.Count.CurrentValue)}/{g.Sum(s => s.Count.CurrentValue + s.FreeSpace)}")));
            var riding = new Dictionary<int, int>();
            Trains.ForEachCargo(c => riding[c.District] = riding.GetValueOrDefault(c.District) + 1);
            text.Append(" · 기차 ").Append(string.Join(" ", riding.OrderBy(p => p.Key).Select(p => $"{(WorkZone)p.Key}{p.Value}")));
            text.Append(" · 보관 ").Append(string.Join(" ", Staff.Workers.Where(w => w.WorkZone != WorkZone.None).GroupBy(w => w.WorkZone).OrderBy(g => g.Key).Select(g => $"{g.Key}{g.Count()}")));
            text.Append(" · 주문 ").Append(string.Join(" ", Orders.Orders.Select(o => $"{o.Lines[0].Item.Id}{o.Lines[0].Loaded}/{o.Lines[0].Quantity}")));
            return text.ToString();
        }
    }
}
