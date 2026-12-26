using APC.Data;
using APC.Staff;
using APC.Visuals;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    // 팝업 둘 (IdeaHud): 성장 카드 고르기 · 수료증 뒤집기
    public sealed partial class IdeaHud
    {
        RectTransform popup;
        TrainingCertificate certificate;

        void RefreshPopups()
        {
            if (popup != null) return;
            if (traits.Certificates.Count > 0) OpenCertificate(traits.Certificates.Dequeue());
            else OpenMorning();
        }

        RectTransform OpenPopup(string heading, string sub)
        {
            ClosePopup();
            popup = IdeaUi.Rect("Popup", root);
            IdeaUi.Stretch(popup);
            var dim = popup.gameObject.AddComponent<Image>();
            dim.color = new Color(0.08f, 0.07f, 0.1f, 0.62f);
            var body = IdeaUi.Stack(popup, IdeaUi.Paper, 34f, 18f, 34f);
            (body.anchorMin, body.anchorMax, body.pivot) = (Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f);
            body.sizeDelta = new Vector2(1000f, 0f);
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            IdeaUi.Text(body, heading, 44f, IdeaUi.Ink, TextAlignmentOptions.Center, true);
            if (!string.IsNullOrEmpty(sub)) IdeaUi.Text(body, sub, 26f, IdeaUi.Dim, TextAlignmentOptions.Center);
            body.localScale = Vector3.one * 0.85f;
            body.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(body.gameObject);
            return body;
        }

        void ClosePopup()
        {
            if (popup != null) Destroy(popup.gameObject);
            popup = null;
            nextCheck = 0f;
        }

        // ── 성장 카드 ─────────────────────────────

        void OpenPerks()
        {
            var body = OpenPopup("성장 카드", tour != null ? $"Lv.{level.Level.CurrentValue} — 셋 중 하나를 고르세요" : "셋 중 하나를 고르세요");
            var row = IdeaUi.Row(body, 20f, 400f, TextAnchor.MiddleCenter);
            foreach (var perk in perks.Offer)
            {
                var pick = perk;
                var card = IdeaUi.Stack(row, Color.white, 20f, 14f, 26f);
                IdeaUi.Size(card, 292f, 390f);
                var shape = card.GetComponent<UIShape>();
                shape.Setup(UIShape.Kind.RoundRect, Color.white, perk.color, 6f, 26f);
                shape.raycastTarget = true;
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = shape;
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() =>
                {
                    perks.Pick(pick);
                    ClosePopup();
                    if (perks.Pending > 0) OpenPerks();
                });
                var badge = IdeaUi.Rect("Badge", card);
                IdeaUi.Size(badge, -1f, 128f);
                IdeaUi.Shape(badge, perk.color, 22f);
                IdeaUi.Stretch(IdeaUi.Text(badge, perk.badge, 58f, Color.white, TextAlignmentOptions.Center, true).rectTransform);
                IdeaUi.Text(card, perk.displayName, 32f, IdeaUi.Ink, TextAlignmentOptions.Center, true);
                IdeaUi.Text(card, perk.Describe(), 24f, IdeaUi.Ink, TextAlignmentOptions.Center);
                var have = perks.Taken(perk.kind);
                if (have > 0) IdeaUi.Text(card, $"지금 {have}장", 21f, IdeaUi.Dim, TextAlignmentOptions.Center);
            }
            IdeaUi.Button(body, "나중에", IdeaUi.Grey, ClosePopup, 56f, -1f, 24f);
        }

        // ── 수료증 ─────────────────────────────

        void OpenCertificate(TrainingCertificate result)
        {
            certificate = result;
            var name = result.Student != null ? result.Student.DisplayName : "알바";
            var body = OpenPopup($"{result.Title} — {name}", $"가르친 사람: {result.Teachers}");
            if (result.Gains.Count == 0)
            {
                IdeaUi.Text(body, "이번에는 새로 배운 것이 없어요.\n(빈칸이 없고, 교육자 등급도 더 높지 않음)", 28f, IdeaUi.Ink, TextAlignmentOptions.Center);
            }
            else
            {
                IdeaUi.Text(body, "카드를 눌러 뒤집으세요", 24f, IdeaUi.Teal, TextAlignmentOptions.Center);
                var row = IdeaUi.Row(body, 20f, 340f, TextAnchor.MiddleCenter);
                foreach (var gain in result.Gains) TraitCard(row, gain);
            }
            IdeaUi.Button(body, traits.Certificates.Count > 0 ? $"다음 수료증 ({traits.Certificates.Count})" : "확인", IdeaUi.Teal, ClosePopup, 64f, -1f, 28f);
        }

        void TraitCard(Transform row, (TraitSlot slot, TraitGrade before, bool random, bool gradeUp) gain)
        {
            var trait = traits.Config.Get(gain.slot.Id);
            var color = traits.Config.GradeColor(gain.slot.Grade);
            var card = IdeaUi.Stack(row, IdeaUi.Navy, 18f, 10f, 24f);
            IdeaUi.Size(card, 214f, 330f);
            var shape = card.GetComponent<UIShape>();
            shape.raycastTarget = true;
            var back = IdeaUi.Text(card, "?", 120f, Color.white, TextAlignmentOptions.Center, true);
            IdeaUi.Size(back, -1f, 280f);
            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = shape;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() =>
            {
                button.interactable = false;
                card.DOScaleX(0f, 0.12f).SetEase(Ease.InQuad).SetUpdate(true).SetLink(card.gameObject).OnComplete(() =>
                {
                    IdeaUi.Clear(card);
                    shape.Setup(UIShape.Kind.RoundRect, Color.white, color, 8f, 24f);
                    IdeaUi.Chip(card, TraitConfig.GradeName(gain.slot.Grade), color, IdeaUi.Ink, 22f);
                    IdeaUi.Text(card, trait.displayName, 32f, IdeaUi.Ink, TextAlignmentOptions.Center, true);
                    IdeaUi.Text(card, trait.Describe(gain.slot.Grade), 21f, IdeaUi.Ink, TextAlignmentOptions.Center);
                    var from = gain.gradeUp ? "두 교육자가 같은 특성 → 한 등급 위!" : gain.before > 0 ? $"{TraitConfig.GradeName(gain.before)}에서 올랐다" : gain.random ? "뜻밖의 새 특성" : "교육자에게 배웠다";
                    IdeaUi.Text(card, from, 19f, gain.gradeUp ? IdeaUi.Orange : IdeaUi.Dim, TextAlignmentOptions.Center, gain.gradeUp);
                    card.DOScaleX(1f, 0.18f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(card.gameObject);
                    if (gain.slot.Grade >= TraitGrade.Gold) card.DOPunchRotation(new Vector3(0f, 0f, 6f), 0.5f, 8, 0.6f).SetUpdate(true).SetLink(card.gameObject);
                });
            });
        }
    }
}
