using System;
using APC.Core;
using APC.Economy;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 달력 (UI 문서 22) + 지출 말풍선 (23): HUD 날짜 칸을 누르면 이번 달이 뜨고, 날짜를 누르면 그날 쓴 돈이 바로 위에 뜬다.
    /// 창은 씬 `HudTop/Calendar`에 꺼진 채 있다. 떠 있는 동안 이동만 막고 시간은 흐른다.
    /// </summary>
    public sealed class CalendarPopup : MonoBehaviour
    {
        const float PopSeconds = 0.2f;

        [SerializeField, Tooltip("HUD 날짜 칸 — 날짜도 여기서 읽는다")] PartDialHud clock;
        [SerializeField] Button openButton, close;
        [SerializeField] GameObject panel;
        [SerializeField] RectTransform window;
        [SerializeField] TMP_Text title;
        [SerializeField, Tooltip("7칸 × 6줄. 여섯째 줄은 6주에 걸친 달에만 켠다")] CalendarCell[] cells;
        [SerializeField] GridLayoutGroup grid;

        [Header("지출 말풍선 (23)")]
        [SerializeField, Tooltip("말풍선 바깥 — 누르면 말풍선만 닫힘")] Button outside;
        [SerializeField] RectTransform bubble, tail;
        [SerializeField] TMP_Text bubbleTitle;
        [SerializeField, Tooltip("지출 종류마다 한 줄 (SpendLedger.Kinds 수만큼)")] RectTransform[] lines;
        [SerializeField] TMP_Text[] names, amounts;
        [SerializeField, Min(0f)] float minHeight = 300f, linesTop = 100f, bottomPad = 30f, sideRoom = 280f;

        [Inject] GameManager game;
        [Inject] PartService parts;

        CalendarCell picked;

        public bool IsOpen => panel.activeSelf;

        void Awake()
        {
            panel.SetActive(false);
            openButton.onClick.AddListener(Open);
            close.onClick.AddListener(Close);
            outside.onClick.AddListener(HideBubble);
            foreach (var cell in cells) cell.Init(ShowBubble);
        }

        void Start()
            => Observable.Merge(parts.Spends.OnChanged, parts.OnNewDay).Subscribe(_ => { if (IsOpen) Refresh(); }).AddTo(this);

        void Open()
        {
            if (IsOpen || game.State.CurrentValue != GameState.Playing) return;
            game.OpenPopup(stopTime: false);
            HideBubble();
            panel.SetActive(true);
            Refresh();
            Pop(window);
        }

        /// <summary>뒤로가기. 말풍선이 떠 있으면 그것만 먼저 닫는다.</summary>
        public void Back()
        {
            if (outside.gameObject.activeSelf) HideBubble();
            else Close();
        }

        void Close()
        {
            if (!IsOpen) return;
            HideBubble();
            panel.SetActive(false);
            game.ClosePopup(stopTime: false);
        }

        void Refresh()
        {
            var today = clock.DateOf(parts.Day);
            var first = new DateTime(today.Year, today.Month, 1);
            var firstDay = parts.Day - (today.Day - 1); // 1일의 게임 날짜 (첫 달은 0 이하일 수 있다)
            var lead = (int)first.DayOfWeek; // 일요일부터
            var count = DateTime.DaysInMonth(today.Year, today.Month);
            var rows = lead + count > 35 ? 6 : 5;
            title.text = $"{today.Year}년 {today.Month}월";
            var area = ((RectTransform)grid.transform).rect.height;
            grid.cellSize = new Vector2(grid.cellSize.x, (area - grid.spacing.y * (rows - 1)) / rows);
            for (var i = 0; i < cells.Length; i++)
            {
                cells[i].gameObject.SetActive(i < rows * 7);
                var date = i - lead + 1;
                if (date < 1 || date > count) cells[i].ShowBlank();
                else cells[i].Show(firstDay + date - 1, date, date == today.Day, parts.Spends.Total(firstDay + date - 1) > 0);
            }
            if (picked != null) FillBubble();
        }

        void ShowBubble(CalendarCell cell)
        {
            picked = cell;
            outside.gameObject.SetActive(true);
            FillBubble();
            Pop(bubble);
        }

        void HideBubble()
        {
            picked = null;
            outside.gameObject.SetActive(false);
        }

        void FillBubble()
        {
            var date = clock.DateOf(picked.Day);
            bubbleTitle.text = $"{date.Month}월 {date.Day}일";
            var shown = 0;
            foreach (var kind in SpendLedger.Kinds)
            {
                var amount = parts.Spends.Of(picked.Day, kind);
                if (amount <= 0) continue;
                names[shown].text = SpendLedger.Label(kind);
                amounts[shown++].SetGrouped(amount, "₩");
            }
            if (shown == 0)
            {
                names[0].text = "쓴 돈이 없어요";
                amounts[shown++].text = "";
            }
            for (var i = 0; i < lines.Length; i++) lines[i].gameObject.SetActive(i < shown);
            bubble.sizeDelta = new Vector2(bubble.sizeDelta.x, Mathf.Max(minHeight, linesTop + shown * lines[0].sizeDelta.y + bottomPad));

            // 칸 바로 위 가운데 (화면 옆으로 넘치면 밀고 꼬리만 칸을 가리킨다)
            var cell = (RectTransform)picked.transform;
            var top = bubble.parent.InverseTransformPoint(cell.TransformPoint(new Vector3(cell.rect.center.x, cell.rect.yMax)));
            var x = Mathf.Clamp(top.x, -sideRoom, sideRoom);
            bubble.localPosition = new Vector3(x, top.y + tail.sizeDelta.y * 0.6f);
            tail.anchoredPosition = new Vector2(top.x - x, tail.anchoredPosition.y);
        }

        static void Pop(RectTransform target)
        {
            target.DOKill();
            target.localScale = Vector3.one * 0.9f;
            target.DOScale(1f, PopSeconds).SetEase(Ease.OutBack).SetUpdate(true).SetLink(target.gameObject);
        }
    }
}
