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

        [Header("텍스트 색")]
        [SerializeField] Color warningColor = new(1f, 0.35f, 0.28f, 1f);
        [SerializeField, Min(0f)] float warningSeconds = 10f;

        int shownPart;
        int shownTimeNumber = -1, shownSeconds = -1; // RefreshTime이 보인 값 (R10-1)
        bool shownTimeTutorial, shownWarning;
        bool shownIdle; // 튜토리얼 시작 전(파트 0)인데 '튜토리얼'로 보이는 중
        Color sceneTimeColor;

        void Awake() => sceneTimeColor = timeLabel != null ? timeLabel.color : Color.white;

        string DayText(int day)
        {
            if (startMonth <= 0) return $"{day}일차";
            var date = new System.DateTime(2026, startMonth, startDay).AddDays(day - 1);
            return $"{date.Month}월 {date.Day}일";
        }

        void Update()
        {
            // 파트 0일 때 튜토리얼 여부(StartSequence.OfficeBuilt)는 파트 변경 없이 바뀔 수 있다
            var parts = partService;
            if (parts == null || parts.Clockless || parts.Part.CurrentValue > 0) return;
            if (PartService.TutorialPhase(partService) != shownIdle) OnPartChanged(parts, 0);
        }

        void Start()
        {
            var parts = partService;
            if (parts == null || parts.Clockless) // 새 물류센터는 시계가 없다 (GDD 11.1)
            {
                if (root != null) root.SetActive(false);
                return;
            }

            parts.Part.Subscribe(p => OnPartChanged(parts, p)).AddTo(this);
            parts.Remaining.Subscribe(_ => RefreshTime(parts)).AddTo(this);
        }

        void OnPartChanged(PartService parts, int number)
        {
            // 튜토리얼 동안은 파트 0(시작 전)이어도 시계 없이 '튜토리얼'로 띄워 둔다 (2026-12-14 사용자)
            shownIdle = number <= 0 && PartService.TutorialPhase(partService);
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

            RefreshTime(parts);
        }

        void RefreshTime(PartService parts)
        {
            var number = parts.Part.CurrentValue;
            var tutorial = parts.Tutorial || shownIdle;
            if (number <= 0 && shownIdle) number = PartService.InboundPart;
            if (number <= 0 || timeLabel == null) return;

            var seconds = Mathf.CeilToInt(parts.Remaining.CurrentValue);
            var isWarning = !tutorial && parts.Remaining.CurrentValue <= warningSeconds;
            // R10-1: Remaining은 매 프레임 바뀐다 — 보이는 값이 같으면 글자 · 색을 안 고친다
            if (number == shownTimeNumber && tutorial == shownTimeTutorial && isWarning == shownWarning && (tutorial || seconds == shownSeconds)) return;
            shownTimeNumber = number;
            shownTimeTutorial = tutorial;
            shownWarning = isWarning;
            shownSeconds = seconds;
            if (tutorial) timeLabel.text = number == PartService.InboundPart ? "하차" : "상차";
            else timeLabel.SetClock(seconds);

            var normalColor = panelBg == null ? sceneTimeColor : number == 1 ? PartDialArt.InkBrown : PartDialArt.PanelIvory;
            timeLabel.color = isWarning ? warningColor : normalColor;
        }
    }
}
