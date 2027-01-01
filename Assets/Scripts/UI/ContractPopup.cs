using System.Collections.Generic;
using APC.Core;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 사장실 클립보드 창: `알바 수`(알바 페이지 [인원수 조절]) 또는 `설비 | 트럭` 강화(플레이어 업그레이드 페이지 [설비 · 트럭]).
    /// 나무 판 위 종이 더미와 종이 아래 인덱스 탭 — 고른 탭은 앞 종이 위로 나오고, 탭을 바꾸면 종이가 흔들리고(셔플) 새 페이지가 아래에서 떠오르며 제목이 튄다.
    /// 이 오브젝트는 항상 켜 두고 자식 `body`만 켜고 끈다. 시간은 흐른다.
    /// </summary>
    public sealed class ContractPopup : MonoBehaviour
    {
        /// <summary>페이지. `Headcount`는 혼자, `Facility` · `Truck`은 같이 열린다.</summary>
        public enum Tab { Headcount, Facility, Truck }

        [Inject] GameManager gameManager;
        [SerializeField] GameObject body;
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform panel;
        [SerializeField] Button closeButton;

        [Header("탭 · 페이지 (순서 = Tab)")]
        [SerializeField] Button[] tabs;
        [SerializeField] GameObject[] pages;

        [Header("클립보드")]
        [SerializeField] RectTransform paperFront;
        [SerializeField] RectTransform paperBack1;
        [SerializeField] RectTransform paperBack2;
        [SerializeField, Tooltip("선택 안 된 탭이 들어가는 층 (앞 종이 아래)")] RectTransform tabsBehind;
        [SerializeField, Tooltip("선택된 탭이 들어가는 층 (앞 종이 위)")] RectTransform tabsFront;
        [SerializeField] TMP_Text sheetTitle;

        [Header("인덱스 탭 (임시, Play 중 바꾸면 바로 반영)")]
        [SerializeField, Min(40f), Tooltip("탭 길이 (화면 세로, 종이 밑으로 들어간 부분 포함)")] float tabLength = 130f;
        [SerializeField, Min(0f), Tooltip("탭 사이. 탭들이 합쳐서 종이 아래 너비를 채운다")] float tabGap = 12f;
        [SerializeField, Range(0.5f, 4f), Tooltip("9슬라이스 pixelsPerUnitMultiplier. 키우면 띠(가로 라인)가 윗변 쪽으로 올라가고 모서리가 작아진다")] float tabRound = 1.4f;
        [SerializeField, Min(0f), Tooltip("선택 탭 윗변이 종이 밑으로 들어간 길이 (안 고른 탭은 +7). 키우면 탭 전체가 올라간다")] float tabTuck = 28f;

        // 순서 = Tab
        static readonly string[] Titles = { "알바 배치", "설비 강화", "트럭 강화" };
        static readonly Vector2 Center = new(0.5f, 0.5f);

        Sequence transition;
        RectMask2D[] shuffleMasks; // 셔플 동안 끈 마스크 (선반 목록 등)
        Tween maskRestore;
        Color[] tabColors; // 씬에 칠해 둔 탭 색 = 기준 색
        int current = -1;
        int lastScreenW, lastScreenH;

        public bool IsOpen { get; private set; }

        void Awake()
        {
            closeButton.onClick.AddListener(Close);
            tabColors = new Color[tabs.Length];
            for (var i = 0; i < tabs.Length; i++)
            {
                var tab = (Tab)i;
                tabs[i].onClick.AddListener(() => SelectTab(tab, false));
                tabColors[i] = tabs[i].image.color;
            }
            body.SetActive(false);
        }

        // 열려 있는 동안 해상도가 바뀌면 탭 자리를 다시 잡는다.
        // LateUpdate = HUD CanvasScaler(OrientationCanvasScaler가 기준 해상도를 바꿈)가 Update에서 크기를 다시 잡은 뒤
        void LateUpdate()
        {
            if (!IsOpen || Screen.width == lastScreenW && Screen.height == lastScreenH) return;
            PlaceTabs();
        }

        // Play 중 인스펙터에서 탭 값을 바꾸면 열린 창에 바로 반영
        void OnValidate()
        {
            if (!Application.isPlaying || !IsOpen) return;
            PlaceTabs();
            for (var i = 0; i < tabs.Length; i++) SetTabLook(i, i == current, true);
        }

        static RectTransform Rect(Component c) => (RectTransform)c.transform;

        public void Open(Tab tab)
        {
            if (IsOpen) return;
            transition?.Complete(); // 닫는 연출 중이면 마저 닫음 — 그냥 Kill하면 ClosePopup이 빠져 게임이 멈춘 채로 남음
            IsOpen = true;
            body.SetActive(true);
            for (var i = 0; i < tabs.Length; i++) tabs[i].gameObject.SetActive((i == (int)Tab.Headcount) == (tab == Tab.Headcount));
            PlaceTabs();
            current = -1;
            SelectTab(tab, true);
            gameManager.OpenPopup(stopTime: false); // 시간이 흐른다 (2026-12-14 사용자, 옛: timeScale 0)

            transition?.Kill();
            group.alpha = 0f;
            panel.localScale = Vector3.one * 0.85f;
            transition = DOTween.Sequence()
                .Append(group.DOFade(1f, 0.15f))
                .Join(panel.DOScale(1f, 0.25f).SetEase(Ease.OutBack))
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            transition?.Kill();
            transition = DOTween.Sequence()
                .Append(group.DOFade(0f, 0.12f))
                .Join(panel.DOScale(0.9f, 0.12f))
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    body.SetActive(false);
                    gameManager.ClosePopup(stopTime: false);
                });
        }

        // 선택 탭 크기 = 펀치 시작 크기, 펀치 최대 크기 = 시작 × (1 + TabPunch)
        const float ActiveTabScale = 1.03f;
        const float TabPunch = 0.05f;

        void SelectTab(Tab tab, bool instant)
        {
            var index = (int)tab;
            if (index == current)
            {
                // 연타 시 펀치가 쌓여 커지지 않게: 이전 트윈 끝내고 시작 크기에서 다시 펀치
                var rt = Rect(tabs[index]);
                rt.DOKill(true);
                rt.localScale = Vector3.one * ActiveTabScale;
                rt.DOPunchScale(Vector3.one * ActiveTabScale * TabPunch, 0.25f, 8).SetUpdate(true);
                return;
            }
            current = index;

            for (var i = 0; i < tabs.Length; i++)
            {
                pages[i].SetActive(i == index);
                SetTabLook(i, i == index, instant);
            }
            sheetTitle.text = Titles[index];

            // 새 페이지: 아래 16에서 떠오르며 나타남
            var page = Rect(pages[index].transform);
            var fade = pages[index].TryGetComponent(out CanvasGroup g) ? g : pages[index].AddComponent<CanvasGroup>();
            page.DOKill();
            fade.DOKill();
            page.anchoredPosition = instant ? Vector2.zero : new Vector2(0f, -16f);
            fade.alpha = instant ? 1f : 0f;
            if (instant) return;
            fade.DOFade(1f, 0.22f).SetDelay(0.08f).SetUpdate(true);
            page.DOAnchorPos(Vector2.zero, 0.3f).SetDelay(0.08f).SetEase(Ease.OutCubic).SetUpdate(true);

            ShufflePaper(0.42f);
            sheetTitle.rectTransform.DOKill(true);
            sheetTitle.rectTransform.DOPunchAnchorPos(new Vector2(6f, 0f), 0.3f, 6).SetUpdate(true);
        }

        /// <summary>
        /// 보이는 탭을 종이 아래 가로 줄로 놓는다 — 탭 수로 종이 더미 폭을 나눠 채운다 (화면을 켠 뒤에 불러야 폭이 새 캔버스 크기다).
        /// 탭 그림은 옆으로 누운 인덱스라 -90° 돌린다: 띠 쪽 윗변이 종이 밑으로 들어가고 아래는 판 밖으로 나온다. 글자는 +90°로 바로 세운다.
        /// </summary>
        void PlaceTabs()
        {
            lastScreenW = Screen.width;
            lastScreenH = Screen.height;
            Canvas.ForceUpdateCanvases();
            var shown = System.Array.FindAll(tabs, t => t.gameObject.activeSelf);
            var thickness = ((RectTransform)paperFront.parent).rect.width / shown.Length - tabGap;
            for (var i = 0; i < shown.Length; i++)
            {
                var rt = Rect(shown[i]);
                rt.anchorMin = rt.anchorMax = new Vector2((i + 0.5f) / shown.Length, 0f);
                rt.pivot = new Vector2(0f, 0.5f); // 띠 쪽 = 세운 뒤 윗변 가운데
                rt.localRotation = Quaternion.Euler(0f, 0f, -90f);
                rt.sizeDelta = new Vector2(tabLength, thickness);
                var image = shown[i].image;
                image.type = Image.Type.Sliced; // 길게 늘려도 모서리 · 띠가 깨지지 않게 (Index 스프라이트 테두리)
                image.pixelsPerUnitMultiplier = tabRound;
                rt.anchoredPosition = new Vector2(0f, tabTuck);
                if (rt.Find("Label") is RectTransform label)
                {
                    label.anchorMin = label.anchorMax = Center;
                    label.pivot = Center;
                    label.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    label.anchoredPosition = new Vector2(tabTuck * 0.5f, 0f); // 탭 안쪽 x = 화면 아래: 종이 밑 부분을 피해 보이는 곳 가운데
                    label.sizeDelta = new Vector2(thickness - 20f, tabLength - tabTuck - 16f);
                    if (label.GetComponent<TMP_Text>() is { } text)
                    {
                        text.enableAutoSizing = true;
                        text.fontSizeMin = 22f;
                        text.fontSizeMax = 38f;
                    }
                }
            }
        }

        /// <summary>선택 탭은 앞 종이 위로 나오고 커지며 밝아짐, 나머지는 종이 밑으로 7 들어가고 어두워짐.</summary>
        void SetTabLook(int i, bool active, bool instant)
        {
            var rt = Rect(tabs[i]);
            rt.SetParent(active ? tabsFront : tabsBehind, true);
            var y = active ? tabTuck : tabTuck + 7f;
            var scale = active ? ActiveTabScale : 0.97f;
            var bright = active ? 1.03f : 0.84f;
            var color = new Color(tabColors[i].r * bright, tabColors[i].g * bright, tabColors[i].b * bright, 1f);
            var image = tabs[i].image;

            rt.DOKill();
            image.DOKill();
            if (instant)
            {
                rt.anchoredPosition = new Vector2(0f, y);
                rt.localScale = Vector3.one * scale;
                image.color = color;
                return;
            }
            rt.DOAnchorPosY(y, 0.25f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true);
            rt.DOScale(scale, 0.25f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true);
            image.DOColor(color, 0.2f).SetUpdate(true);
        }

        /// <summary>
        /// 앞 종이가 들렸다 흔들리며 내려앉고, 뒤 종이 두 장이 따라 흔들림.
        /// RectMask2D는 회전을 지원하지 않아 종이가 기운 동안 목록 가장자리가 잘리므로, 셔플 동안만 앞 종이 안의 마스크를 스텐실 Mask로 바꾼다 (2026-11-26).
        /// </summary>
        void ShufflePaper(float duration)
        {
            maskRestore?.Kill(); // 연달아 바꾸면 앞 셔플의 마스크부터 되살린다
            RestoreShuffleMasks();
            shuffleMasks = paperFront.GetComponentsInChildren<RectMask2D>(false);
            foreach (var mask in shuffleMasks) SwapToStencil(mask, true);
            maskRestore = DOVirtual.DelayedCall(duration, RestoreShuffleMasks).SetUpdate(true).SetLink(gameObject);

            Shuffle(paperFront, duration);
            paperBack1.DOKill(true);
            paperBack1.DOPunchRotation(new Vector3(0, 0, 0.9f), duration, 4).SetUpdate(true);
            paperBack2.DOKill(true);
            paperBack2.DOPunchRotation(new Vector3(0, 0, -1.1f), duration, 4).SetUpdate(true);
        }

        void RestoreShuffleMasks()
        {
            maskRestore = null;
            if (shuffleMasks == null) return;
            foreach (var mask in shuffleMasks)
            {
                if (mask != null) SwapToStencil(mask, false);
            }
            shuffleMasks = null;
        }

        /// <summary>
        /// 셔플 동안 RectMask2D(회전 미지원) 대신 스텐실 Mask(회전 지원)로 자른다 — 끄기만 하면 스크롤 영역 바깥 내용이 잠깐 보였다 (2026-11-26).
        /// 그래픽이 없는 마스크는 보이지 않는 Image(StencilShape)를 붙여 모양으로 쓴다 (셔플 때만 켬).
        /// </summary>
        void SwapToStencil(RectMask2D mask, bool on)
        {
            var go = mask.gameObject;
            if (!go.TryGetComponent(out Mask stencil))
            {
                if (!on) return;
                if (!go.TryGetComponent(out Graphic _))
                {
                    go.AddComponent<Image>(); // 모양용 (Mask가 그리지 않음)
                    stencilShapes.Add(go);
                }
                stencil = go.AddComponent<Mask>();
                stencil.showMaskGraphic = !stencilShapes.Contains(go); // 원래 있던 그래픽(도면 판 등)은 그대로 보임
            }
            if (stencilShapes.Contains(go)) go.GetComponent<Image>().enabled = on; // 붙인 모양은 셔플 때만
            stencil.enabled = on;
            mask.enabled = !on;
        }

        readonly HashSet<GameObject> stencilShapes = new(); // 마스크 모양용으로 붙인 Image가 있는 오브젝트

        /// <summary>들림(-1.2° · 위 8) → 흔들림(0.8° · 아래 3) → OutBack 착지. 원래 Y 기준.</summary>
        static void Shuffle(RectTransform target, float duration)
        {
            target.DOKill(true);
            var baseY = target.anchoredPosition.y;
            DOTween.Sequence().SetTarget(target).SetUpdate(true)
                .Append(target.DOLocalRotate(new Vector3(0, 0, -1.2f), duration * 0.3f).SetEase(Ease.OutQuad))
                .Join(target.DOAnchorPosY(baseY + 8f, duration * 0.3f).SetEase(Ease.OutQuad))
                .Append(target.DOLocalRotate(new Vector3(0, 0, 0.8f), duration * 0.35f).SetEase(Ease.InOutQuad))
                .Join(target.DOAnchorPosY(baseY - 3f, duration * 0.35f).SetEase(Ease.InOutQuad))
                .Append(target.DOLocalRotate(Vector3.zero, duration * 0.35f).SetEase(Ease.OutBack, 2f))
                .Join(target.DOAnchorPosY(baseY, duration * 0.35f).SetEase(Ease.OutBack, 2f));
        }
    }
}
