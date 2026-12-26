using System.Collections.Generic;
using System.Text;
using APC.Data;
using APC.Fun;
using APC.Staff;
using APC.Visuals;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    // 재미 기능 화면 (IdeaHud, 성 맵에만 — 시연 부지는 fun = null): 오른쪽 의뢰 3칸 · 콤보 · 켜진 효과, 위 방침 · 시상식 단추, 아침 팝업 둘, [장소] 팀워크 줄 · [알바] 능력치 줄
    public sealed partial class IdeaHud
    {
        [Inject] FunPack fun;

        const float QuestWidth = 330f;

        RectTransform side, sideQuests, sideBoosts;
        readonly LiveTexts sideLive = new();
        readonly List<(RectTransform bar, System.Func<float> fill)> bars = new();
        string questsShown = "", boostsShown = "";
        Quest picked; // 눌러서 펼친 의뢰
        bool questsFolded;

        void ArrangeFun(bool landscape)
        {
            if (side != null) side.anchoredPosition = new Vector2(-16f, landscape ? -250f : -420f);
        }

        void RefreshFun()
        {
            if (fun == null || !fun.Running) return;
            if (side == null) BuildSide();
            RefreshQuests();
            RefreshBoosts();
            sideLive.Refresh();
            foreach (var (bar, fill) in bars) if (bar != null) bar.anchorMax = new Vector2(Mathf.Clamp01(fill()), 1f);
        }

        void BuildSide()
        {
            side = IdeaUi.Stack(root, null, 0f, 10f);
            side.name = "Fun";
            (side.anchorMin, side.anchorMax, side.pivot) = (Vector2.one, Vector2.one, Vector2.one);
            side.sizeDelta = new Vector2(QuestWidth, 0f);
            side.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sideQuests = IdeaUi.Stack(side, null, 0f, 8f);
            sideBoosts = IdeaUi.Stack(side, null, 0f, 8f); // 아래에 — 나타났다 사라져도 의뢰 단추가 안 움직인다
            Arrange();
        }

        // ── 의뢰 ─────────────────────────────

        void RefreshQuests()
        {
            var board = fun.Quests;
            var key = new StringBuilder().Append(board.Stamps).Append(questsFolded);
            foreach (var quest in board.Quests) key.Append('|').Append(quest.Text).Append(quest.Done).Append(quest == picked);
            if (key.ToString() == questsShown) return;
            questsShown = key.ToString();
            IdeaUi.Clear(sideQuests);
            bars.RemoveAll(b => b.bar == null || b.bar.IsChildOf(sideQuests));
            if (board.Quests.Count == 0) return;

            var head = IdeaUi.Row(sideQuests, 6f, 40f);
            Tappable(head, IdeaUi.Navy, 14f, () => questsFolded = !questsFolded);
            head.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(14, 10, 4, 4);
            IdeaUi.Size(IdeaUi.Text(head, questsFolded ? "의뢰 펼치기" : "의뢰", 22f, Color.white, bold: true), -1f, 32f);
            for (var i = 0; i < fun.Config.StampsPerCard; i++) // 도장 — 다 모으면 성장 카드
            {
                var dot = IdeaUi.Rect("Stamp", head);
                IdeaUi.Size(dot, 22f, 22f);
                IdeaUi.Shape(dot, i < board.Stamps ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 1f, 1f, 0.2f), 11f, Color.white, 2f);
            }
            foreach (var quest in board.Quests) if (!questsFolded || quest.Done) QuestCard(quest);
        }

        void QuestCard(Quest quest)
        {
            var done = quest.Done;
            var card = IdeaUi.Stack(sideQuests, null, 12f, 6f);
            Tappable(card, done ? IdeaUi.Orange : IdeaUi.Paper, 16f, () =>
            {
                if (!quest.Done) picked = picked == quest ? null : quest;
                else if (fun.Quests.Claim(quest)) Pop(sideQuests);
            });
            var ink = done ? Color.white : IdeaUi.Ink;
            IdeaUi.Text(card, quest.Text, 22f, ink, bold: true);
            if (done)
            {
                IdeaUi.Text(card, $"눌러서 받기  ₩{quest.Reward} + 도장", 20f, Color.white);
                Pop(card);
                return;
            }
            var track = IdeaUi.Rect("Track", card);
            IdeaUi.Size(track, -1f, 24f);
            IdeaUi.Shape(track, IdeaUi.Line, 12f);
            var bar = IdeaUi.Rect("Bar", track);
            IdeaUi.Stretch(bar);
            IdeaUi.Shape(bar, new Color32(120, 200, 190, 255), 12f);
            bars.Add((bar, () => quest.Progress == 0 ? 0f : Mathf.Max(0.08f, quest.Progress / (float)quest.Goal)));
            var count = IdeaUi.Text(track, "", 18f, IdeaUi.Ink, TextAlignmentOptions.Center, true);
            IdeaUi.Stretch(count.rectTransform);
            sideLive.Add(count, () => $"{quest.Progress} / {quest.Goal}");
            if (quest != picked) return;
            var row = IdeaUi.Row(card, 8f, 44f);
            IdeaUi.Size(IdeaUi.Text(row, $"₩{quest.Reward} + 도장", 19f, IdeaUi.Dim), -1f, 40f);
            var swap = IdeaUi.Button(row, "바꾸기", IdeaUi.Navy, () => { if (fun.Quests.Swap(quest)) picked = null; }, 42f, 120f, 19f);
            sideLive.Add(swap.GetComponentInChildren<TMP_Text>(), () => fun.Quests.SwapWait > 0f ? $"{fun.Quests.SwapWait:0}초 뒤" : "바꾸기");
        }

        // ── 콤보 · 켜진 효과 ─────────────────────────────

        void RefreshBoosts()
        {
            var combo = fun.Combo;
            var key = new StringBuilder().Append(combo.Count);
            foreach (var (boost, until) in fun.Boosts.Running) key.Append('|').Append(boost.displayName).Append(until);
            if (key.ToString() == boostsShown) return;
            boostsShown = key.ToString();
            IdeaUi.Clear(sideBoosts);
            bars.RemoveAll(b => b.bar == null || b.bar.IsChildOf(sideBoosts));
            if (combo.Count >= 2) Timer($"출고 콤보 {combo.Count}   팁 +{combo.Bonus * 100f:0}%", IdeaUi.Red, () => combo.Left);
            foreach (var each in fun.Boosts.Running)
            {
                var (boost, until) = each;
                Timer($"{boost.displayName}   {boost.description}", Color.Lerp(boost.color, Color.black, 0.35f), () => (until - Time.time) / boost.seconds);
            }
        }

        /// <summary>남은 시간만큼 줄어드는 막대에 글자.</summary>
        void Timer(string text, Color color, System.Func<float> left)
        {
            var track = IdeaUi.Rect("Timer", sideBoosts);
            IdeaUi.Size(track, -1f, 46f);
            IdeaUi.Shape(track, Color.Lerp(color, Color.black, 0.45f), 14f);
            var bar = IdeaUi.Rect("Bar", track);
            IdeaUi.Stretch(bar);
            IdeaUi.Shape(bar, color, 14f);
            bars.Add((bar, left));
            IdeaUi.Stretch(IdeaUi.Text(track, text, 21f, Color.white, TextAlignmentOptions.Center, true).rectTransform);
            Pop(track);
        }

        static void Pop(RectTransform rect) => rect.DOPunchScale(Vector3.one * 0.08f, 0.35f, 5, 0.6f).SetUpdate(true).SetLink(rect.gameObject);

        static void Tappable(RectTransform rect, Color fill, float radius, UnityEngine.Events.UnityAction action)
        {
            var shape = rect.TryGetComponent<UIShape>(out var found) ? found : rect.gameObject.AddComponent<UIShape>();
            shape.Setup(UIShape.Kind.RoundRect, fill, IdeaUi.Line, 3f, radius);
            shape.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = shape;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(action);
        }

        // ── 위쪽 단추: 오늘의 방침 · 알바왕 ─────────────────────────────

        string FunTopKey => fun == null ? "" : $"{fun.Policy.Current?.displayName}|{fun.Policy.Offer.Count}|{fun.Awards.Nominees.Count}";

        void FunTop()
        {
            if (fun == null) return;
            if (fun.Awards.Nominees.Count > 0) Tappable(IdeaUi.Chip(top, "알바왕 뽑기", IdeaUi.Orange, Color.white, 26f), IdeaUi.Orange, 14f, OpenAwards);
            if (fun.Policy.Offer.Count > 0) Tappable(IdeaUi.Chip(top, "오늘의 방침 고르기", IdeaUi.Orange, Color.white, 26f), IdeaUi.Orange, 14f, OpenPolicy);
            else if (fun.Policy.Current is { } policy) Tappable(IdeaUi.Chip(top, $"방침 · {policy.displayName}", policy.color, Color.white, 26f), policy.color, 14f, ShowPolicy);
        }

        void ShowPolicy()
        {
            var policy = fun.Policy.Current;
            var body = OpenPopup($"오늘의 방침: {policy.displayName}", null);
            IdeaUi.Text(body, policy.good, 30f, IdeaUi.Good, TextAlignmentOptions.Center, true);
            IdeaUi.Text(body, policy.bad, 30f, IdeaUi.Red, TextAlignmentOptions.Center);
            IdeaUi.Button(body, "확인", IdeaUi.Teal, ClosePopup, 60f, -1f, 26f);
        }

        /// <summary>아침: 어제의 알바왕부터, 그다음 오늘의 방침 — 저절로는 한 번씩만 (닫으면 위쪽 단추로).</summary>
        void OpenMorning()
        {
            if (fun == null || !fun.Parts.IsRunning) return;
            if (fun.Awards.Asking)
            {
                fun.Awards.Asking = false;
                OpenAwards();
            }
            else if (fun.Policy.Asking)
            {
                fun.Policy.Asking = false;
                OpenPolicy();
            }
        }

        RectTransform PickCard(Transform row, Color color, float height, UnityEngine.Events.UnityAction action)
        {
            var card = IdeaUi.Stack(row, Color.white, 20f, 12f, 26f);
            IdeaUi.Size(card, 292f, height);
            Tappable(card, Color.white, 26f, action);
            card.GetComponent<UIShape>().Setup(UIShape.Kind.RoundRect, Color.white, color, 6f, 26f);
            return card;
        }

        static void CardBadge(Transform card, string text, Color color)
        {
            var badge = IdeaUi.Rect("Badge", card);
            IdeaUi.Size(badge, -1f, 104f);
            IdeaUi.Shape(badge, color, 22f);
            IdeaUi.Stretch(IdeaUi.Text(badge, text, 46f, Color.white, TextAlignmentOptions.Center, true).rectTransform);
        }

        void OpenPolicy()
        {
            var body = OpenPopup("오늘의 방침", "하나를 고르면 오늘 하루 동안 이어져요");
            var row = IdeaUi.Row(body, 20f, 380f, TextAnchor.MiddleCenter);
            foreach (var each in fun.Policy.Offer)
            {
                var policy = each;
                var card = PickCard(row, policy.color, 370f, () =>
                {
                    fun.Policy.Choose(policy);
                    ClosePopup();
                });
                CardBadge(card, policy.badge, policy.color);
                IdeaUi.Text(card, policy.displayName, 32f, IdeaUi.Ink, TextAlignmentOptions.Center, true);
                IdeaUi.Text(card, policy.good, 24f, IdeaUi.Good, TextAlignmentOptions.Center, true);
                IdeaUi.Text(card, policy.bad, 24f, IdeaUi.Red, TextAlignmentOptions.Center);
            }
            IdeaUi.Button(body, "평소대로 할게요", IdeaUi.Grey, ClosePopup, 56f, -1f, 24f);
        }

        void OpenAwards()
        {
            var body = OpenPopup("오늘의 알바왕", "한 명에게 상을 주세요! 능력치가 오르고, 오늘 하루 왕관을 써요");
            var row = IdeaUi.Row(body, 20f, 370f, TextAnchor.MiddleCenter);
            foreach (var each in fun.Awards.Nominees)
            {
                var nominee = each;
                if (nominee.Worker == null) continue;
                var color = database.Staff.GetRoleColor(nominee.Worker.Role);
                var card = PickCard(row, color, 360f, () =>
                {
                    var who = nominee.Worker;
                    fun.Awards.Choose(nominee);
                    ClosePopup();
                    if (who != null) cameraRig.LookAt(who.transform.position);
                });
                CardBadge(card, nominee.Title, color);
                IdeaUi.Text(card, nominee.Worker.DisplayName, 34f, IdeaUi.Ink, TextAlignmentOptions.Center, true);
                IdeaUi.Text(card, $"{PlaceOf(nominee.Worker)} · {fun.Config.RankName(nominee.Worker.Career.Rank)}", 22f, IdeaUi.Dim, TextAlignmentOptions.Center);
                IdeaUi.Text(card, nominee.Record, 24f, IdeaUi.Ink, TextAlignmentOptions.Center);
                var value = StatOf(nominee.Worker, nominee.Stat);
                IdeaUi.Text(card, value < database.Staff.StatMax ? $"{StatName(nominee.Stat)} {value} → {value + 1}" : $"{StatName(nominee.Stat)} 최고! 대신 경험치 +{fun.Config.CrownExperience}", 24f, IdeaUi.Good, TextAlignmentOptions.Center, true);
                IdeaUi.Text(card, StatHint(nominee.Stat), 20f, IdeaUi.Dim, TextAlignmentOptions.Center);
            }
            IdeaUi.Button(body, "나중에", IdeaUi.Grey, ClosePopup, 56f, -1f, 24f);
        }

        static string StatName(StaffStat stat) => stat switch { StaffStat.Move => "이동", StaffStat.Strength => "힘", _ => "정확" };

        static string StatHint(StaffStat stat) => stat switch { StaffStat.Move => "더 빨리 걸어요", StaffStat.Strength => "한 번에 더 들어요", _ => "손이 빨라지고 실수가 줄어요" };

        static int StatOf(StaffWorker worker, StaffStat stat) => stat switch { StaffStat.Move => worker.Stats.moveSpeed, StaffStat.Strength => worker.Stats.carry, _ => worker.Stats.accuracy };

        // ── [장소] 팀워크 · [알바] 능력치 ─────────────────────────────

        void TeamPart(Transform card, IdeaStage.Place place)
        {
            if (fun == null || !fun.Config.Teamwork) return;
            var text = IdeaUi.Text(card, "", 21f, IdeaUi.Dim);
            live.Add(text, () => TeamText(fun.Team.Of(place.Role, place.Web)));
        }

        string TeamText(TeamState team)
        {
            if (team == null) return "팀워크: 같은 성격 3명 · 5명이 모이면 켜져요";
            var text = new StringBuilder("팀워크");
            var people = team.People;
            foreach (var rule in fun.Config.Teams)
            {
                var count = team.Count(rule.personality);
                if (count == 0) continue;
                var on = count >= fun.Config.SmallTeam(people);
                var goal = fun.Team.NextGoal(count, people);
                text.Append("  ");
                if (on) text.Append("<color=#2E8C54><b>");
                text.Append(rule.displayName).Append(' ').Append(count);
                if (goal > 0) text.Append('/').Append(goal);
                if (on) text.Append(' ').Append(rule.Describe(count >= fun.Config.BigTeam(people))).Append("</b></color>");
            }
            if (team.Dream) text.Append($"  <color=#E87030><b>드림팀! 모두 +{fun.Config.DreamBonus * 100f:0}%</b></color>");
            return text.ToString();
        }

        void CareerPart(Transform card, StaffWorker worker)
        {
            if (fun == null) return;
            var text = IdeaUi.Text(card, "", 21f, IdeaUi.Ink);
            live.Add(text, () => worker == null ? "" : $"이동 {worker.Stats.moveSpeed} · 힘 {worker.Stats.carry} · 정확 {worker.Stats.accuracy}   <b>{fun.Config.RankName(worker.Career.Rank)}</b>"
                + $"{(worker.Career.Rank < fun.Config.MaxRank ? $" {worker.Career.Progress * 100f:0}%" : "")}   한 번에 {worker.Stack.Capacity.CurrentValue}개{(worker.Career.Crowned ? "   <color=#E87030><b>오늘의 알바왕</b></color>" : "")}");
        }
    }
}
