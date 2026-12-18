using System;
using APC.Core;
using DG.Tweening;
using R3;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 설정 창 (2026-12-07). ContractPopup과 같은 구조 — 이 오브젝트는 항상 켜 두고, 자식 화면 한 벌만 켜고 끈다.
    /// 화면은 가로(`Body`) · 세로(`BodyPortrait`) 두 벌을 씬에 따로 만들고, 화면 방향 플래그(<see cref="ScreenLayout"/>)에 맞는 한 벌만 켠다.
    /// 열기 = HUD 설정 버튼 또는 뒤로가기(모바일 Back = Escape), 닫기 = X · 게임 재개 · 뒤로가기. 열려 있는 동안 GameManager.OpenPopup으로 시간 정지.
    /// [게임 종료] = 화면마다 있는 확인창(QuitConfirm)을 띄우고, [종료]면 앱 종료(저장은 GameSave.OnApplicationQuit) · [취소] · 뒤로가기면 확인창만 닫는다.
    /// 두 화면의 프레임 · 그림자 · 계정 표시는 서로 맞춰 준다. 프레임 · 그림자는 여기서 디버그 메뉴와 같은 기능에 연결(FrameLimit · BlobShadow), 계정 연동은 아래 이벤트를 구독해서 처리한다.
    /// 만드는 메뉴: APC/UI/Build Settings Popup (Editor/SettingsPopupBuilder).
    /// </summary>
    public sealed class SettingsPopup : MonoBehaviour
    {
        [Inject] Core.GameSave save; // R2-5
        [Serializable]
        public sealed class View
        {
            public GameObject root;
            public Button closeButton;
            public FpsNotchSelector fps;
            public MorphToggle shadow;
            public SettingsAccountView account;
            public Button resumeButton;
            public Button quitButton;
            [Tooltip("게임 종료 확인창 (꺼 둠)")] public GameObject quitConfirm;
            public Button quitCancelButton;
            public Button quitConfirmButton;
        }

        [SerializeField, Tooltip("HUD 설정(톱니) 버튼")] Button openButton;
        [SerializeField, Tooltip("가로 화면 (Body)")] View landscape = new();
        [SerializeField, Tooltip("세로 화면 (BodyPortrait)")] View portrait = new();

        [Header("기능 연결 (두 화면 공통)")]
        [Tooltip("사용자가 프레임을 골랐을 때 (값 = FPS)")] public UnityEvent<int> onFpsChanged = new();
        [Tooltip("사용자가 그림자를 켜고 껐을 때")] public UnityEvent<bool> onShadowChanged = new();
        [Tooltip("Google 연동 버튼")] public UnityEvent onGoogleClicked = new();
        [Tooltip("확인창에서 [종료]를 눌러 앱을 끄기 직전")] public UnityEvent onQuitConfirmed = new();
        [Tooltip("창이 열릴 때 · 닫힐 때")] public UnityEvent<bool> onOpenChanged = new();


        public bool IsOpen { get; private set; }
        /// <summary>게임 종료 확인창이 떠 있는가.</summary>
        public bool IsQuitConfirmOpen { get; private set; }
        /// <summary>HUD 설정(톱니) 버튼 — 오브젝트 배치 화면이 숨긴다 (ObjectPlacer).</summary>
        public GameObject OpenButton => openButton != null ? openButton.gameObject : null;
        public View Landscape => landscape;
        public View Portrait => portrait;
        /// <summary>지금 화면 방향에 맞는 한 벌.</summary>
        public View Current => ScreenLayout.Portrait && portrait.root != null ? portrait : landscape;

        void Awake()
        {
            Hide(landscape);
            Hide(portrait);

            if (openButton != null) openButton.onClick.AddListener(Open);
            Wire(landscape, portrait);
            Wire(portrait, landscape);
            // 디버그 메뉴와 같은 기능 (2026-12-07 사용자): 프레임 = FrameLimit(PlayerPrefs 저장), 그림자 = BlobShadow 숨김 반대
            onFpsChanged.AddListener(APC.Debugging.FrameLimit.Set);
            onShadowChanged.AddListener(on => APC.Visuals.BlobShadow.SetHidden(!on));

            // 열린 채 화면을 돌리면 맞는 한 벌로 바꾼다
            ScreenLayout.IsPortrait.Subscribe(_ => { if (IsOpen) ShowView(); }).AddTo(this);
        }

        void OnDestroy()
        {
            if (IsOpen && GameManager.Instance != null) GameManager.Instance.ClosePopup();
            IsOpen = false;
        }

        // 모바일 뒤로가기 = Input System의 Escape 키 (에디터 · PC도 Esc)
        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
            if (IsQuitConfirmOpen) SetQuitConfirm(false); // 확인창 먼저 닫음 (= 취소)
            else if (IsOpen) Close();
            else if (CanOpen()) Open();
        }

        /// <summary>게임 종료 확인창을 띄우거나 닫는다 (두 화면 모두 맞춤).</summary>
        public void SetQuitConfirm(bool show)
        {
            if (show && !IsOpen) return;
            IsQuitConfirmOpen = show;
            ApplyQuitConfirm(landscape);
            ApplyQuitConfirm(portrait);
            var current = Current.quitConfirm;
            if (show && current != null) Pop(current.transform.Find("Dialog"));
        }

        void ApplyQuitConfirm(View view)
        {
            if (view.quitConfirm != null) view.quitConfirm.SetActive(IsQuitConfirmOpen);
        }

        // 확인창 등장: 살짝 작게 시작해 튀며 커짐 (시간 정지 중이라 unscaled)
        static void Pop(Transform dialog)
        {
            if (dialog == null) return;
            dialog.DOKill();
            dialog.localScale = Vector3.one * 0.85f;
            dialog.DOScale(1f, 0.22f).SetEase(Ease.OutBack, 2f).SetUpdate(true).SetLink(dialog.gameObject);
        }

        bool quitting;

        /// <summary>
        /// 확인창 [종료] — 저장(서버 쓰기까지)을 기다린 뒤 앱을 끈다. 에디터에서는 Play를 멈춘다 (2026-12-08).
        /// 뒤끝 DB는 비동기라 OnApplicationQuit 저장은 서버에 닿기 전에 잘린다. 늦으면 3초 뒤 그냥 끈다 — 로컬 파일이 다음 실행 때 올라간다.
        /// </summary>
        async void QuitGame()
        {
            if (quitting) return; // 기다리는 중 또 누름
            quitting = true;
            onQuitConfirmed.Invoke();
            if (save != null)
                await System.Threading.Tasks.Task.WhenAny(save.Save(), System.Threading.Tasks.Task.Delay(3000));
            if (this == null) return; // 기다리는 중 Play가 멈춤
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>다른 팝업이 열려 있으면 열지 않는다.</summary>
        static bool CanOpen()
        {
            var gm = GameManager.Instance;
            return gm == null || gm.State.CurrentValue != GameState.Popup;
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            if (GameManager.Instance != null) GameManager.Instance.OpenPopup(); // timeScale 0
            // 디버그 메뉴에서 바꿨을 수도 있어 열 때마다 지금 값을 보여 준다
            SetFps(Application.targetFrameRate);
            SetShadow(!APC.Visuals.BlobShadow.Hidden);
            ShowView();
            onOpenChanged.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            SetQuitConfirm(false);
            IsOpen = false;
            Hide(landscape);
            Hide(portrait);
            if (GameManager.Instance != null) GameManager.Instance.ClosePopup();
            onOpenChanged.Invoke(false);
        }

        void ShowView()
        {
            var show = Current;
            var hide = show == landscape ? portrait : landscape;
            Hide(hide);
            if (show.root != null) show.root.SetActive(true);
        }

        static void Hide(View view)
        {
            if (view.root != null) view.root.SetActive(false);
        }

        // 한 화면의 입력을 공통 이벤트로 넘기고, 다른 화면 표시를 맞춘다 (이벤트 없이)
        void Wire(View from, View other)
        {
            if (from.closeButton != null) from.closeButton.onClick.AddListener(Close);
            if (from.resumeButton != null) from.resumeButton.onClick.AddListener(Close);
            if (from.quitButton != null) from.quitButton.onClick.AddListener(() => SetQuitConfirm(true));
            if (from.quitCancelButton != null) from.quitCancelButton.onClick.AddListener(() => SetQuitConfirm(false));
            if (from.quitConfirmButton != null) from.quitConfirmButton.onClick.AddListener(QuitGame);
            if (from.account != null && from.account.GoogleButton != null)
                from.account.GoogleButton.onClick.AddListener(() => onGoogleClicked.Invoke());
            if (from.fps != null)
                from.fps.onFpsChanged.AddListener(fps =>
                {
                    if (other.fps != null) other.fps.SetFps(fps);
                    onFpsChanged.Invoke(fps);
                });
            if (from.shadow != null)
                from.shadow.onValueChanged.AddListener(on =>
                {
                    if (other.shadow != null) other.shadow.SetIsOn(on);
                    onShadowChanged.Invoke(on);
                });
        }

        /// <summary>저장된 값을 두 화면에 보여 준다 (이벤트 없음).</summary>
        public void SetFps(int fps)
        {
            if (landscape.fps != null) landscape.fps.SetFps(fps);
            if (portrait.fps != null) portrait.fps.SetFps(fps);
        }

        /// <summary>저장된 값을 두 화면에 보여 준다 (이벤트 없음).</summary>
        public void SetShadow(bool on)
        {
            if (landscape.shadow != null) landscape.shadow.SetIsOn(on);
            if (portrait.shadow != null) portrait.shadow.SetIsOn(on);
        }

        /// <summary>계정 연동 표시를 두 화면에 맞춘다.</summary>
        public void SetLinked(bool linked)
        {
            if (landscape.account != null) landscape.account.SetLinked(linked);
            if (portrait.account != null) portrait.account.SetLinked(linked);
        }
    }
}
