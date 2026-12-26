using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using APC.Core;
using APC.Data;
using APC.Fun;
using APC.Logistics;
using APC.Orders;
using APC.Site;
using APC.Staff;
using APC.UI;
using R3;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace APC.EditorTools
{
    // 재미 기능 여덟 검사 (`Fun.FunPack`): Fun = 하나씩, Thief = 너구리를 잡는 비율, FunDay · PlainDay = 하루를 그냥 돌려 켠 것과 끈 것의 출고량 비교
    static partial class WebProbe
    {
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        static FunPack Pack => Get<FunPack>();
        static IdeaHud Screen => Object.FindFirstObjectByType<IdeaHud>();
        static object Call(object target, string method, params object[] args) => target.GetType().GetMethods(Hidden).First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        static object Read(object target, string name) => target.GetType().GetProperty(name, Hidden)?.GetValue(target) ?? target.GetType().GetField(name, Hidden)?.GetValue(target);
        static float Pace(StaffWorker worker) => (float)Read(Read(worker, "mover"), "Speed");
        static bool PopupOpen => Read(Screen, "popup") is RectTransform rect && rect != null;

        /// <summary>맵 위 이름표를 진짜로 누른다: 그 자리에서 맨 위에 걸리는 것이 이 단추여야 한다.</summary>
        static bool Tap(object owner)
        {
            var label = (RectTransform)Read(owner, "label");
            var events = UnityEngine.EventSystems.EventSystem.current;
            var data = new UnityEngine.EventSystems.PointerEventData(events) { position = label.position };
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            events.RaycastAll(data, hits);
            if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(label))
            {
                Note($"단추 자리 {label.position} / 화면 {UnityEngine.Screen.width}x{UnityEngine.Screen.height} · 걸린 것 {(hits.Count > 0 ? hits[0].gameObject.name : "없음")}");
                return false;
            }
            return UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler) != null;
        }

        /// <summary>게임 창에 보이는 그대로 (맵 위 이름표까지).</summary>
        static async Awaitable Screenshot(string name)
        {
            await Awaitable.EndOfFrameAsync();
            var picture = ScreenCapture.CaptureScreenshotAsTexture();
            System.IO.File.WriteAllBytes($"{SessionState.GetString(ShotKey, "")}/{name}.png", picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        static async Awaitable ClosePopups()
        {
            Pack.Policy.Asking = Pack.Awards.Asking = false;
            Call(Screen, "ClosePopup");
            await Real(0.4f);
        }

        static async Awaitable FunTest()
        {
            speed = 3f;
            var (fun, wallet) = (Pack, Get<Wallet>());
            Check(fun != null && fun.Running && fun.Config != null, "재미 기능 묶음이 성 맵에서 돈다");
            Player.Teleport(CastleStages.PlayerStart + Vector3.back * 8f, Player.transform.rotation);
            await Hire(3, 4, 3);
            var staff = Staff.Workers.ToList();

            // 1. 알바마다 다름
            Check(staff.Select(w => (w.Stats.moveSpeed, w.Stats.carry, w.Stats.accuracy)).Distinct().Count() >= 3, $"능력치가 서로 다르다: {string.Join(" ", staff.Select(w => $"{w.Stats.moveSpeed}{w.Stats.carry}{w.Stats.accuracy}"))}");
            Check(staff.All(w => w.Stats.Total >= 12 && w.Stats.Total <= 14), "합은 그대로(12), 타고난 알바만 14");
            var (weak, strong) = (staff.OrderBy(w => w.Stats.carry).First(), staff.OrderBy(w => w.Stats.carry).Last());
            int Lift(StaffWorker worker) => worker.Stack.Capacity.CurrentValue - (int)Call(fun, "CarryBonus", worker); // 팀워크 몫은 빼고 견준다
            Check(strong.Stats.carry <= 3 || Lift(strong) > Lift(weak), $"힘이 세면 더 든다 (힘 {weak.Stats.carry} = {Lift(weak)}개, 힘 {strong.Stats.carry} = {Lift(strong)}개)");

            var (clumsy, deft) = (staff.OrderBy(w => w.Stats.accuracy).First(), staff.OrderBy(w => w.Stats.accuracy).Last());
            Check(deft.Stats.accuracy == clumsy.Stats.accuracy || (float)Call(fun, "Skill", deft) > (float)Call(fun, "Skill", clumsy), $"정확하면 손이 빠르다 (정확 {clumsy.Stats.accuracy} = {(float)Call(fun, "Skill", clumsy) * 100f:+0;-0;0}%, 정확 {deft.Stats.accuracy} = {(float)Call(fun, "Skill", deft) * 100f:+0;-0;0}%)");

            // 2. 오늘의 방침
            Check(await Until(() => fun.Policy.Offer.Count == 3 && PopupOpen, 10f), "알바 4명이 모이면 방침 카드 3장이 저절로 뜬다");
            await Real(0.5f);
            await Shot("fun-policy");
            var one = staff[0];
            var policy = fun.Policy.Offer[0];
            var (pace, carry, walk) = (Pace(one), one.Stack.Capacity.CurrentValue, (float)Call(fun, "WalkScale", one));
            fun.Policy.Choose(policy);
            await ClosePopups();
            Check(Mathf.Abs((float)Call(fun, "WalkScale", one) / walk - (1f + policy.walk)) < 0.12f && one.Stack.Capacity.CurrentValue == Mathf.Max(1, carry + policy.carry), $"[{policy.displayName}] 이동 {pace:0.00} → {Pace(one):0.00}m/s · 드는 수 {carry} → {one.Stack.Capacity.CurrentValue}");
            Check(fun.Policy.Offer.Count == 0 && fun.Policy.Current == policy, "고르면 카드가 사라지고 하루 동안 이어진다");

            // 3. 팀워크
            var team = staff.Where(w => w.Role == StaffRole.Sort).Take(3).ToList();
            await Pass(1.5f);
            var before = team.Select(Pace).ToList();
            foreach (var worker in staff.Where(w => w.Role == StaffRole.Sort)) Call(worker.Traits, "SetPersonality", new object[] { new[] { Personality.Relaxed } });
            foreach (var worker in team) Call(worker.Traits, "SetPersonality", new object[] { new[] { Personality.Hasty } });
            await Pass(1.5f);
            var state = fun.Team.Of(StaffRole.Sort, null);
            Check(state != null && state.Count(Personality.Hasty) == 3 && state.Walk > 0f, $"보관 구역에 성급함 3명 → 번개조 (이동 +{(state != null ? state.Walk : 0f) * 100f:0}%)");
            Check(fun.Team.Of(StaffRole.Unload, null)?.Walk != state?.Walk || fun.Team.Of(StaffRole.Unload, null)?.Count(Personality.Hasty) >= 3, "다른 구역에는 없다");

            // 4. 경력
            var (rank, slow) = (one.Career.Rank, Pace(one));
            Call(one.Career, "Learn", 1000f);
            await Pass(0.3f);
            Check(one.Career.Rank == fun.Config.MaxRank && Pace(one) > slow * 1.1f, $"경험치를 쌓으면 {fun.Config.RankName(rank)} → {fun.Config.RankName(one.Career.Rank)}, 이동 {slow:0.00} → {Pace(one):0.00}m/s · 한 번에 {one.Stack.Capacity.CurrentValue}개");
            Check(one.Model.GetComponentsInChildren<Transform>().Any(t => t.name == "CareerBand"), "머리띠가 생긴다");
            Call(one.Career, "Crown", true);
            foreach (var worker in staff.Skip(1).Take(5)) Call(worker.Career, "Learn", worker.Number * 60f);
            await Pass(1f);
            await Look("fun-band", one.transform.position + Vector3.up, 9f, 35f);
            Call(one.Career, "Crown", false);

            // 5. 의뢰
            Check(await Until(() => fun.Quests.Quests.Count == fun.Config.QuestSlots, 5f), $"의뢰 {fun.Quests.Quests.Count}칸: {string.Join(" / ", fun.Quests.Quests.Select(q => $"{q.Text} ₩{q.Reward}"))}");
            await Pass(60f);
            Note($"60초 뒤: {string.Join(" / ", fun.Quests.Quests.Select(q => $"{q.Text} {q.Progress}/{q.Goal}"))}");
            var (cash, pending) = (wallet.Cash.CurrentValue, Get<GrowthPerks>().Pending);
            for (var i = 0; i < fun.Config.StampsPerCard; i++)
            {
                var quest = fun.Quests.Quests[0];
                var reward = quest.Reward;
                Call(fun.Quests, "Add", quest.Rule.kind, 9999);
                if (i == 1) { await Real(0.6f); await Shot("fun-quests"); }
                var had = wallet.Cash.CurrentValue;
                Check(quest.Done && fun.Quests.Claim(quest) && wallet.Cash.CurrentValue == had + reward, $"[{quest.Text}] 끝내고 받기 +₩{reward}");
            }
            Check(Get<GrowthPerks>().Pending == pending + 1 && fun.Quests.Stamps == 0, "도장 5개 → 성장 카드 1장");
            var swap = fun.Quests.Quests[0];
            Check(fun.Quests.Swap(swap) && !fun.Quests.Quests.Contains(swap) && !fun.Quests.Swap(fun.Quests.Quests[0]), "안 끝난 의뢰는 1분에 한 번 바꾼다");

            // 6. 황금 택배
            foreach (var kind in new[] { "누르기", "다가가기" })
            {
                fun.Golden.Drop();
                await Pass(2f);
                var opened = fun.Golden.Opened;
                if (kind == "누르기")
                {
                    await Screenshot("fun-golden");
                    Check(Tap(fun.Golden), "맵 위의 [톡!]이 화면 안에 있고 눌린다");
                }
                else Player.Teleport(fun.Golden.Position, Player.transform.rotation);
                Check(await Until(() => fun.Golden.Opened == opened + 1 && !fun.Golden.Here, 8f), $"황금 택배 {kind} → {string.Join(" ", fun.Boosts.Running.Select(b => b.boost.displayName))}");
            }
            var gust = fun.Config.Boosts.First(b => b.kind == BoostKind.Walk);
            Call(fun.Boosts, "Start", gust);
            await Pass(0.3f);
            var fast = Pace(one);
            await Real(0.5f);
            await Shot("fun-boost");
            await Pass(gust.seconds + 0.5f);
            Check(Pace(one) < fast * 0.85f, $"신바람: {fast:0.00}m/s였다가 {gust.seconds:0}초 뒤 {Pace(one):0.00}m/s로");
            Player.Teleport(CastleStages.PlayerStart + Vector3.back * 8f, Player.transform.rotation); // 시작 자리는 [성 키우기] 발판 옆 — 검사용 돈으로 성이 커져 버린다

            // 7. 너구리
            Check(await Until(() => Get<Warehouse>().Shelves.Any(s => s.Stored >= 5), 60f), "선반에 상자가 쌓였다");
            for (var i = 0; i < 4; i++)
            {
                var (caught, lost, money) = (fun.Thief.Caught, fun.Thief.Lost, wallet.Cash.CurrentValue);
                if (!await Until(() => fun.Thief.Come() || fun.Thief.State != ParcelThief.Phase.Rest, 30f)) break;
                var began = Time.time;
                var most = 0;
                var seen = false;
                Get<Cameras.CameraRig>().Watch(((Transform)Read(fun.Thief, "body")));
                if (i == 1) { await Pass(2f); await Screenshot("fun-sneak"); }
                var ended = await Until(() =>
                {
                    most = Mathf.Max(most, fun.Thief.Chasing);
                    if (fun.Thief.State == ParcelThief.Phase.Flee && i == 3) fun.Thief.Call(); // 2번째는 단추를 직접 누른다
                    if (fun.Thief.State == ParcelThief.Phase.Flee && i < 2) seen = true;
                    return fun.Thief.State == ParcelThief.Phase.Rest || seen;
                }, 60f);
                if (seen && ended)
                {
                    await Pass(0.8f);
                    if (fun.Thief.State != ParcelThief.Phase.Rest && i == 0) await Look("fun-thief", fun.Thief.Position + Vector3.up, 9f, 35f);
                    if (fun.Thief.State != ParcelThief.Phase.Rest && i == 1) Check(Tap(fun.Thief), "맵 위의 [잡아라!]가 화면 안에 있고 눌린다");
                    await Until(() =>
                    {
                        most = Mathf.Max(most, fun.Thief.Chasing);
                        return fun.Thief.State == ParcelThief.Phase.Rest;
                    }, 60f);
                }
                Check(fun.Thief.State == ParcelThief.Phase.Rest && fun.Thief.Caught + fun.Thief.Lost == caught + lost + 1, $"너구리 {i + 1}{(i % 2 == 1 ? " [잡아라!]" : "")}: {(fun.Thief.Caught > caught ? "잡음" : "놓침")} · 쫓은 알바 {most}명 · {Time.time - began:0}초 · 돈 {wallet.Cash.CurrentValue - money:+0;-0}");
            }
            Get<Cameras.CameraRig>().FollowPlayer();
            Check(staff.All(w => Read(w, "Chasing") is false), "끝나면 모두 일로 돌아간다");

            // 8. 콤보
            await Until(() => fun.Combo.Best >= 1, 90f);
            Note($"콤보 최고 {fun.Combo.Best} · 팁 ₩{fun.Combo.Tips} · 의뢰 {string.Join(" / ", fun.Quests.Quests.Select(q => $"{q.Text} {q.Progress}/{q.Goal}"))}");
            Check(fun.Combo.Best >= 1, "꽉 찬 트럭이 떠나면 콤보가 센다");

            // 9. 하루 끝 시상식
            var day = Parts.Day;
            while (Parts.Day == day)
            {
                Parts.EndPart();
                await Pass(0.5f);
            }
            Check(await Until(() => fun.Awards.Nominees.Count >= 2 && PopupOpen, 10f), $"하루가 끝나면 후보: {string.Join(" / ", fun.Awards.Nominees.Select(n => $"{n.Title} {n.Worker.DisplayName} {n.Record}"))}");
            await Real(0.5f);
            await Shot("fun-awards");
            Check(staff.All(w => w == null || w.Career.Boxes < 20), "새 하루 기록은 0부터");
            var pick = fun.Awards.Nominees[0];
            var had2 = pick.Worker.Stats.Total;
            var grew = fun.Awards.Choose(pick);
            Check(pick.Worker.Career.Crowned && pick.Worker.Stats.Total == had2 + (grew ? 1 : 0), $"{pick.Worker.DisplayName}에게 왕관 · 능력치 합 {had2} → {pick.Worker.Stats.Total}");
            await ClosePopups();
            Check(fun.Policy.Offer.Count == 3 || fun.Policy.Current == null, "새 날에는 방침을 다시 고른다");

            // 10. 화면
            Call(Screen, "Show", Enum.Parse(typeof(IdeaHud).GetNestedType("Tab", BindingFlags.NonPublic), "Places"));
            await Real(0.6f);
            await Shot("fun-places");
            Call(Screen, "Show", Enum.Parse(typeof(IdeaHud).GetNestedType("Tab", BindingFlags.NonPublic), "Staff"));
            await Real(0.6f);
            await Shot("fun-staff");
        }

        /// <summary>너구리를 잡는 비율: 신입 혼자 · 신입 셋([잡아라!]) · 달인 혼자. 발 빠른 알바와 단추가 차이를 내야 한다.</summary>
        static async Awaitable ThiefTest()
        {
            speed = 5f;
            var fun = Pack;
            await Hire(3, 4, 3);
            Check(await Until(() => Get<Warehouse>().Shelves.Any(s => s.Stored >= 6), 60f), "선반에 상자가 쌓였다");
            foreach (var (name, call) in new[] { ("신입 혼자", false), ("신입 셋", true), ("달인 혼자", false) })
            {
                if (name.StartsWith("달인")) foreach (var worker in Staff.Workers) Call(worker.Career, "Learn", 1000f);
                var (caught, lost, began) = (fun.Thief.Caught, fun.Thief.Lost, Time.time);
                for (var i = 0; i < 8; i++)
                {
                    if (!await Until(() => fun.Thief.State != ParcelThief.Phase.Rest || fun.Thief.Come(), 15f)) break;
                    await Until(() =>
                    {
                        if (call && fun.Thief.State == ParcelThief.Phase.Flee) fun.Thief.Call();
                        return fun.Thief.State == ParcelThief.Phase.Rest;
                    }, 20f);
                }
                Note($"{name}: 잡음 {fun.Thief.Caught - caught} · 놓침 {fun.Thief.Lost - lost} · 한 번에 {(Time.time - began) / 8f:0}초 · 걷기 {Staff.Workers.Average(Pace):0.00}m/s");
            }
            Check(fun.Thief.Caught > 0, "잡을 수 있다");
        }

        static float goldenWait;

        /// <summary>사람처럼 쓴다: 방침은 첫 카드, 끝난 의뢰는 바로 받기, 황금 택배는 떨어지고 2초쯤 뒤 누르기. 너구리는 부르지 않는다.</summary>
        static void Tend(FunPack fun)
        {
            if (fun.Policy.Offer.Count > 0) fun.Policy.Choose(fun.Policy.Offer[0]);
            foreach (var quest in fun.Quests.Quests.Where(q => q.Done).ToList()) fun.Quests.Claim(quest);
            goldenWait = fun.Golden.Here ? goldenWait + Time.deltaTime : 0f;
            if (goldenWait > 6f) fun.Golden.Open();
        }

        static string FunLine(FunPack fun) => $"의뢰 {fun.Quests.Finished} · 콤보 최고 {fun.Combo.Best}(팁 ₩{fun.Combo.Tips}) · 황금 택배 {fun.Golden.Opened} · 너구리 잡음 {fun.Thief.Caught} 놓침 {fun.Thief.Lost} · 등급 {string.Join(" ", Staff.Workers.GroupBy(w => w.Career.Rank).OrderBy(g => g.Key).Select(g => $"{fun.Config.RankName(g.Key)}{g.Count()}"))}";

        /// <summary>다 키운 성(3단계 · 작업장 둘 · 알바 80명 넘게)에서 5분: 작업장 의뢰 · 방침이 나오고 콤보 · 너구리가 도는가.</summary>
        static async Awaitable FunBig()
        {
            speed = 4f;
            var fun = Pack;
            await Build();
            Check(await Until(() => Staff.Workers.All(w => w.gameObject.activeInHierarchy), 90f), $"알바 {Staff.Workers.Count}명 배치");
            var crafted = false;
            var texts = new HashSet<string>();
            await Pass(300f, () =>
            {
                Tend(fun);
                foreach (var quest in fun.Quests.Quests)
                {
                    crafted |= quest.Rule.kind == QuestKind.Crafted && quest.Progress > 0;
                    texts.Add($"{quest.Text} ₩{quest.Reward}");
                }
            });
            Note(FunLine(fun));
            Note($"나온 의뢰 {string.Join(" / ", texts)}");
            Note($"길 없음 {StaffMover.NoPathCount} · 팀워크 {string.Join(" ", new[] { StaffRole.Unload, StaffRole.Sort, StaffRole.Pick }.Select(r => $"{r} {fun.Team.Of(r, null)?.Active}개"))}");
            var day = false;
            for (var i = 0; i < 200 && !day; i++)
            {
                fun.Policy.Deal();
                day = fun.Policy.Offer.Any(p => p.needsWorkshop);
            }
            Check(day, "작업장이 열리면 [작업장의 날]도 나온다");
            Check(fun.Combo.Best >= 3, $"트럭이 많으면 콤보가 길어진다 ({fun.Combo.Best})");
            Check(crafted || !texts.Any(t => t.StartsWith("작업장")), "작업장 의뢰가 센다");
            Check(Staff.Workers.All(w => !(bool)Read(w, "Chasing")) || fun.Thief.State != ParcelThief.Phase.Rest, "너구리가 없는데 쫓는 알바는 없다");
        }

        /// <summary>1단계에서 알바 10명으로 하루(3파트)를 손대지 않고 돌린다. on이면 재미 기능을 켜고 의뢰 · 황금 택배 · 방침을 사람처럼 쓴다.</summary>
        static async Awaitable FunDay(bool on)
        {
            speed = 4f;
            var fun = Pack;
            var switches = new[] { "variety", "career", "teamwork", "policy", "quests", "golden", "thief", "combo", "awards" }.Select(n => typeof(FunConfig).GetField(n, Hidden)).ToList();
            var saved = switches.Select(f => f.GetValue(fun.Config)).ToList();
            try
            {
                if (!on) foreach (var field in switches) field.SetValue(fun.Config, false);
                var (boxes, trucks) = (0, 0);
                using var orders = Get<OrderService>().OnRemoved.Subscribe(order => { boxes += order.LoadedCount; trucks++; });
                await Hire(3, 4, 3);
                var (wallet, day, cash) = (Get<Wallet>(), Parts.Day, 0);
                using var earned = wallet.Earned.Subscribe(amount => cash += amount);
                var wait = 0f;
                await Until(() =>
                {
                    if (on) Tend(fun);
                    wait += Time.deltaTime;
                    return Parts.Day != day || wait > 600f;
                }, 220f);
                Note($"하루 {wait:0}초 · 상자 {boxes} · 트럭 {trucks} · 번 돈 ₩{cash} · 길 없음 {StaffMover.NoPathCount}");
                if (on) Note(FunLine(fun));
                Check(boxes > 0, "하루를 돌렸다");
            }
            finally
            {
                for (var i = 0; i < switches.Count; i++) switches[i].SetValue(fun.Config, saved[i]);
            }
        }
    }
}
