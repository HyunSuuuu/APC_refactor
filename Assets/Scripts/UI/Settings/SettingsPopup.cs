using APC.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 설정 창 (UI 문서 6). 이 오브젝트는 항상 켜 두고, 자식 창(<see cref="SettingsRows"/>)만 켜고 끈다. 열려 있는 동안 GameManager.OpenPopup으로 시간 정지.
    /// 열기 = HUD 메뉴(<see cref="MenuView"/>) · 시작 화면, 닫기 = X · 뒤로가기(모바일 Back = Escape).
    /// 뒤로가기는 떠 있는 것 하나를 닫고, 아무 창도 없으면 게임 종료를 묻는다 ([네] = 저장을 기다린 뒤 앱 종료).
    /// </summary>
    public sealed class SettingsPopup : MonoBehaviour
    {
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] Core.GameSave save; // R2-5
        [Inject] DialogUI dialog;

        [SerializeField, Tooltip("HUD 메뉴의 [설정] 버튼")] Button openButton;
        [SerializeField, Tooltip("HUD 메뉴 (UI 문서 20) — 펼쳐져 있으면 뒤로가기가 먼저 접는다")] MenuView menu;
        [SerializeField, Tooltip("잠긴 구역 말풍선 (UI 문서 12) — 떠 있으면 뒤로가기가 먼저 닫는다")] LockedAreaPopup lockedArea;
        [SerializeField, Tooltip("주요 건물 원형 메뉴 (UI 문서 13) — 떠 있으면 뒤로가기가 먼저 닫는다")] BuildingMenu buildingMenu;
        [SerializeField, Tooltip("누적 수익 팝업 (UI 문서 24) — 떠 있으면 뒤로가기가 먼저 닫는다")] EarningsPopup earnings;
        [SerializeField, Tooltip("달력 (UI 문서 22) — 말풍선 → 달력 순서로 닫는다")] CalendarPopup calendar;
        [SerializeField, Tooltip("켜고 끄는 창")] GameObject window;
        [SerializeField] Button closeButton;

        public bool IsOpen { get; private set; }

        void Awake()
        {
            window.SetActive(false);
            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
        }

        void OnDestroy()
        {
            if (IsOpen && gameManager != null) gameManager.ClosePopup();
            IsOpen = false;
        }

        // 모바일 뒤로가기 = Input System의 Escape 키 (에디터 · PC도 Esc)
        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
            if (dialog.IsOpen) dialog.Close(); // 확인창 먼저 닫음 (= 취소)
            else if (IsOpen) Close();
            else if (menu != null && menu.IsOpen) menu.Close();
            else if (lockedArea != null && lockedArea.IsOpen) lockedArea.Close();
            else if (buildingMenu != null && buildingMenu.IsOpen) buildingMenu.Close();
            else if (earnings != null && earnings.IsOpen) earnings.Close();
            else if (calendar != null && calendar.IsOpen) calendar.Back();
            else if (gameManager == null || gameManager.State.CurrentValue != GameState.Popup) AskQuit();
        }

        /// <summary>종료할지 묻는다 (메뉴 · 시작 화면의 [게임 종료], 뒤로가기).</summary>
        public void AskQuit() => dialog.Confirm("게임 종료", "정말로 게임을 종료할까요?\n<size=75%>진행 상황은 자동으로 저장됩니다.</size>", QuitGame);

        bool quitting;

        /// <summary>
        /// 확인창 [네] — 저장(서버 쓰기까지)을 기다린 뒤 앱을 끈다. 에디터에서는 Play를 멈춘다 (2026-12-08).
        /// 뒤끝 DB는 비동기라 OnApplicationQuit 저장은 서버에 닿기 전에 잘린다. 늦으면 3초 뒤 그냥 끈다 — 로컬 파일이 다음 실행 때 올라간다.
        /// </summary>
        async void QuitGame()
        {
            if (quitting) return; // 기다리는 중 또 누름
            quitting = true;
            if (save != null)
                await System.Threading.Tasks.Task.WhenAny(save.Save(), System.Threading.Tasks.Task.Delay(3000));
            if (this == null) return; // 기다리는 중 Play가 멈춤
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            if (gameManager != null) gameManager.OpenPopup(); // timeScale 0
            window.SetActive(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (dialog.IsOpen) dialog.Close();
            IsOpen = false;
            window.SetActive(false);
            if (gameManager != null) gameManager.ClosePopup();
        }
    }
}
