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
    /// 우측 상단(Right Top) 상시 시간 HUD: 상단 현재 파트 텍스트 + 중앙 파트 이미지 + 하단 남은 시간 텍스트.
    /// 새 물류센터(파트 없음)는 날짜와 흐르는 시각(24시간), 시각에 맞는 오전 · 오후 · 새벽 그림을 보인다.
    /// 패널 배경색은 회전 다이얼 호의 파트별 배경색(오전 #F5C242 · 오후 #EA7628 · 새벽 #2E4A62)과 동일하게 바뀐다.
    /// </summary>
    public sealed class PartDialHud : MonoBehaviour
    {
        [Inject] APC.Economy.PartService partService; // R2-5
        [SerializeField] GameObject root;
        [SerializeField, Tooltip("파트 색으로 칠할 바탕. 비우면 바탕 · 글자 색을 씬에 칠한 대로 둠")] Image panelBg;
        [SerializeField] TMP_Text dayLabel;
        [SerializeField, Tooltip("1일차의 월 · 일. 월이 0이면 `n일차`로 표시")] int startMonth;
        [SerializeField] int startDay = 1;
        [SerializeField] TMP_Text partLabel;
        [SerializeField] Image partIcon;
        [SerializeField] TMP_Text timeLabel;

        [Header("파트별 시간 이미지")]
        [SerializeField] Sprite morningIcon;
        [SerializeField] Sprite afternoonIcon;
        [SerializeField] Sprite dawnIcon;
        [SerializeField, Tooltip("그림 뒤 둥근 판. 비우면 없음")] Image iconPlate;
        [SerializeField, Tooltip("판 색: 오전 · 오후 · 새벽")] Color[] plateColors = { new(0.55f, 0.82f, 0.97f), new(0.93f, 0.45f, 0.33f), new(0.23f, 0.25f, 0.5f) };

        [Header("텍스트 색")]
        [SerializeField] Color warningColor = new(1f, 0.35f, 0.28f, 1f);
        [SerializeField, Min(0f)] float warningSeconds = 10f;

        int shownPart, shownIcon;
        int shownTimeNumber = -1, shownSeconds = -1; // RefreshTime이 보인 값 (R10-1)
        bool shownTimeTutorial, shownWarning;
        bool shownIdle; // 튜토리얼 시작 전(파트 0)인데 '튜토리얼'로 보이는 중
        Color sceneTimeColor;

        void Awake() => sceneTimeColor = timeLabel != null ? timeLabel.color : Color.white;

        /// <summary>게임 날짜(1 = 첫날)의 달력 날짜.</summary>
        public System.DateTime DateOf(int day) => new System.DateTime(2026, Mathf.Max(1, startMonth), startDay).AddDays(day - 1);

        string DayText(int day)
        {
            if (startMonth <= 0) return $"{day}일차";
            var date = DateOf(day);
            return $"{date.Month}월 {date.Day}일";
        }

        void Update()
        {
            // 파트 0일 때 튜토리얼 여부(StartSequence.OfficeBuilt)는 파트 변경 없이 바뀔 수 있다
            var parts = partService;
            if (parts == null || parts.Partless || parts.Part.CurrentValue > 0) return;
            if (PartService.TutorialPhase(partService) != shownIdle) OnPartChanged(parts, 0);
        }

        void Start()
        {
            var parts = partService;
            if (parts == null)
            {
                if (root != null) root.SetActive(false);
                return;
            }

            parts.Part.Subscribe(p => OnPartChanged(parts, p)).AddTo(this);
            parts.Remaining.Subscribe(_ => RefreshTime(parts)).AddTo(this);
            parts.OnNewDay.Subscribe(_ => OnPartChanged(parts, parts.Part.CurrentValue)).AddTo(this);
        }

        void OnPartChanged(PartService parts, int number)
        {
            // 튜토리얼 동안은 파트 0(시작 전)이어도 시계 없이 '튜토리얼'로 띄워 둔다 (2026-12-14 사용자)
            shownIdle = number <= 0 && !parts.Partless && PartService.TutorialPhase(partService);
            if (shownIdle) number = PartService.InboundPart;
            var tutorial = parts.Tutorial || shownIdle;
            if (root != null) root.SetActive(number > 0);
            if (number <= 0)
            {
                shownPart = 0;
                return;
            }

            var changed = shownPart > 0 && shownPart != number;
            shownPart = number;

            var bgColor = number == 1 ? PartDialArt.PhaseAm
                : number == 2 ? PartDialArt.PhasePm
                : PartDialArt.PhaseDawn;
            var fgColor = number == 1 ? PartDialArt.InkBrown : PartDialArt.PanelIvory;

            if (panelBg != null)
            {
                panelBg.DOKill();
                if (changed) panelBg.DOColor(bgColor, 0.28f).SetEase(Ease.OutQuad).SetLink(gameObject);
                else panelBg.color = bgColor;
            }

            if (dayLabel != null)
                dayLabel.text = tutorial ? "튜토리얼" : DayText(parts.Day);

            if (partLabel != null)
            {
                partLabel.text = tutorial ? "튜토리얼" : PartService.PartName(number);
                if (panelBg != null) partLabel.color = fgColor;
            }

            SetIcon(parts.Partless ? parts.ClockPhase : number);
            RefreshTime(parts);
        }

        void SetIcon(int number)
        {
            if (number == shownIcon) return;
            var changed = shownIcon > 0;
            shownIcon = number;
            if (iconPlate != null && number >= 1 && number <= plateColors.Length)
            {
                iconPlate.DOKill();
                if (changed) iconPlate.DOColor(plateColors[number - 1], 0.28f).SetLink(gameObject);
                else iconPlate.color = plateColors[number - 1];
            }
            if (partIcon != null)
            {
                partIcon.sprite = number == 1 ? morningIcon
                    : number == 2 ? afternoonIcon
                    : dawnIcon;
                partIcon.preserveAspect = true;

                if (changed)
                {
                    partIcon.rectTransform.DOKill();
                    partIcon.rectTransform.localScale = Vector3.one * 0.8f;
                    partIcon.rectTransform.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetLink(gameObject);
                }
            }
        }

        void RefreshTime(PartService parts)
        {
            var number = parts.Part.CurrentValue;
            var tutorial = parts.Tutorial || shownIdle;
            if (number <= 0 && shownIdle) number = PartService.InboundPart;
            if (number <= 0 || timeLabel == null) return;

            var seconds = parts.Partless ? parts.ClockMinute : Mathf.CeilToInt(parts.Remaining.CurrentValue); // 시각도 분 = SetClock의 `분:초` 모양 그대로
            var isWarning = !tutorial && !parts.Partless && parts.Remaining.CurrentValue <= warningSeconds;
            // R10-1: Remaining은 매 프레임 바뀐다 — 보이는 값이 같으면 글자 · 색을 안 고친다
            if (number == shownTimeNumber && tutorial == shownTimeTutorial && isWarning == shownWarning && (tutorial || seconds == shownSeconds)) return;
            shownTimeNumber = number;
            shownTimeTutorial = tutorial;
            shownWarning = isWarning;
            shownSeconds = seconds;
            if (tutorial) timeLabel.text = number == PartService.InboundPart ? "하차" : "상차";
            else timeLabel.SetClock(seconds);
            if (parts.Partless) SetIcon(parts.ClockPhase);

            var normalColor = panelBg == null ? sceneTimeColor : number == 1 ? PartDialArt.InkBrown : PartDialArt.PanelIvory;
            timeLabel.color = isWarning ? warningColor : normalColor;
        }
    }
}
