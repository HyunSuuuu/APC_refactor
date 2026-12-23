using TMPro;
using UnityEngine;
using UnityEngine.UI;
using APC.Visuals;

namespace APC.UI
{
    /// <summary>
    /// 설정 창 계정 연동 칸 표시 (지금은 Google만). 연동 처리는 하지 않는다 —
    /// 기능 쪽이 <see cref="GoogleButton"/>.onClick을 받아 처리한 뒤 <see cref="SetLinked"/>로 보이는 상태만 바꾼다.
    /// </summary>
    public sealed class SettingsAccountView : MonoBehaviour
    {
        [SerializeField] Button googleButton;
        [SerializeField] TMP_Text statusText;
        [SerializeField] UIShape badge;
        [SerializeField] TMP_Text badgeText;
        [SerializeField] UIShape buttonFace;
        [SerializeField] TMP_Text buttonLabel;

        [Header("글자")]
        [SerializeField] string guestStatus = "게스트 계정 (미연동)";
        [SerializeField] string linkedStatus = "Google 계정으로 안전하게 연동됨";
        [SerializeField] string guestBadge = "GUEST";
        [SerializeField] string linkedBadge = "LINKED";
        [SerializeField] string guestButton = "Google 연동";
        [SerializeField] string linkedButton = "Google 연동됨";

        [Header("색")]
        [SerializeField] Color badgeGuestFill = new(0.875f, 0.812f, 0.686f, 1f);
        [SerializeField] Color badgeGuestText = new(0.478f, 0.384f, 0.302f, 1f);
        [SerializeField] Color badgeLinkedFill = new(0.435f, 0.510f, 0.353f, 1f);
        [SerializeField] Color badgeLinkedText = new(0.980f, 0.961f, 0.925f, 1f);
        [SerializeField] Color buttonGuestFill = new(0.937f, 0.894f, 0.824f, 1f);
        [SerializeField] Color buttonLinkedFill = new(0.902f, 0.714f, 0.271f, 1f);
        [SerializeField] Color buttonOutline = new(0.290f, 0.216f, 0.157f, 1f);

        [SerializeField] bool linked;

        public Button GoogleButton => googleButton;
        public bool Linked => linked;

        void OnEnable() => Apply();

        /// <summary>연동 상태 표시만 바꾼다.</summary>
        public void SetLinked(bool value)
        {
            linked = value;
            Apply();
        }

        void Apply()
        {
            if (statusText != null) statusText.text = linked ? linkedStatus : guestStatus;
            if (badgeText != null)
            {
                badgeText.text = linked ? linkedBadge : guestBadge;
                badgeText.color = linked ? badgeLinkedText : badgeGuestText;
            }
            if (badge != null) badge.SetColors(linked ? badgeLinkedFill : badgeGuestFill, Color.clear);
            if (buttonFace != null) buttonFace.SetColors(linked ? buttonLinkedFill : buttonGuestFill, buttonOutline);
            if (buttonLabel != null) buttonLabel.text = linked ? linkedButton : guestButton;
        }
    }
}
