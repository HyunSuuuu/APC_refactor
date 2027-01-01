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
    /// <summary>오른쪽 위 날짜 · 시각 HUD (GDD 8.2 · 11.1): 달력 날짜, 흐르는 시각(24시간), 시각에 맞는 오전 · 오후 · 새벽 그림. 씬 `HudTop/DayHud`.</summary>
    public sealed class DayHud : MonoBehaviour
    {
        [SerializeField] GameObject root;
        [SerializeField] TMP_Text dayLabel;
        [SerializeField, Tooltip("1일차의 월 · 일")] int startMonth = 1;
        [SerializeField] int startDay = 1;
        [SerializeField] TMP_Text timeLabel;

        [Header("시간대 그림")]
        [SerializeField] Image partIcon;
        [SerializeField] Sprite morningIcon;
        [SerializeField] Sprite afternoonIcon;
        [SerializeField] Sprite dawnIcon;
        [SerializeField, Tooltip("그림 뒤 둥근 판")] Image iconPlate;
        [SerializeField, Tooltip("판 색: 오전 · 오후 · 새벽")] Color[] plateColors = { new(0.55f, 0.82f, 0.97f), new(0.93f, 0.45f, 0.33f), new(0.23f, 0.25f, 0.5f) };

        [Inject] DayService day;

        int shownPhase, shownMinute = -1;

        /// <summary>게임 날짜(1 = 첫날)의 달력 날짜.</summary>
        public System.DateTime DateOf(int gameDay) => new System.DateTime(2026, startMonth, startDay).AddDays(gameDay - 1);

        void Start()
        {
            day.Started.Subscribe(on =>
            {
                root.SetActive(on);
                Refresh();
            }).AddTo(this);
            day.Remaining.Subscribe(_ => RefreshTime()).AddTo(this);
            day.OnNewDay.Subscribe(_ => Refresh()).AddTo(this);
        }

        void Refresh()
        {
            dayLabel.text = $"{DateOf(day.Day):M월 d일}";
            RefreshTime();
        }

        void RefreshTime()
        {
            var minute = day.ClockMinute;
            if (!day.Started.CurrentValue || minute == shownMinute) return; // R10-1: 남은 시간은 매 프레임 바뀐다 — 보이는 값이 같으면 글자를 안 고친다
            shownMinute = minute;
            timeLabel.SetClock(minute); // 시 : 분 = SetClock의 `분:초` 모양 그대로
            SetPhase(day.ClockPhase);
        }

        void SetPhase(int phase)
        {
            if (phase == shownPhase) return;
            var changed = shownPhase > 0;
            shownPhase = phase;
            var color = plateColors[phase - 1];
            iconPlate.DOKill();
            if (changed) iconPlate.DOColor(color, 0.28f).SetLink(gameObject);
            else iconPlate.color = color;
            partIcon.sprite = phase == 1 ? morningIcon : phase == 2 ? afternoonIcon : dawnIcon;
            partIcon.preserveAspect = true;
            if (!changed) return;
            partIcon.rectTransform.DOKill();
            partIcon.rectTransform.localScale = Vector3.one * 0.8f;
            partIcon.rectTransform.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetLink(gameObject);
        }
    }
}
