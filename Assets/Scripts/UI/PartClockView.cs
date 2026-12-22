using APC.Core;
using APC.Economy;
using R3;
using TMPro;
using UnityEngine;
using VContainer;

namespace APC.UI
{
    /// <summary>HUD 파트 시계 (GDD 12.1, M26-1): `2일 오후 · 01:42`. 계약 전(파트 0)에는 숨기고, 10초 남으면 빨갛게.</summary>
    public sealed class PartClockView : MonoBehaviour
    {
        [Inject] APC.Economy.PartService partService; // R2-5
        [SerializeField] GameObject root;
        [SerializeField] TMP_Text label;
        [SerializeField] Color normalColor = Color.white;
        [SerializeField] Color warningColor = new(1f, 0.45f, 0.35f);
        [SerializeField, Min(0f)] float warningSeconds = 10f;

        void Start()
        {
            var parts = partService;
            if (parts == null)
            {
                root.SetActive(false);
                return;
            }

            parts.Part.Subscribe(_ => Refresh(parts)).AddTo(this);
            parts.Remaining.Subscribe(_ => Refresh(parts)).AddTo(this);
        }

        // R10-1: Remaining은 매 프레임 바뀐다 — 보이는 값(파트 · 날 · 초 · 튜토리얼 · 경고)이 같으면 글자를 안 고친다
        int shownNumber = -1, shownDay = -1, shownSeconds = -1;
        bool shownTutorial, shownWarning;
        string prefix;

        void Refresh(PartService parts)
        {
            var number = parts.Part.CurrentValue;
            root.SetActive(number > 0);
            if (number <= 0) return;

            var seconds = Mathf.CeilToInt(parts.Remaining.CurrentValue);
            var tutorial = parts.Tutorial;
            var warning = !tutorial && parts.Remaining.CurrentValue <= warningSeconds; // 튜토리얼은 시계 0이라 경고 색 빼기
            if (number == shownNumber && parts.Day == shownDay && tutorial == shownTutorial && warning == shownWarning && (tutorial || seconds == shownSeconds)) return;
            if (number != shownNumber || parts.Day != shownDay || tutorial != shownTutorial)
            {
                var kind = number == PartService.InboundPart ? "하차" : "상차";
                prefix = tutorial ? $"튜토리얼 · {kind}" : $"{parts.Day}일 {PartService.PartName(number)} · ";
            }
            shownNumber = number;
            shownDay = parts.Day;
            shownTutorial = tutorial;
            shownWarning = warning;
            shownSeconds = seconds;
            if (tutorial) label.text = prefix;
            else label.SetClock(seconds, prefix);
            label.color = warning ? warningColor : normalColor;
        }
    }
}
