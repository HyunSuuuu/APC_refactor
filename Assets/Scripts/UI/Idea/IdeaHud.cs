using System;
using System.Text;
using APC.Core;
using APC.Data;
using APC.Staff;
using APC.Workshop;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 아이디어 화면 (IdeaProposal 6장): 왼쪽 탭 + 위 날씨 · 급한 주문 + 카드 · 수료증 팝업. 시연 부지(`IdeaDemo`)와 성 맵(`CastleIdea`)이 같이 쓴다 — [순서] · [시연 도구] 탭은 시연 부지에만.
    /// 순서(시연 할 일) · 장소(빈자리 · 라인 진단 · 작업대 늘리기) · 알바(성격 · 특성 · 옮기기) · 교육(교육자 2 · 교육생) · 시연 도구.
    /// 정식 화면이 아니라 기능을 보여 주기 위한 것 — 기존 명부 · 고용 화면은 그대로 둔다. 탭 내용은 `IdeaHud.Pages`, 팝업은 `IdeaHud.Popups`, 의뢰 · 방침 · 시상식은 `IdeaHud.Fun`.
    /// </summary>
    public sealed partial class IdeaHud : MonoBehaviour
    {
        [Inject] GameDatabase database;
        [Inject] Wallet wallet;
        [Inject] LevelProgress level;
        [Inject] Economy.PartService parts;
        [Inject] StaffService staff;
        [Inject] TraitService traits;
        [Inject] WorkshopService workshop;
        [Inject] MarketService market;
        [Inject] GrowthPerks perks;
        [Inject] GameManager game;
        [Inject] Cameras.CameraRig cameraRig;
        [Inject] Registry<StationWeb> webs;
        [Inject] Site.IObjectPlacing placing;
        [Inject] Characters.PlayerMover player;

        [SerializeField, Tooltip("장소 · 자리 규칙 (시연 부지 IdeaDemo · 성 맵 CastleIdea)")] IdeaStage demo;
        [SerializeField] TMP_FontAsset titleFont;
        [SerializeField] TMP_FontAsset bodyFont;

        enum Tab { None, Steps, Places, Staff, Training, Tools }

        const float PanelWidth = 640f;
        const float CheckInterval = 0.25f;

        Canvas canvas;
        CanvasScaler scaler;
        RectTransform root, panel, content, tabs, top, hold;
        ScrollRect scroll;
        TMP_Text title;
        readonly LiveTexts live = new();
        readonly StringBuilder signature = new();
        Tab open = Tab.None;
        string shown = "";
        string notice = "";
        float noticeUntil, nextCheck;

        void Start()
        {
            (IdeaUi.Title, IdeaUi.Body) = (titleFont, bodyFont);
            Build();
        }

        void Build()
        {
            var go = new GameObject("IdeaCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40; // 기존 HUD 위, 토스트 아래
            scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            root = (RectTransform)go.transform;

            tabs = IdeaUi.Rect("Tabs", root);
            (tabs.anchorMin, tabs.anchorMax, tabs.pivot) = (new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            tabs.anchoredPosition = new Vector2(16f, 20f);
            var column = tabs.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 10f;
            (column.childControlWidth, column.childControlHeight, column.childForceExpandWidth, column.childForceExpandHeight) = (true, true, false, false);
            tabs.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            tabs.gameObject.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            panel = IdeaUi.Rect("Panel", root);
            (panel.anchorMin, panel.anchorMax, panel.pivot) = (new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f));
            IdeaUi.Shape(panel, IdeaUi.Paper, 28f, IdeaUi.Line, 4f, blocks: true);
            title = IdeaUi.Text(panel, "", 36f, IdeaUi.Ink, bold: true);
            (title.rectTransform.anchorMin, title.rectTransform.anchorMax, title.rectTransform.pivot) = (new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            title.rectTransform.sizeDelta = new Vector2(-140f, 60f);
            title.rectTransform.anchoredPosition = new Vector2(-40f, -16f);
            var close = IdeaUi.Button(panel, "닫기", IdeaUi.Navy, () => Show(Tab.None), size: 22f);
            var closeRect = (RectTransform)close.transform;
            (closeRect.anchorMin, closeRect.anchorMax, closeRect.pivot) = (Vector2.one, Vector2.one, Vector2.one);
            closeRect.sizeDelta = new Vector2(92f, 52f);
            closeRect.anchoredPosition = new Vector2(-20f, -20f);

            var view = IdeaUi.Rect("View", panel);
            (view.anchorMin, view.anchorMax) = (Vector2.zero, Vector2.one);
            (view.offsetMin, view.offsetMax) = (new Vector2(18f, 18f), new Vector2(-18f, -86f));
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>(); // 빈 곳을 끌어도 넘어가게
            hit.color = Color.clear;
            content = IdeaUi.Stack(view, null, 0f, 12f);
            (content.anchorMin, content.anchorMax, content.pivot) = (new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f));
            (content.offsetMin, content.offsetMax) = (Vector2.zero, Vector2.zero);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll = view.gameObject.AddComponent<ScrollRect>();
            (scroll.content, scroll.viewport, scroll.horizontal, scroll.scrollSensitivity, scroll.movementType) = (content, view, false, 40f, ScrollRect.MovementType.Clamped);
            panel.gameObject.SetActive(false);

            top = IdeaUi.Rect("Top", root);
            (top.anchorMin, top.anchorMax, top.pivot) = (new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            var line = top.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.spacing = 12f;
            line.childAlignment = TextAnchor.UpperCenter;
            (line.childControlWidth, line.childControlHeight, line.childForceExpandWidth, line.childForceExpandHeight) = (true, true, false, false);
            var fit = top.gameObject.AddComponent<ContentSizeFitter>();
            (fit.horizontalFit, fit.verticalFit) = (ContentSizeFitter.FitMode.PreferredSize, ContentSizeFitter.FitMode.PreferredSize);

            hold = IdeaUi.Rect("Hold", root); // 빨간 알림(토스트)이 뜨는 자리보다 아래 — 겹치면 못 누른다
            (hold.anchorMin, hold.anchorMax, hold.pivot) = (new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            Arrange();
        }

        void Arrange()
        {
            var size = canvas.pixelRect.size; // 화면 방향은 캔버스 크기로 (회전 대응)
            var landscape = size.x >= size.y;
            scaler.referenceResolution = landscape ? new Vector2(1920f, 1080f) : new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = landscape ? 1f : 0f;
            (panel.offsetMin, panel.offsetMax) = landscape ? (new Vector2(150f, 40f), new Vector2(150f + PanelWidth, -150f)) : (new Vector2(150f, 420f), new Vector2(150f + PanelWidth + 100f, -330f));
            tabs.anchoredPosition = new Vector2(16f, tour != null ? 20f : -100f); // 성 맵은 왼쪽 위에 지도 버튼이 있다
            top.anchoredPosition = new Vector2(0f, landscape ? -150f : -300f);
            hold.anchoredPosition = new Vector2(0f, landscape ? -262f : -430f);
            ArrangeFun(landscape);
        }

        void Show(Tab tab)
        {
            open = open == tab ? Tab.None : tab;
            shown = "";
            panel.gameObject.SetActive(open != Tab.None);
            if (open == Tab.None) return;
            scroll.verticalNormalizedPosition = 1f;
            panel.DOKill(true);
            panel.DOPunchScale(Vector3.one * 0.015f, 0.2f, 4, 0.5f).SetUpdate(true).SetLink(panel.gameObject);
            nextCheck = 0f;
        }

        void Update()
        {
            if (root == null) return;
            tour = demo as IdeaDemo;
            Arrange();
            var visible = demo.Ready && !game.IsGameplayInputBlocked; // 컴퓨터 창을 열면 비킨다
            root.gameObject.SetActive(visible);
            if (!visible || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckInterval;
            if (tour != null) TickSteps();
            RefreshTabs();
            RefreshTop();
            RefreshHold();
            RefreshFun();
            RefreshPage();
            RefreshPopups();
            live.Refresh();
        }

        /// <summary>버튼 결과: null이면 됨, 아니면 까닭을 패널 위에 잠깐.</summary>
        void Tell(string problem)
        {
            notice = problem ?? "";
            noticeUntil = Time.unscaledTime + 3f;
            nextCheck = 0f;
            shown = "";
        }

        // ── 탭 ─────────────────────────────

        string tabsShown = "";
        IdeaDemo tour; // 시연 부지에서만 (순서 · 작업대 사기 · 시연 도구)

        void RefreshTabs()
        {
            var waiting = 0;
            foreach (var web in webs) waiting += web.Waiting;
            var key = $"{open}|{(tour != null ? StepsLeft : 0)}|{perks.Pending}|{traits.Certificates.Count}|{TotalFree}|{webs.Count}|{waiting}";
            if (key == tabsShown) return;
            tabsShown = key;
            IdeaUi.Clear(tabs);
            if (tour != null) TabButton(Tab.Steps, "순서", StepsLeft > 0 ? StepsLeft.ToString() : null, IdeaUi.Orange);
            TabButton(Tab.Places, "장소", TotalFree > 0 ? TotalFree.ToString() : null, IdeaUi.Teal);
            TabButton(Tab.Staff, "알바", null, IdeaUi.Teal);
            TabButton(Tab.Training, "교육", traits.Certificates.Count > 0 ? "!" : null, IdeaUi.Teal);
            var card = IdeaUi.Button(tabs, "성장\n카드", perks.Pending > 0 ? IdeaUi.Orange : IdeaUi.Grey, () => { if (perks.Pending > 0) OpenPerks(); }, 88f, 104f, 24f);
            if (perks.Pending > 0) Badge(card.transform, perks.Pending.ToString());
            if (webs.Count > 0)
            {
                var place = IdeaUi.Button(tabs, "작업대\n배치", waiting > 0 ? IdeaUi.Orange : IdeaUi.Navy, () => placing.OpenWorkshop(NearestWeb()), 88f, 104f, 24f);
                if (waiting > 0) Badge(place.transform, waiting.ToString());
            }
            if (tour != null) TabButton(Tab.Tools, "시연\n도구", null, IdeaUi.Navy);
        }

        /// <summary>[작업대 배치]가 여는 작업장: 플레이어에게 가까운 쪽 (다른 쪽은 [장소] 카드의 버튼으로).</summary>
        StationWeb NearestWeb()
        {
            StationWeb best = null;
            var least = float.MaxValue;
            foreach (var web in webs)
            {
                var far = (web.transform.position - player.transform.position).sqrMagnitude;
                if (far < least) (best, least) = (web, far);
            }
            return best;
        }

        void TabButton(Tab tab, string text, string badge, Color color)
        {
            var button = IdeaUi.Button(tabs, text, open == tab ? IdeaUi.Ink : color, () => Show(tab), 88f, 104f, 26f);
            if (badge != null) Badge(button.transform, badge);
        }

        static void Badge(Transform parent, string text)
        {
            var rect = IdeaUi.Rect("Badge", parent);
            (rect.anchorMin, rect.anchorMax, rect.sizeDelta, rect.anchoredPosition) = (Vector2.one, Vector2.one, new Vector2(38f, 38f), new Vector2(-6f, -6f));
            rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            IdeaUi.Shape(rect, IdeaUi.Red, 19f, Color.white, 3f);
            IdeaUi.Stretch(IdeaUi.Text(rect, text, 20f, Color.white, TextAlignmentOptions.Center, true).rectTransform);
        }

        // ── 위쪽: 날씨 · 급한 주문 ─────────────────────────────

        string topShown = "";
        TMP_Text rushText;

        void RefreshTop()
        {
            var key = $"{market.Weather?.displayName}|{market.RushItem?.DisplayName}|{FunTopKey}";
            if (key != topShown)
            {
                topShown = key;
                IdeaUi.Clear(top);
                rushText = null;
                if (market.Weather != null)
                {
                    var text = market.Weather.bonus > 0f && market.Weather.favored.Length > 0 ? $"{market.Weather.displayName} · {market.Weather.favored[0].DisplayName} +{market.Weather.bonus * 100f:0}%" : market.Weather.displayName;
                    IdeaUi.Chip(top, text, market.Weather.color, Color.white, 26f);
                }
                FunTop();
                if (market.RushItem != null)
                {
                    var chip = IdeaUi.Chip(top, "", IdeaUi.Orange, Color.white, 26f);
                    rushText = chip.GetComponentInChildren<TMP_Text>();
                    chip.DOPunchScale(Vector3.one * 0.15f, 0.4f, 5, 0.6f).SetUpdate(true).SetLink(chip.gameObject);
                }
            }
            if (rushText != null && market.RushItem != null) rushText.text = $"급한 주문  {market.RushItem.DisplayName} {market.RushLoaded}/{market.RushCount}  ·  {market.RushRemaining:0}초  ·  +₩{market.RushReward}";
        }

        // ── 도망 직전 붙잡기 ─────────────────────────────

        StaffWorker holding;
        TMP_Text holdText;

        void RefreshHold()
        {
            if (holding != traits.Leaving)
            {
                holding = traits.Leaving;
                IdeaUi.Clear(hold);
                holdText = null;
                if (holding != null)
                {
                    var button = IdeaUi.Button(hold, " ", IdeaUi.Red, () => traits.TryHold(), 84f, 460f, 32f);
                    var rect = (RectTransform)button.transform;
                    (rect.anchorMin, rect.anchorMax, rect.pivot, rect.anchoredPosition, rect.sizeDelta) = (new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(460f, 84f));
                    holdText = button.GetComponentInChildren<TMP_Text>();
                }
            }
            if (holdText != null) holdText.text = $"{holding.DisplayName} 붙잡기  ₩{traits.Config.HoldPrice}  ·  {Mathf.Max(0f, holding.Stress.RunawayRemaining):0}초";
        }

        // ── 패널 내용 ─────────────────────────────

        void RefreshPage()
        {
            if (open == Tab.None) return;
            if (notice.Length > 0 && Time.unscaledTime > noticeUntil) notice = "";
            signature.Clear().Append(open).Append('|').Append(notice).Append('|');
            Sign(signature);
            var key = signature.ToString();
            if (key == shown) return;
            shown = key;
            live.Clear();
            IdeaUi.Clear(content);
            if (notice.Length > 0)
            {
                var box = IdeaUi.Stack(content, IdeaUi.Red, 14f);
                IdeaUi.Text(box, notice, 26f, Color.white, TextAlignmentOptions.Center, true);
            }
            title.text = open switch
            {
                Tab.Steps => "시연 순서",
                Tab.Places => "장소",
                Tab.Staff => "알바 · 성격 · 특성",
                Tab.Training => "교육장",
                _ => "시연 도구",
            };
            Action page = open switch
            {
                Tab.Steps => StepsPage,
                Tab.Places => PlacesPage,
                Tab.Staff => StaffPage,
                Tab.Training => TrainingPage,
                _ => ToolsPage,
            };
            page();
        }
    }
}
