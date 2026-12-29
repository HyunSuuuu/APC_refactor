using System.Collections;
using APC.Cameras;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Visuals;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 시작 화면 (N8-1, GDD 12.1 구간 1 · 15.2): [로그인] → 다운로드 확인창 `네` → 화면을 누르면 시작. 로그인 · 다운로드는 모양만이라 바로 넘어간다.
    /// 뒤에는 진짜 땅을 멀리서 보여 주고, 시작하면 카메라가 플레이어에게 내려온다. 떠 있는 동안 HUD를 끄고 조작을 막는다 (시간은 흐른다 — 첫 알바 전이라 아무 일도 없다).
    /// 새 물류센터에만 있다. `CenterConfig.StartScreen`을 끄면 안 뜬다.
    /// </summary>
    public sealed class StartScreen : MonoBehaviour
    {
        const float FadeIn = 0.4f, FadeOut = 0.5f, Blink = 0.8f; // `임시`
        const float Back = 1.15f; // 땅이 꽉 차는 거리보다 물러나는 배율 — 제목 · 단추 자리 `임시`
        static readonly Color Cover = new Color32(0xF6, 0xE3, 0xC4, 255);

        [Inject] GameManager game;
        [Inject] GameDatabase database;
        [Inject] CameraRig rig;
        [Inject] SiteGrid grid;
        [Inject] CenterDialogs dialogs;

        Canvas[] huds;
        CanvasGroup group;
        UIShape cover;
        Button login, touch;
        TextMeshProUGUI hint;
        bool leaving;

        public static void Create(IObjectResolver resolver)
        {
            var hud = FindFirstObjectByType<LevelView>(FindObjectsInactive.Include);
            if (hud == null || !resolver.Resolve<GameDatabase>().Center.StartScreen) return;
            var screen = UiKit.Screen<StartScreen>(468); // 확인창(`DialogUI` 470) 아래
            resolver.Inject(screen);
            screen.huds = new[] { hud.GetComponentInParent<Canvas>(true).rootCanvas, resolver.Resolve<BossRoomView>().GetComponentInParent<Canvas>(true).rootCanvas }; // 옛 HUD · `HudTop`
            screen.Build();
        }

        IEnumerator Start()
        {
            game.OpenPopup(stopTime: false);
            foreach (var hud in huds) hud.enabled = false;
            Rect land;
            while (!grid.TryGetOpenRect(out land)) yield return null;
            for (var i = 0; i < 3; i++) yield return null; // 시작 세트가 놓이고 카메라가 자리 잡은 뒤 (FullMapStart)
            if (leaving) yield break;
            rig.Spotlight(new Vector3(land.center.x, 0f, land.center.y), rig.ZoomToFit(land) * Back, 0f);
            cover.DOFade(0f, FadeIn).SetUpdate(true).SetLink(gameObject);
        }

        /// <summary>[로그인] — 다운로드 확인창. `아니요`면 이 화면에 그대로 남는다.</summary>
        void Login() => dialogs.Ask("파일 다운로드", $"{database.Center.DownloadMegabytes}MB를 다운로드합니다.\n괜찮습니까?", WaitTouch);

        void WaitTouch()
        {
            login.gameObject.SetActive(false);
            touch.interactable = true;
            hint.gameObject.SetActive(true);
            hint.DOFade(0.35f, Blink).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(hint.gameObject);
        }

        /// <summary>게임으로 들어간다. 치트 · 자동 검사는 단추를 안 거치고 바로 부른다.</summary>
        public void Enter()
        {
            if (leaving) return;
            leaving = true;
            if (dialogs.IsOpen) dialogs.Answer(false);
            foreach (var hud in huds) hud.enabled = true;
            rig.EndSpotlight();
            game.ClosePopup(stopTime: false);
            group.blocksRaycasts = false;
            group.DOFade(0f, FadeOut).SetUpdate(true).SetLink(gameObject).OnComplete(() => Destroy(gameObject));
        }

        void Build()
        {
            group = gameObject.AddComponent<CanvasGroup>();
            cover = UiKit.Shape("Cover", transform, Cover, 0f);
            cover.raycastTarget = true; // 뒤의 단추 · 바닥 탭을 막는다
            UiKit.Fill(cover.rectTransform);
            touch = cover.gameObject.AddComponent<Button>();
            touch.transition = Selectable.Transition.None;
            touch.interactable = false;
            touch.onClick.AddListener(Enter);

            var title = UiKit.Text("Title", transform, 150f, UiKit.Cream); // 로고 그림이 오기 전까지 글자로 `임시`
            title.text = "<size=150%><color=#F2555A>앙</color><color=#FFC23C>팡</color></size>\n물류센터";
            title.lineSpacing = -30f;
            UiKit.Outline(title, 0.3f);
            UiKit.Put(title.rectTransform, new Vector2(0.5f, 0.76f), 0f, 0f, 1000f, 460f);

            var low = new Vector2(0.5f, 0.17f);
            login = UiKit.Button("Login", transform, UiKit.Green, 52f, out var label);
            label.text = "로그인";
            login.onClick.AddListener(Login);
            UiKit.Put((RectTransform)login.transform, low, 0f, 0f, 460f, 130f);

            hint = UiKit.Text("Hint", transform, 52f, UiKit.Cream);
            hint.text = "화면을 눌러 시작하세요";
            UiKit.Outline(hint, 0.2f);
            UiKit.Put(hint.rectTransform, low, 0f, 0f, 900f, 90f);
            hint.gameObject.SetActive(false);
        }
    }
}
