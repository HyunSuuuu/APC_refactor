using System;
using System.Collections.Generic;
using APC.Core;
using APC.Visuals;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 새 물류센터의 확인창 · 공용 알림창 (N1-1, GDD 11.3): 하나씩 차례로. 떠 있는 동안 이동 · 상호작용만 막고 시간은 흐른다.
    /// 확인창 = `아니요 · 네`(못 하면 까닭 + 네 꺼짐), 알림창 = `확인`(+ 선택 단추 하나). 창 밖을 눌러도 닫히지 않는다 — 사는 창이 실수로 사라지지 않게.
    /// </summary>
    public sealed class CenterDialogs : MonoBehaviour, INotices
    {
        struct Entry
        {
            public string Title, Body, Yes, No;
            public Sprite Icon;
            public bool CanYes;
            public Action OnYes;
        }

        static readonly Color Dim = new(0.15f, 0.1f, 0.07f, 0.45f);

        [Inject] GameManager game;
        readonly Queue<Entry> waiting = new();
        Entry current;
        bool open;
        GameObject panel;
        CanvasGroup group;
        UIShape dim;
        RectTransform card;
        TextMeshProUGUI title, body, yesLabel, noLabel;
        Image icon;
        Button yes, no;

        public bool IsOpen => open || waiting.Count > 0;

        public static CenterDialogs Create(IObjectResolver resolver)
        {
            var dialogs = UiKit.Screen<CenterDialogs>(480); // Toast(460) 위, 화면 가림막(500) 아래
            resolver.Inject(dialogs);
            dialogs.Build();
            return dialogs;
        }

        public void Show(string title, string body) => Push(new Entry { Title = title, Body = body, No = "확인" });

        /// <summary>알림창 + 단추 하나 더 (예: `상점으로`).</summary>
        public void Show(string title, string body, Sprite icon, string action = null, Action onAction = null)
            => Push(new Entry { Title = title, Body = body, Icon = icon, No = "확인", Yes = action, CanYes = true, OnYes = onAction });

        /// <summary>확인창. blocked가 있으면 그 까닭을 빨갛게 보이고 `네`를 끈다.</summary>
        public void Ask(string title, string body, Action onYes, string blocked = null, Sprite icon = null)
            => Push(new Entry { Title = title, Body = blocked == null ? body : $"{body}\n<color=#C8372D>{blocked}</color>", Icon = icon, Yes = "네", No = "아니요", CanYes = blocked == null, OnYes = onYes });

        void Push(Entry entry)
        {
            waiting.Enqueue(entry);
            if (!open) Next();
        }

        void Next()
        {
            current = waiting.Dequeue();
            if (!open) game.OpenPopup(stopTime: false);
            open = true;
            title.text = current.Title;
            body.text = current.Body;
            icon.enabled = current.Icon != null;
            icon.sprite = current.Icon;
            var both = current.Yes != null;
            yes.gameObject.SetActive(both);
            yes.interactable = current.CanYes;
            yes.GetComponent<UIShape>().color = current.CanYes ? UiKit.Green : UiKit.Grey;
            yesLabel.text = current.Yes;
            noLabel.text = current.No;

            card.anchorMin = card.anchorMax = new Vector2(0.5f, both ? 0.5f : 0.05f); // 알림창은 아래쪽 — 보여 주는 것(새 땅)을 안 가린다
            card.pivot = new Vector2(0.5f, both ? 0.5f : 0f); // 아래 변을 맞춘다 — 가로 화면에서 그림이 든 창이 잘리지 않게
            dim.color = both ? Dim : Color.clear;

            const float width = 760f;
            var iconHeight = current.Icon != null ? 190f : 0f;
            var bodyHeight = Mathf.Max(60f, body.GetPreferredValues(current.Body, width - 100f, 0f).y);
            card.sizeDelta = new Vector2(width, 130f + iconHeight + bodyHeight + 160f);
            var top = new Vector2(0.5f, 1f);
            UiKit.Put(title.rectTransform, top, 0f, -70f, width - 80f, 70f);
            UiKit.Put(icon.rectTransform, top, 0f, -120f - iconHeight * 0.5f, 170f, 170f);
            UiKit.Put(body.rectTransform, top, 0f, -120f - iconHeight - bodyHeight * 0.5f, width - 100f, bodyHeight);
            var bottom = new Vector2(0.5f, 0f);
            UiKit.Put((RectTransform)no.transform, bottom, both ? -165f : 0f, 80f, 300f, 96f);
            UiKit.Put((RectTransform)yes.transform, bottom, 165f, 80f, 300f, 96f);

            panel.SetActive(true);
            DOTween.Kill(this);
            group.alpha = 0f;
            card.localScale = Vector3.one * 0.8f;
            group.DOFade(1f, 0.15f).SetUpdate(true).SetId(this).SetLink(gameObject);
            card.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetUpdate(true).SetId(this).SetLink(gameObject);
        }

        /// <summary>단추 (자동 검사도 부른다).</summary>
        public void Answer(bool accept)
        {
            if (!open || accept && !current.CanYes) return;
            var then = accept ? current.OnYes : null;
            if (waiting.Count == 0)
            {
                open = false;
                DOTween.Kill(this);
                panel.SetActive(false);
                game.ClosePopup(stopTime: false);
            }
            then?.Invoke(); // 여기서 새 창을 띄울 수 있다
            if (open && waiting.Count > 0) Next();
        }

        void Build()
        {
            dim = UiKit.Shape("Dim", transform, Dim, 0f);
            dim.raycastTarget = true; // 뒤의 단추 · 바닥 탭을 막는다
            UiKit.Fill(dim.rectTransform);
            panel = dim.gameObject;
            group = panel.AddComponent<CanvasGroup>();
            var back = UiKit.Shape("Card", panel.transform, UiKit.Cream, 42f, UiKit.Brown, 7f);
            card = back.rectTransform;
            title = UiKit.Text("Title", card, 46f, UiKit.Brown);
            body = UiKit.Text("Body", card, 34f, UiKit.SubText, wrap: true);
            icon = UiKit.Node("Icon", card).gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            no = UiKit.Button("No", card, UiKit.Orange, 38f, out noLabel);
            yes = UiKit.Button("Yes", card, UiKit.Green, 38f, out yesLabel);
            no.onClick.AddListener(() => Answer(false));
            yes.onClick.AddListener(() => Answer(true));
            panel.SetActive(false);
        }
    }
}
