using APC.Economy;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 지난 정산 버튼 (2026-12-28 사용자): 사장실 화면이 떠 있는 동안 지나간 정산을 화면을 닫은 뒤 5초 동안 오른쪽 아래에서 커졌다 작아졌다 하며 알린다. 누르면 그 영수증을 다시 본다.
    /// 씬 `HudTop/SettlementButton`에 꺼진 채 있다. 사장실보다 앞 순서라 사장실 화면에 가려진 채 기다린다.
    /// </summary>
    public sealed class SettlementButton : MonoBehaviour
    {
        const float Seconds = 5f;
        const float PulseSize = 0.3f;
        const float PulseSpeed = 5f; // 라디안/초 `임시` — 약 1.3초에 한 번

        [SerializeField] Button button;
        [SerializeField, Tooltip("이 영수증이 떠 있는 동안은 5초를 세지 않는다")] QuickReceipt quickReceipt;

        [Inject] BossRoomView bossRoom;
        [Inject] SettlementPopup popup;

        SettlementResult result;
        float shown;

        void Awake() => button.onClick.AddListener(() =>
        {
            gameObject.SetActive(false);
            popup.Review(result);
        });

        /// <summary>여러 번 지나갔으면 마지막 정산만.</summary>
        public void Show(SettlementResult passed)
        {
            result = passed;
            shown = 0f;
            gameObject.SetActive(true);
        }

        void Update()
        {
            shown = bossRoom.IsOpen || quickReceipt.IsBusy ? 0f : shown + Time.unscaledDeltaTime; // 5초는 사장실을 닫고 빠른 영수증까지 자른 때부터
            transform.localScale = Vector3.one * (1f + PulseSize * Mathf.Sin(shown * PulseSpeed));
            if (shown >= Seconds) gameObject.SetActive(false);
        }
    }
}
