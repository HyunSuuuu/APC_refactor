using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>달력의 날짜 칸 하나 (UI 문서 22, `CalendarCell.prefab`). 이번 달이 아닌 자리는 빈칸으로 자리만 차지한다.</summary>
    public sealed class CalendarCell : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] Image card;
        [SerializeField] TMP_Text label;
        [SerializeField, Tooltip("지출 있는 날 점")] GameObject dot;
        [SerializeField] Color normal = Color.white, today = Color.yellow;

        public void Init(Action<CalendarCell> pick) => button.onClick.AddListener(() => pick(this));

        /// <summary>이 칸의 게임 날짜 (1 = 첫날). 빈칸이면 의미 없음.</summary>
        public int Day { get; private set; }

        public void ShowBlank()
        {
            card.enabled = button.interactable = false;
            label.text = "";
            dot.SetActive(false);
        }

        public void Show(int day, int dayOfMonth, bool isToday, bool spent)
        {
            Day = day;
            card.enabled = button.interactable = true;
            card.color = isToday ? today : normal;
            label.text = dayOfMonth.ToString();
            dot.SetActive(spent);
        }
    }
}
