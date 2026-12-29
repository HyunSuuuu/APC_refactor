using APC.Core;
using APC.Site;
using APC.Staff;
using APC.Visuals;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 교육 고르는 창 (N6, GDD 10.6 · 11.3): 알바를 교육장에 놓으면 뜬다. 걷기 · 운동 · 상담 카드마다 지금 단계 → 다음 단계와 교육비 단추, 못 하면 까닭.
    /// 떠 있는 동안 이동 · 상호작용만 막고 시간은 흐른다 (`CenterDialogs`와 같음). 새 물류센터(`FullMapLifetimeScope`)에서만 만든다.
    /// </summary>
    public sealed class TrainingPanel : MonoBehaviour
    {
        const float Width = 860f, RowHeight = 170f, Gap = 20f;

        struct Row
        {
            public TextMeshProUGUI Info, Price;
            public Button Buy;
        }

        static readonly Lesson[] Lessons = { Lesson.Walk, Lesson.Gym, Lesson.Counsel };

        [Inject] GameManager game;
        [Inject] TrainingDesk desk;
        [Inject] Wallet wallet;
        readonly Row[] rows = new Row[Lessons.Length];
        GameObject panel;
        TextMeshProUGUI title;
        StaffWorker worker;
        PlacedObject hall;

        public bool IsOpen => panel.activeSelf;

        public static TrainingPanel Create(IObjectResolver resolver)
        {
            var created = UiKit.Screen<TrainingPanel>(467); // Toast(460) 위, 확인창(`DialogUI` 470) 아래
            resolver.Inject(created);
            created.Build();
            created.desk.Asked += created.Open;
            created.wallet.Cash.Subscribe(_ => { if (created.IsOpen) created.Refresh(); }).AddTo(created);
            return created;
        }

        void OnDestroy()
        {
            if (desk != null) desk.Asked -= Open;
        }

        void Open(StaffWorker who, PlacedObject at)
        {
            if (IsOpen) return;
            (worker, hall) = (who, at);
            title.text = $"{who.DisplayName} · 무엇을 배울까요?";
            Refresh();
            panel.SetActive(true);
            game.OpenPopup(stopTime: false);
        }

        void Close()
        {
            if (!IsOpen) return;
            panel.SetActive(false);
            game.ClosePopup(stopTime: false);
        }

        void Refresh()
        {
            if (worker == null || worker.Fired || hall == null)
            {
                Close();
                return;
            }
            for (var i = 0; i < rows.Length; i++)
            {
                var lesson = Lessons[i];
                var level = TrainingDesk.Level(worker.Stats, lesson);
                var why = desk.WhyNot(worker, hall, lesson);
                var top = level >= game.Database.Staff.StatMax;
                rows[i].Info.text = $"<size=42>{TrainingDesk.Name(lesson)}</size>\n" + (why != null
                    ? $"<color=#C8372D>{why}</color>" : $"<color=#8A7058>{TrainingDesk.StatName(lesson)} {level} → {level + 1}</color>");
                rows[i].Price.text = top ? "최고" : $"₩{desk.Price(worker, lesson):N0}";
                rows[i].Buy.interactable = why == null;
                rows[i].Buy.GetComponent<UIShape>().color = why == null ? UiKit.Green : UiKit.Grey;
            }
        }

        void Pick(Lesson lesson)
        {
            if (!desk.TryStart(worker, hall, lesson))
            {
                Refresh();
                return;
            }
            Close();
        }

        void Build()
        {
            var dim = UiKit.Shape("Dim", transform, new Color(0.15f, 0.1f, 0.07f, 0.45f), 0f);
            dim.raycastTarget = true;
            UiKit.Fill(dim.rectTransform);
            panel = dim.gameObject;
            var card = UiKit.Shape("Card", panel.transform, UiKit.Cream, 42f, UiKit.Brown, 7f).rectTransform;
            var height = 130f + rows.Length * (RowHeight + Gap) + 150f;
            UiKit.Put(card, new Vector2(0.5f, 0.5f), 0f, 0f, Width, height);
            var top = new Vector2(0.5f, 1f);
            title = UiKit.Text("Title", card, 46f, UiKit.Brown);
            UiKit.Put(title.rectTransform, top, 0f, -70f, Width - 80f, 70f);
            for (var i = 0; i < rows.Length; i++)
            {
                var lesson = Lessons[i];
                var row = UiKit.Shape(lesson.ToString(), card, Color.white, 26f, UiKit.Grey, 4f).rectTransform;
                UiKit.Put(row, top, 0f, -130f - i * (RowHeight + Gap) - RowHeight * 0.5f, Width - 80f, RowHeight);
                rows[i].Info = UiKit.Text("Info", row, 34f, UiKit.Brown, TextAlignmentOptions.Left);
                UiKit.Put(rows[i].Info.rectTransform, new Vector2(0f, 0.5f), 265f, 0f, 460f, RowHeight - 20f);
                rows[i].Buy = UiKit.Button("Buy", row, UiKit.Green, 38f, out rows[i].Price);
                UiKit.Put((RectTransform)rows[i].Buy.transform, new Vector2(1f, 0.5f), -140f, 0f, 230f, 100f);
                rows[i].Buy.onClick.AddListener(() => Pick(lesson));
            }
            var no = UiKit.Button("No", card, UiKit.Orange, 38f, out var noLabel);
            noLabel.text = "그만두기";
            UiKit.Put((RectTransform)no.transform, new Vector2(0.5f, 0f), 0f, 80f, 300f, 96f);
            no.onClick.AddListener(Close);
            panel.SetActive(false);
        }
    }
}
