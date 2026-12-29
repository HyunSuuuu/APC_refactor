using System;
using APC.Core;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// HUD 메뉴 (2026-12-28, UI 문서 20). 메뉴 버튼을 누르면 X로 바뀌고 아래로 둥근 버튼 6개가 펼쳐진다. 화면을 어둡게 하지 않고 시간도 흐른다.
    /// 버튼은 씬에 놓아 두고 `SetActive`로 켠다. 하나를 누르거나 다른 창이 뜨면 접힌다. [설정]은 <see cref="SettingsPopup"/>이 직접 듣는다 (openButton).
    /// </summary>
    public sealed class MenuView : MonoBehaviour
    {
        [Serializable]
        struct Soon
        {
            public Button button;
            [Tooltip("아직 창이 없어 대신 띄울 알림")] public string message;
        }

        [SerializeField, Tooltip("HUD 메뉴 버튼 — 펼치면 닫기")] Button toggle;
        [SerializeField] GameObject menuIcon, closeIcon;
        [SerializeField, Tooltip("버튼 6개의 부모 (꺼진 채)")] RectTransform items;
        [SerializeField] Button quit;
        [SerializeField, Tooltip("아직 창이 없는 것: 미션 · 도감 · 공지 · 버그 리포트")] Soon[] soon;
        [SerializeField, Tooltip("펼친 동안 숨기는 것 — 버튼과 자리가 겹치는 날짜 칸")] GameObject covered;

        const float BottomMargin = 30f;

        [Inject] GameManager gameManager;
        [Inject] SettingsPopup settings;
        [Inject] Toasts toasts;

        public bool IsOpen => items.gameObject.activeSelf;

        void Awake()
        {
            Show(false);
            toggle.onClick.AddListener(() => Show(!IsOpen));
            quit.onClick.AddListener(() =>
            {
                Show(false);
                settings.AskQuit();
            });
            foreach (var item in soon)
            {
                item.button.onClick.AddListener(() =>
                {
                    Show(false);
                    toasts.Show(ToastKind.Info, item.message);
                });
            }
        }

        void Update()
        {
            if (!IsOpen) return;
            if (gameManager.State.CurrentValue != GameState.Playing) Show(false); // 설정 · 사장실 · 정산이 떴다
            else Fit();
        }

        public void Close() => Show(false);

        void Show(bool on)
        {
            items.gameObject.SetActive(on);
            menuIcon.SetActive(!on);
            closeIcon.SetActive(on);
            covered.SetActive(!on);
            if (!on) return;
            Fit();
            for (var i = 0; i < items.childCount; i++)
            {
                var item = items.GetChild(i);
                item.DOKill();
                item.localScale = Vector3.zero;
                item.DOScale(1f, 0.22f).SetDelay(i * 0.03f).SetEase(Ease.OutBack, 1.4f).SetUpdate(true).SetLink(item.gameObject);
            }
        }

        // 가로 화면은 세로가 짧아 줄 전체를 줄여 넣는다
        void Fit()
        {
            var room = ((RectTransform)transform).rect.height + items.anchoredPosition.y - BottomMargin;
            items.localScale = Vector3.one * Mathf.Min(1f, room / items.rect.height);
        }
    }
}
