using APC.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 알바 명부의 직무별 인덱스 탭 1개 (파트 탭 아래).
    /// 클릭 시 해당 직무 목록으로 전환하고, 드래그 드롭 대상이 된다.
    /// </summary>
    public sealed class RosterRoleTab : MonoBehaviour
    {
        [SerializeField] StaffRole role;
        [SerializeField] string displayName;
        [SerializeField] Button button;
        [SerializeField] Image background;
        [SerializeField] Image dot;
        [SerializeField] TMP_Text label;
        [SerializeField] Outline outline;

        static readonly Color ActiveBg = Color.white;
        static readonly Color InactiveBg = new(0.96f, 0.93f, 0.87f);
        static readonly Color LockedBg = new(0.86f, 0.82f, 0.76f);
        static readonly Color HoverBg = new(1f, 0.95f, 0.82f);

        Color roleColor = Color.gray;
        bool isOpen = true;
        bool isActive;

        public StaffRole Role => role;
        public string DisplayName => displayName;

        void Awake()
        {
            if (button == null) button = GetComponent<Button>();
            if (background == null) background = GetComponent<Image>();
            if (outline == null) outline = GetComponent<Outline>();
            if (button != null) button.onClick.AddListener(() => GetComponentInParent<RosterPanel>()?.SelectRole(role));
        }

        /// <param name="max">자리 수 (M50-13 `n/자리`, int.MaxValue면 수만).</param>
        public void Bind(Color color, int count, int max, bool open, bool active)
        {
            roleColor = color;
            isOpen = open;
            isActive = active;
            if (dot != null) dot.color = color;
            if (label != null)
            {
                var title = role == StaffRole.Forklift ? "열쇠" : StaffRules.RoleName(role); // 씬 글자(옛 스캔 · 운반)는 안 씀 (M50-13)
                var amount = max == int.MaxValue ? $"{count}" : $"{count}/{max}";
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.text = open ? $"{title} <color=#7A5C42>({amount})</color>" : $"{title} <color=#8B7B6B>(잠김)</color>";
                label.color = open ? new Color(0.24f, 0.16f, 0.09f) : new Color(0.55f, 0.48f, 0.42f);
            }
            ApplyVisual(false);
        }

        public void SetDropHover(bool hover) => ApplyVisual(hover);

        void ApplyVisual(bool hover)
        {
            if (background != null)
            {
                background.color = hover ? HoverBg : !isOpen ? LockedBg : isActive ? ActiveBg : InactiveBg;
            }
            if (outline != null)
            {
                outline.effectColor = hover ? (isOpen ? roleColor : new Color(0.79f, 0.23f, 0.23f)) : isActive ? roleColor : new Color(0.84f, 0.77f, 0.67f);
                outline.effectDistance = hover || isActive ? new Vector2(3f, -3f) : new Vector2(1.5f, -1.5f);
            }
        }
    }
}
