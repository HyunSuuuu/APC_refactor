using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 공용 확인창 (네 · 아니오, UI 문서 2) · 알림창 (버튼 하나, UI 문서 3) — 2026-12-28. 확인 · 알림은 화면마다 따로 만들지 않고 모두 이것을 주입받아 쓴다.
    /// 창 모양 · 자리는 그대로고 제목 · 문구만 바뀐다. UI는 프리팹 `Resources/DialogUI` — `NewGame`은 씬에 놓여 있고(두 창은 꺼진 채), 안 놓인 씬은 컨테이너가 불러온다.
    /// </summary>
    public sealed class DialogUI : MonoBehaviour
    {
        const float PopSeconds = 0.2f;

        [Header("2 확인창")]
        [SerializeField] GameObject confirmPanel;
        [SerializeField] RectTransform confirmWindow;
        [SerializeField] TMP_Text confirmTitle, confirmMessage, yesLabel, noLabel;
        [SerializeField] Button yesButton, noButton;

        [Header("3 알림창")]
        [SerializeField] GameObject alertPanel;
        [SerializeField] RectTransform alertWindow;
        [SerializeField] TMP_Text alertTitle, alertMessage;
        [SerializeField] Button okButton;
        [SerializeField, Tooltip("그림 칸 — 보상 · 아이템 · 열린 공간이 있을 때만")] GameObject pictureFrame;
        [SerializeField] Image picture;
        [SerializeField, Tooltip("창 높이 · 가운데에서 위로 (그림 없을 때)")] Vector2 plainLayout = new(440f, 0f);
        [SerializeField, Tooltip("창 높이 · 가운데에서 위로 (그림 있을 때)")] Vector2 pictureLayout = new(820f, 110f);

        Action onYes;

        /// <summary>창을 띄운 횟수 — 내가 띄운 창이 아직 그대로인지 볼 때.</summary>
        public int Serial { get; private set; }

        /// <summary>둘 중 하나라도 떠 있는가.</summary>
        public bool IsOpen => confirmPanel.activeSelf || alertPanel.activeSelf;

        void Awake()
        {
            Close(); // 씬에서 고치느라 켜 둔 채 저장해도 닫힌 채 시작
            yesButton.onClick.AddListener(Accept);
            noButton.onClick.AddListener(Close);
            okButton.onClick.AddListener(Close);
        }

        /// <summary>[네]를 누른 것과 같다.</summary>
        public void Accept()
        {
            if (!yesButton.interactable) return;
            var then = onYes;
            Close(); // 먼저 닫아야 then이 알림창을 바로 띄울 수 있다
            then?.Invoke();
        }

        /// <summary>[네]를 누르면 닫고 yes. [아니오]는 닫기만 한다. 버튼 글자는 상점 안내만 바꾼다 (UI 문서 2). canYes = false면 [네]가 꺼진다 (까닭은 문구에).</summary>
        public void Confirm(string title, string message, Action yes, string yesText = "네", string noText = "아니오", bool canYes = true)
        {
            Close();
            onYes = yes;
            confirmTitle.text = title;
            confirmMessage.text = message;
            yesLabel.text = yesText;
            yesButton.interactable = canYes;
            noLabel.text = noText;
            Show(confirmPanel, confirmWindow);
        }

        /// <summary>[확인] 하나. image를 주면 그림 칸이 나온다.</summary>
        public void Alert(string title, string message, Sprite image = null)
        {
            Close();
            alertTitle.text = title;
            alertMessage.text = message;
            pictureFrame.SetActive(image != null);
            picture.sprite = image;
            var layout = image != null ? pictureLayout : plainLayout;
            alertWindow.sizeDelta = new Vector2(alertWindow.sizeDelta.x, layout.x);
            alertWindow.anchoredPosition = new Vector2(0f, layout.y);
            Show(alertPanel, alertWindow);
        }

        /// <summary>아무 일 없이 닫는다 (= 아니오). 물어본 화면이 먼저 닫히거나 물을 까닭이 사라졌을 때.</summary>
        public void Close()
        {
            onYes = null;
            confirmPanel.SetActive(false);
            alertPanel.SetActive(false);
        }

        void Show(GameObject panel, RectTransform window)
        {
            Serial++;
            panel.SetActive(true);
            window.DOKill();
            window.localScale = Vector3.one * 0.9f;
            window.DOScale(1f, PopSeconds).SetEase(Ease.OutBack).SetUpdate(true).SetLink(panel); // 게임이 멈춘 화면에서도 뜬다
        }
    }
}
