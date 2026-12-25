using System.Collections.Generic;
using System.Text;
using APC.Data;
using APC.Staff;
using APC.Workshop;
using TMPro;
using UnityEngine;

namespace APC.UI
{
    // 탭 5개의 내용 (IdeaHud)
    public sealed partial class IdeaHud
    {
        int TotalFree
        {
            get
            {
                var n = 0;
                foreach (var place in demo.Places) n += demo.FreeSeats(place);
                return n;
            }
        }

        /// <summary>그 탭을 다시 지어야 하는 값들 (바뀌면 다시 짓는다 — 자주 바뀌는 숫자는 LiveTexts로).</summary>
        void Sign(StringBuilder key)
        {
            switch (open)
            {
                case Tab.Steps:
                    foreach (var step in Steps) key.Append(step.Done ? '1' : '0');
                    break;
                case Tab.Places:
                    foreach (var place in demo.Places) key.Append(demo.FreeSeats(place)).Append(',').Append(demo.Count(place)).Append(',');
                    foreach (var web in webs) key.Append(web.Waiting).Append(',');
                    if (tour != null) foreach (var info in workshop.Config.Stations) key.Append(workshop.Count(info.kind)).Append(',').Append(Affordable(tour.PriceOf(info.kind)) ? 1 : 0);
                    key.Append(level.Level.CurrentValue).Append(belts.Count).Append(Affordable(staff.BulkHireCost) ? 1 : 0).Append(Affordable(workshop.Config.BeltPrice) ? 1 : 0);
                    break;
                case Tab.Staff:
                    key.Append(selected != null ? selected.Number : 0).Append('|');
                    foreach (var worker in staff.Workers) key.Append(worker.Number).Append(':').Append((int)worker.Role).Append(worker.Traits.Version).Append(worker.Learning ? 1 : 0).Append(worker.OffDuty ? 1 : 0).Append(';');
                    foreach (var place in demo.Places) key.Append(demo.FreeSeats(place));
                    break;
                case Tab.Training:
                    key.Append(demo.Room != null && demo.Room.Session != null).Append(traits.Taught).Append(Affordable(traits.Config.TrainPrice)).Append('|');
                    foreach (var worker in staff.Workers) key.Append(worker.Number).Append(worker.Traits.Version).Append(TraitService.Available(worker) ? 1 : 0).Append(teachers.Contains(worker) ? 1 : 0).Append(students.Contains(worker) ? 1 : 0);
                    break;
                case Tab.Tools:
                    key.Append(game.GameSpeed.CurrentValue).Append(level.Level.CurrentValue).Append(market.RushItem != null).Append(belts.Count);
                    break;
            }
        }

        bool Affordable(int price) => wallet.Cash.CurrentValue >= price;

        // ── 순서 ─────────────────────────────

        sealed class Step
        {
            public string Title, How;
            public System.Func<bool> Check;
            public bool Done;
        }

        List<Step> steps;
        int startStations, startFresh;

        List<Step> Steps => steps ??= MakeSteps();
        int StepsLeft
        {
            get
            {
                var n = 0;
                foreach (var step in Steps) if (!step.Done) n++;
                return n;
            }
        }

        List<Step> MakeSteps()
        {
            startStations = workshop.Stations.Count;
            startFresh = staff.CountRole(StaffRole.Fresh);
            return new List<Step>
            {
                new() { Title = "냉팩 상자 뜯기", How = "하차장 팔레트에서 파란 눈꽃 상자를 집어 개봉대 앞에 선다 → 냉팩 4개", Check = () => MadeBy(StationKind.Open) > 0 },
                new() { Title = "냉팩 얼리기", How = "개봉대 옆에서 냉팩을 집어 냉장고 앞에 선다. 사람이 없어도 8초 뒤 4개가 언다", Check = () => MadeBy(StationKind.Chill) > 0 },
                new() { Title = "합쳐서 신선 상자 만들기", How = "생선 양동이나 아이스크림 1개 + 얼린 냉팩 1개를 조합대에", Check = () => MadeBy(StationKind.Pack) > 0 },
                new() { Title = "신선 상자 싣기", How = "조합대 옆에서 완성품을 집어 신선 상차장 트럭으로. 갓 만든 것(30초 안)은 +20%", Check = () => ShippedFresh },
                new() { Title = "신선 작업장에 알바 채우기", How = "[장소] → 신선 작업장 [채우기] 3번. 알바가 빈자리를 찾아 재료 나르기 · 개봉 · 조합을 알아서 한다", Check = () => staff.CountRole(StaffRole.Fresh) >= startFresh + 3 },
                new() { Title = "막힌 곳을 보고 작업대 늘리기", How = "[장소] 아래 진단 한 줄이 무엇을 늘릴지 알려 준다", Check = () => workshop.Stations.Count > startStations },
                new() { Title = "교육으로 특성 물려주기", How = "[교육] → 교육자 2명 · 교육생을 고르고 시작 → 수료증 뒤집기", Check = () => traits.Taught > 0 },
                new() { Title = "성장 카드 고르기", How = "[성장 카드] → 셋 중 하나", Check = () => PerksTaken > 0 },
                new() { Title = "온기 라인 열기 (Lv.9)", How = "[시연 도구] → Lv.9. 온장고를 놓으면 온기 상자도 만든다 — 개봉대 · 조합대는 같이 쓴다", Check = () => MadeOf(1) > 0 },
                new() { Title = "선물 세트 만들기 (Lv.13)", How = "[시연 도구] → Lv.13. 신선 상자 1 + 온기 상자 1 = 선물 세트", Check = () => MadeBy(StationKind.Gift) > 0 },
            };
        }

        int PerksTaken
        {
            get
            {
                var n = 0;
                foreach (var perk in database.Growth.Perks) n += perks.Taken(perk.kind);
                return n;
            }
        }

        bool ShippedFresh => market.CraftedLoaded > 0;

        int MadeBy(StationKind kind)
        {
            var n = 0;
            foreach (var station in workshop.Stations) if (station.Kind == kind) n += station.Made;
            return n;
        }

        int MadeOf(int line) => workshop.Config.Lines.Count > line ? workshop.MadeTotal(workshop.Config.Lines[line].product) : 0;

        void TickSteps()
        {
            foreach (var step in Steps) if (!step.Done && step.Check()) step.Done = true;
        }

        void StepsPage()
        {
            var now = true; // 아직 안 한 첫 번째만 펼친다
            for (var i = 0; i < Steps.Count; i++)
            {
                var step = Steps[i];
                var current = now && !step.Done;
                if (current) now = false;
                var card = IdeaUi.Stack(content, current ? IdeaUi.Card : null, current ? 16f : 6f, 6f);
                IdeaUi.Text(card, $"{(step.Done ? "<color=#2E8C54>완료</color>" : (i + 1).ToString())}   {step.Title}", current ? 30f : 26f, step.Done ? IdeaUi.Dim : IdeaUi.Ink, bold: true);
                if (current) IdeaUi.Text(card, step.How, 24f, IdeaUi.Ink);
            }
        }

        // ── 장소 ─────────────────────────────

        void PlacesPage()
        {
            foreach (var each in demo.Places)
            {
                var place = each;
                var free = demo.FreeSeats(place);
                var card = IdeaUi.Stack(content, IdeaUi.Card, 14f, 8f);
                var row = IdeaUi.Row(card, 12f, 60f);
                IdeaUi.Chip(row, place.Name, database.Staff.GetRoleColor(place.Role), Color.white, 24f);
                var info = IdeaUi.Text(row, $"일하는 중 {demo.Count(place)}   {(free > 0 ? $"<color=#E87030>빈자리 {free}</color>" : "꽉 참")}", 24f, IdeaUi.Ink);
                IdeaUi.Size(info, -1f, 40f);
                IdeaUi.Button(row, $"채우기 ₩{staff.BulkHireCost}", IdeaUi.Teal, () => Tell(demo.FillSeat(place) ? null : "지금은 채울 수 없어요 (빈자리 · 돈)"), 54f, 190f, 22f, free > 0 && Affordable(staff.BulkHireCost));
                if (place.Web != null) WebPart(card, place.Web);
                else if (place.Role == StaffRole.Fresh) FreshPart(card);
            }
        }

        void LineText(RectTransform card, MaterialLine line)
        {
            var text = IdeaUi.Text(card, "", 24f, IdeaUi.Ink);
            live.Add(text, () =>
            {
                var hint = workshop.Diagnose(line, out var healthy);
                return $"<b>{line.displayName}</b>  1분에 {workshop.MadePerMinute(line.product)}개 (최대 {workshop.MaxPerMinute(line, out _):0})\n<color={(healthy ? "#2E8C54" : "#D64642")}>{hint}</color>";
            });
        }

        // 성 맵 작업장: 사는 것은 건물 앞 발판, 놓는 것은 배치 화면 — 여기선 막힌 곳을 보여 준다
        void WebPart(RectTransform card, StationWeb web)
        {
            if (web.Line == null) return;
            LineText(card, web.Line);
            var state = IdeaUi.Text(card, "", 21f, IdeaUi.Dim);
            live.Add(state, () =>
            {
                var text = $"작업대 {web.BenchCount}대 · 벨트로 이은 것 {Mathf.Min(web.Belts, web.BenchCount)}대 · 기다리는 상자 {web.Intake.Stored}개";
                foreach (var kind in web.Line.stations)
                {
                    var line = StationLine(kind, web);
                    if (line.Length > 0) text += $"\n{workshop.Config.Info(kind).displayName}: {line}";
                }
                return text;
            });
            var row = IdeaUi.Row(card, 10f, 54f);
            IdeaUi.Size(IdeaUi.Text(row, web.Waiting > 0 ? $"아직 안 놓은 작업대 {web.Waiting}대" : "작업대 · 벨트는 건물 앞 발판에서 산다", 20f, IdeaUi.Dim), -1f, 40f);
            IdeaUi.Button(row, "작업대 배치", web.Waiting > 0 ? IdeaUi.Orange : IdeaUi.Navy, () => placing.OpenWorkshop(web), 48f, 190f, 22f);
        }

        void FreshPart(RectTransform card)
        {
            foreach (var line in workshop.Config.Lines)
            {
                if (!workshop.IsOpen(line)) continue;
                LineText(card, line);
            }
            foreach (var info in workshop.Config.Stations)
            {
                var kind = info.kind;
                if (!Unlocked(kind)) continue;
                var row = IdeaUi.Row(card, 10f, 54f);
                IdeaUi.Picture(row, database.Objects.Get(info.objectId)?.icon, 50f);
                var name = IdeaUi.Text(row, $"{info.displayName} {workshop.Count(kind)}대", 24f, IdeaUi.Ink, bold: true);
                IdeaUi.Size(name, 170f, 40f);
                var state = IdeaUi.Text(row, "", 20f, IdeaUi.Dim);
                IdeaUi.Size(state, -1f, 40f);
                live.Add(state, () => StationLine(kind));
                IdeaUi.Button(row, $"+1대 ₩{tour.PriceOf(kind)}", IdeaUi.Navy, () => Tell(tour.AddStation(kind)), 48f, 160f, 20f, Affordable(tour.PriceOf(kind)));
            }
            var belt = IdeaUi.Row(card, 10f, 54f);
            IdeaUi.Size(IdeaUi.Text(belt, $"작업대 사이 벨트 {belts.Count}줄 — 재료가 저절로 넘어간다", 22f, IdeaUi.Ink), -1f, 40f);
            IdeaUi.Button(belt, $"잇기 ₩{workshop.Config.BeltPrice}", IdeaUi.Navy, () => Tell(tour.AddBelt()), 48f, 160f, 20f, Affordable(workshop.Config.BeltPrice));
        }

        bool Unlocked(StationKind kind)
        {
            foreach (var recipe in workshop.Config.Recipes) if (recipe.kind == kind && workshop.IsOpen(recipe)) return true;
            return false;
        }

        string StationLine(StationKind kind, StationWeb web = null)
        {
            int run = 0, wait = 0, alone = 0, full = 0;
            foreach (var station in workshop.Stations)
            {
                if (station.Kind != kind || station.Web != web) continue;
                switch (station.Block)
                {
                    case StationBlock.None: run++; break;
                    case StationBlock.NoMaterial: wait++; break;
                    case StationBlock.NoWorker: alone++; break;
                    default: full++; break;
                }
            }
            var parts = new List<string>();
            if (run > 0) parts.Add($"작업 중 {run}");
            if (wait > 0) parts.Add($"재료 없음 {wait}");
            if (alone > 0) parts.Add($"사람 없음 {alone}");
            if (full > 0) parts.Add($"가득 {full}");
            return string.Join(" · ", parts);
        }

        // ── 알바 ─────────────────────────────

        StaffWorker selected;

        void StaffPage()
        {
            foreach (var worker in staff.Workers)
            {
                var me = worker;
                var chosen = selected == worker;
                var card = IdeaUi.Stack(content, IdeaUi.Card, 12f, 6f);
                var row = IdeaUi.Row(card, 8f, 48f);
                IdeaUi.Chip(row, PlaceOf(worker), database.Staff.GetRoleColor(worker.Role), Color.white, 18f);
                IdeaUi.Size(IdeaUi.Text(row, worker.DisplayName, 24f, IdeaUi.Ink, bold: true), 96f, 36f);
                if (worker.Traits.Personality != null) IdeaUi.Chip(row, worker.Traits.Personality.displayName, Color.white, IdeaUi.Dim, 18f, IdeaUi.Line);
                IdeaUi.Size(IdeaUi.Rect("Gap", row), -1f, 10f);
                IdeaUi.Button(row, chosen ? "접기" : "보기", IdeaUi.Navy, () => { selected = chosen ? null : me; nextCheck = 0f; }, 42f, 84f, 20f);
                TraitRow(card, worker);
                if (chosen) Detail(card, worker);
            }
        }

        static string PlaceOf(StaffWorker worker) => new IdeaStage.Place(worker.Role, worker.Web).Name;

        void TraitRow(Transform parent, StaffWorker worker)
        {
            var row = IdeaUi.Row(parent, 6f, 40f);
            foreach (var slot in worker.Traits.Slots) TraitChip(row, slot, 19f);
            for (var i = 0; i < worker.Traits.FreeSlots; i++) IdeaUi.Chip(row, "빈칸", new Color(1f, 1f, 1f, 0.5f), IdeaUi.Grey, 19f, IdeaUi.Line);
        }

        void TraitChip(Transform parent, TraitSlot slot, float size)
        {
            var trait = traits.Config.Get(slot.Id);
            if (trait != null) IdeaUi.Chip(parent, $"{trait.displayName}", Color.white, IdeaUi.Ink, size, traits.Config.GradeColor(slot.Grade));
        }

        void Detail(Transform card, StaffWorker worker)
        {
            var personality = worker.Traits.Personality;
            if (personality != null) IdeaUi.Text(card, $"<b>성격 · {personality.displayName}</b>  {personality.description}", 21f, IdeaUi.Ink);
            foreach (var slot in worker.Traits.Slots)
            {
                var trait = traits.Config.Get(slot.Id);
                if (trait == null) continue;
                var id = slot.Id;
                var row = IdeaUi.Row(card, 8f, 52f);
                IdeaUi.Size(IdeaUi.Text(row, $"<b>{trait.displayName}</b> <color=#8C7C80>{TraitConfig.GradeName(slot.Grade)}</color>  {trait.Describe(slot.Grade)}", 21f, IdeaUi.Ink), -1f, 50f);
                var price = traits.ForgetPrice(worker, id);
                IdeaUi.Button(row, $"잊기 ₩{price}", IdeaUi.Red, () => Tell(traits.TryForget(worker, id) ? null : "돈이 모자라요"), 42f, 130f, 19f, Affordable(price));
            }
            var stress = IdeaUi.Text(card, "", 21f, IdeaUi.Dim);
            live.Add(stress, () => worker == null ? "" : $"{(tour != null ? $"스트레스 {worker.Stress.Value:0} / {worker.Stress.Max:0}   " : "")}일급 ₩{staff.GetDayWage(worker)}{(worker.Mentor != null ? $"   {worker.Mentor.DisplayName} 따라다니는 중 {worker.ShadowProgress * 100f:0}%" : "")}");

            var move = IdeaUi.Row(card, 6f, 50f);
            foreach (var place in demo.Places)
            {
                if (place.Has(worker)) continue;
                var to = place;
                IdeaUi.Button(move, place.Name, database.Staff.GetRoleColor(place.Role), () => Tell(demo.Move(worker, to) ? null : "그 장소에 빈자리가 없어요"), 44f, -1f, 18f, demo.FreeSeats(place) > 0 && !worker.Learning);
            }
            if (worker.Learning || worker.Traits.FreeSlots <= 0) return;
            IdeaUi.Text(card, "사수 따라다니기 (1분 · 무료) — 사수 특성 하나를 실버로 배운다. 그동안 일은 못 한다", 20f, IdeaUi.Dim);
            var line = IdeaUi.Row(card, 6f, 50f);
            var n = 0;
            foreach (var mentor in staff.Workers)
            {
                if (n >= 4 || mentor == worker || !traits.CanShadow(worker, mentor)) continue;
                var teacher = mentor;
                n++;
                IdeaUi.Button(line, $"{mentor.Number}번 뒤로", IdeaUi.Teal, () => Tell(traits.TryShadow(worker, teacher)), 44f, -1f, 18f);
            }
            if (n == 0) IdeaUi.Text(line, "지금 배울 만한 사수가 없어요", 20f, IdeaUi.Dim);
        }

        // ── 교육 ─────────────────────────────

        readonly List<StaffWorker> teachers = new();
        readonly List<StaffWorker> students = new();

        void TrainingPage()
        {
            var room = demo.Room;
            if (room == null)
            {
                IdeaUi.Text(content, demo.NoRoom, 26f, IdeaUi.Ink);
                return;
            }
            if (room.Session is { } session)
            {
                var box = IdeaUi.Stack(content, IdeaUi.Card, 18f, 8f);
                IdeaUi.Text(box, "교육 중", 32f, IdeaUi.Ink, bold: true);
                live.Add(IdeaUi.Text(box, "", 26f, IdeaUi.Teal, bold: true), () => session.Elapsed <= 0f ? "자리로 모이는 중" : $"{Mathf.Max(0f, session.Seconds - session.Elapsed):0}초 남음");
                IdeaUi.Text(box, $"교육자  {Names(session.Teachers)}\n교육생  {Names(session.Students)}", 24f, IdeaUi.Ink);
                IdeaUi.Text(box, "교육하는 동안 이 알바들은 일을 못 한다 — 그 자리가 비는 것이 교육의 값이다.", 22f, IdeaUi.Dim);
                return;
            }
            teachers.RemoveAll(w => !TraitService.Available(w));
            students.RemoveAll(w => !TraitService.Available(w));
            var config = traits.Config;
            IdeaUi.Text(content, $"교육자 {teachers.Count}/{room.TeacherCount}명 · 교육생 {students.Count}/{room.StudentCount}명 · {traits.TrainSeconds:0}초 · 교육생 1명에 ₩{config.TrainPrice}", 24f, IdeaUi.Ink, bold: true);
            IdeaUi.Text(content, $"빈칸 수까지 1 ~ 4개를 받는다. 칸마다 {config.TeacherChance * 100f:0}%는 교육자 특성, 나머지는 새 특성. 두 교육자가 같은 특성이면 {config.GradeUpChance * 100f:0}%로 한 등급 위.", 21f, IdeaUi.Dim);
            IdeaUi.Button(content, $"교육 시작  ₩{config.TrainPrice * Mathf.Max(1, students.Count)}", IdeaUi.Orange, () =>
            {
                var problem = traits.TryStart(room, teachers, students);
                if (problem == null)
                {
                    teachers.Clear();
                    students.Clear();
                }
                Tell(problem);
            }, 68f, -1f, 30f, teachers.Count == room.TeacherCount && students.Count > 0 && Affordable(config.TrainPrice * students.Count));

            foreach (var worker in staff.Workers)
            {
                if (!TraitService.Available(worker)) continue;
                var me = worker;
                var isTeacher = teachers.Contains(worker);
                var isStudent = students.Contains(worker);
                var card = IdeaUi.Stack(content, isTeacher ? new Color32(214, 238, 232, 255) : isStudent ? new Color32(255, 226, 206, 255) : IdeaUi.Card, 10f, 4f);
                var row = IdeaUi.Row(card, 8f, 46f);
                IdeaUi.Chip(row, PlaceOf(worker), database.Staff.GetRoleColor(worker.Role), Color.white, 17f);
                IdeaUi.Size(IdeaUi.Text(row, worker.DisplayName, 23f, IdeaUi.Ink, bold: true), -1f, 34f);
                IdeaUi.Button(row, isTeacher ? "교육자 ✕" : "교육자", isTeacher ? IdeaUi.Ink : IdeaUi.Teal, () => Pick(teachers, students, me, room.TeacherCount), 40f, 116f, 19f);
                IdeaUi.Button(row, isStudent ? "교육생 ✕" : "교육생", isStudent ? IdeaUi.Ink : IdeaUi.Orange, () => Pick(students, teachers, me, room.StudentCount), 40f, 116f, 19f, isStudent || worker.Traits.CanImprove);
                TraitRow(card, worker);
            }
        }

        void Pick(List<StaffWorker> into, List<StaffWorker> other, StaffWorker worker, int max)
        {
            nextCheck = 0f;
            if (into.Remove(worker)) return;
            other.Remove(worker);
            if (into.Count >= max) into.RemoveAt(0);
            into.Add(worker);
        }

        static string Names(List<StaffWorker> workers)
        {
            var names = new List<string>();
            foreach (var worker in workers) if (worker != null) names.Add(worker.DisplayName);
            return string.Join(" · ", names);
        }

        // ── 시연 도구 ─────────────────────────────

        void ToolsPage()
        {
            IdeaUi.Text(content, $"지금 Lv.{level.Level.CurrentValue}. 레벨을 올리면 레시피가 열리고 오른 만큼 성장 카드가 쌓인다.", 24f, IdeaUi.Ink);
            var levels = IdeaUi.Row(content, 10f, 64f);
            IdeaUi.Button(levels, "Lv.9 온기 라인", IdeaUi.Orange, () => tour.ReachLevel(9), 60f, -1f, 24f, level.Level.CurrentValue < 9);
            IdeaUi.Button(levels, "Lv.13 선물 세트", IdeaUi.Orange, () => tour.ReachLevel(13), 60f, -1f, 24f, level.Level.CurrentValue < 13);
            var events = IdeaUi.Row(content, 10f, 64f);
            IdeaUi.Button(events, "날씨 바꾸기", IdeaUi.Teal, () => market.NextWeather(), 60f, -1f, 24f);
            IdeaUi.Button(events, "급한 주문", IdeaUi.Teal, () => Tell(market.StartRush() ? null : "이미 떠 있거나 아직 만들 수 없어요"), 60f, -1f, 24f, market.RushItem == null);
            var money = IdeaUi.Row(content, 10f, 64f);
            IdeaUi.Button(money, "₩1,000 받기", IdeaUi.Navy, () => wallet.Add(1000), 60f, -1f, 24f);
            IdeaUi.Button(money, "성장 카드 +1", IdeaUi.Navy, () => perks.Grant(), 60f, -1f, 24f);
            IdeaUi.Text(content, "게임 속도", 24f, IdeaUi.Ink, bold: true);
            var speeds = IdeaUi.Row(content, 10f, 64f);
            foreach (var speed in new[] { 1f, 2f, 4f })
            {
                var value = speed;
                IdeaUi.Button(speeds, $"x{speed:0}", Mathf.Approximately(game.GameSpeed.CurrentValue, speed) ? IdeaUi.Ink : IdeaUi.Navy, () => { game.SetGameSpeed(value); nextCheck = 0f; }, 60f, -1f, 24f);
            }
            if (belts.Count > 0) IdeaUi.Button(content, $"벨트 {belts.Count}줄 치우기", IdeaUi.Red, () => tour.ClearBelts(), 56f, -1f, 22f);

            var box = IdeaUi.Stack(content, IdeaUi.Card, 16f, 6f);
            IdeaUi.Text(box, "지금까지", 26f, IdeaUi.Ink, bold: true);
            live.Add(IdeaUi.Text(box, "", 23f, IdeaUi.Ink), () =>
            {
                var text = new StringBuilder();
                foreach (var line in workshop.Config.Lines) text.Append($"{line.product.DisplayName} {workshop.MadeTotal(line.product)}개 · ");
                text.Append($"\n갓 만든 보너스 {market.JustMadeCount}개 · 급한 주문 성공 {market.RushWins}번 · 추가로 번 돈 ₩{market.BonusEarned}");
                return text.ToString();
            });
            if (tour.Problem.Length > 0) IdeaUi.Text(content, $"못 놓은 것: {tour.Problem}", 20f, IdeaUi.Red);
        }
    }
}
