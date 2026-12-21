using APC.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace APC.UI
{
    /// <summary>
    /// 배치 탭(알바 명부)의 직군 · 보관함 칸 1개. 클릭 또는 드롭으로 알바를 배치한다.
    /// 열리지 않은 직군(지게차 등)은 어둡게 · `잠김`.
    /// </summary>
    public sealed class RosterColumn : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] bool isReserve;
        [SerializeField] StaffRole role;
        [SerializeField, Tooltip("칸 제목 (`하차 (2)`)")] TMP_Text titleLabel;
        [SerializeField] string displayName;
        [SerializeField, Tooltip("알바 줄이 들어가는 곳 (격자 레이아웃)")] RectTransform content;

        Color? baseColor;

        public bool IsReserve => isReserve;
        public StaffRole Role => role;
        public RectTransform Content => content;

        /// <param name="max">자리 수 (M50-13 `n/자리`, int.MaxValue면 수만).</param>
        public void SetCount(int count, bool open = true, int max = int.MaxValue)
        {
            if (isReserve) open = true;
            var title = isReserve ? "대기 명단" : role == StaffRole.Forklift ? "지게차 열쇠" : StaffRules.RoleName(role); // 씬 글자(옛 보관함 · 스캔 · 운반)는 안 씀 (M50-13)
            var amount = max == int.MaxValue ? $"{count}" : $"{count}/{max}";
            if (titleLabel != null) titleLabel.text = open ? $"{title} <color=#8C6747>({amount})</color>" : $"{title} <size=70%>(잠김)</size>";
            if (TryGetComponent<UnityEngine.UI.Graphic>(out var background))
            {
                background.raycastTarget = true;
                baseColor ??= background.color;
                background.color = open ? baseColor.Value : baseColor.Value * new Color(0.85f, 0.85f, 0.85f);
            }
        }

        /// <summary>제목만 바꾼다 (목록 모양, M50-13).</summary>
        public void SetTitle(string text)
        {
            if (titleLabel != null) titleLabel.text = text;
        }

        public void OnPointerClick(PointerEventData eventData) => GetComponentInParent<RosterPanel>()?.SelectColumn(this);
    }
}
