using APC.Contracts;
using APC.Core;
using APC.Site;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 사장실 기능 오브젝트 팝업 (GDD 4.2, 4.4, 5.1, 11.1, 11.3, 12.3). **M56-3 (2026-12-16)**: 사장실 한 방의 오브젝트 4개가 같이 쓰고 연 것에 따라 탭이 다르다 —
    /// 컴퓨터 = `스탯`, 센터 모형 탁자 = `설비 | 트럭 | 배치 | 벨트(Lv.3~)`, 주문 전화기 = `오브젝트 | 트럭(선물 받기 전)`, 인사 책상 = `공고 | 배치 | 목록`. 아래는 옛 기록 (Open(Desk), M30-2 2026-11-30):
    /// 인사 담당실 = `공고 | 배치 | 목록`(M50-13, 옛 `고용 | 명부`), 사무실 = `설비 | 트럭`(강화만), 사장실 = `스탯 | 배치 | 벨트 | 오브젝트`(사는 곳 = 사장실, M46-2 — 옛: 사무실이 구역 · 벨트 · 오브젝트 구매, `구역` 탭은 M55-1 삭제). 옛: A책상 `고용 | 배치 | 스탯` · B책상. 열려 있는 동안 게임이 멈춘다.
    /// 모양은 클립보드 (UI 샘플 ClipboardScene 방식, 2026-11-19): 나무 판 위 종이 더미, 오른쪽 인덱스 탭(선택 탭은 앞 종이 위로),
    /// 탭을 바꾸면 종이가 흔들리고(셔플) 새 페이지가 아래에서 떠오르며 제목이 튄다.
    /// 모형 탁자 `배치` 탭은 페이지가 없다 — 누르면 창을 닫고 오브젝트 배치 화면(ObjectPlacer)을 연다 (R6-4, 옛 칸 지도 ModulePanel 삭제).
    /// 고용 탭(HirePanel)은 오른쪽 아래 도장(Stamp)을 후보 카드에 찍어 고용한다 (고용해도 열린 채). 배치 탭(RosterPanel)은 알바 카드를 끌어 역할 변경 · 해고.
    /// 계약 탭은 계약 시스템 삭제로 없앴다 (2026-11-13, GDD 6.2). 열면 고용 탭.
    /// 이 오브젝트는 항상 켜 두고, 자식 body만 켜고 끈다.
    /// 화면은 가로(`Body`) · 세로(`BodyPortrait`) 두 벌(ContractPopupView)을 씬에 따로 만들고, 방향에 맞는 한 벌만 켠다 (ContractPopup.Portrait.cs, 2026-11-27).
    /// </summary>
    public sealed partial class ContractPopup : MonoBehaviour, IDeskScreen
    {
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.UI.ObjectPlacer objectPlacer; // R2-5
        [Inject] BeltPlacer beltPlacer; // R2-5
        [Inject] APC.Core.Registry<APC.Site.PlacedObject> placedObjects; // R6-4 — [배치] 탭 손짓
        [Inject] APC.Site.FullMap fullMap; // 성 맵(R15): 배치가 정해져 있어 탭이 적다
        [SerializeField, Tooltip("가로 화면 한 벌 (판 · 탭 · 페이지, 2026-11-27). 화면 참조는 모두 여기에")] ContractPopupView landscapeView;
        [SerializeField, Tooltip("세로 화면 한 벌 (모양은 씬에서 따로). 비우면 세로에서도 가로 화면을 그대로 쓴다")] ContractPopupView portraitView;
        [SerializeField, Min(0.5f), Tooltip("닫기(X) 버튼 배율 (씬 크기 × 이 값, 2026-11-26 1.5배 → 다시 × 1.25)")] float closeButtonScale = 1.875f;

        // 지금 쓰는 화면 한 벌. 아래 이름들은 예전 필드 이름 그대로 (세로 배치 코드가 같이 씀)
        ContractPopupView view;
        GameObject body => view.gameObject;
        CanvasGroup group => view.Group;
        RectTransform panel => view.Panel;
        Button closeButton => view.CloseButton;
        Button hireTab => view.HireTab;
        Button rosterTab => view.RosterTab;
        Button upgradeTab => view.UpgradeTab;
        Button placeTab => view.PlaceTab;
        Button facilityTab => view.FacilityTab;
        Button truckTab => view.TruckTab;
        Button beltTab => view.BeltTab;
        Button objectTab => view.ObjectTab;
        Button listTab => view.ListTab;
        Button restTab => view.RestTab;
        Button decorTab => view.DecorTab;
        GameObject objectPage => view.ObjectPage;
        GameObject hirePage => view.HirePage;
        GameObject rosterPage => view.RosterPage;
        GameObject upgradePage => view.UpgradePage;
        GameObject facilityPage => view.FacilityPage;
        GameObject truckPage => view.TruckPage;
        GameObject beltPage => view.BeltPage;
        Button beltInstallButton => view.BeltInstallButton;
        GameObject stampArea => view.StampArea;
        RectTransform paperFront => view.PaperFront;
        RectTransform paperBack1 => view.PaperBack1;
        RectTransform paperBack2 => view.PaperBack2;
        RectTransform tabsBehind => view.TabsBehind;
        RectTransform tabsFront => view.TabsFront;
        TMP_Text sheetTitle => view.SheetTitle;
        TMP_Text sheetDesc => view.SheetDesc;

        // 순서 = Tab
        static readonly string[] Titles = { "알바 공고", "알바 배치", "스탯 강화", "오브젝트 배치", "설비 강화", "트럭 강화", "벨트 설치", "물류 오브젝트 구매", "알바 목록", "쉼 오브젝트 구매", "꾸미기 구매" };

        Sequence transition;
        RectMask2D[] shuffleMasks; // 셔플 동안 끈 마스크 (명부 목록 등)
        Tween maskRestore;
        Button[] tabs;
        GameObject[] pages;
        Color[] tabColors; // 씬에 칠해 둔 탭 색 = 기준 색
        float[] tabY;      // 위부터 탭 자리 (처음 배치의 hire · roster · upgrade 자리)
        float tabX;
        int current = -1;
        UnityEngine.UI.Image placeHint; // [배치] 탭 손짓 (튜토리얼이 놓을 오브젝트가 아직 없을 때)

        public bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            TutorialTab = null;
        }

        void OnDestroy()
        {
        }

        void Awake()
        {
            if (portraitView != null)
            {
                view = portraitView;
                Wire();
                body.SetActive(false);
            }
            view = landscapeView;
            Wire();
            body.SetActive(false);
        }

        /// <summary>지금 화면(view) 한 벌의 버튼을 연결하고 탭 색 · 자리를 기억한다 (Awake에서 화면마다 한 번).</summary>
        void Wire()
        {
            foreach (var label in placeTab.GetComponentsInChildren<TMP_Text>(true)) label.text = "배치";
            if (view.ListTab == null) // 인사 담당실 3탭 (M50-13): 공고 · 배치 · 목록
            {
                view.ListTab = Core.Spawn.Instantiate(rosterTab, rosterTab.transform.parent);
                view.ListTab.name = "ListTab";
                foreach (var label in view.ListTab.GetComponentsInChildren<TMP_Text>(true)) label.text = "목록";
                foreach (var label in rosterTab.GetComponentsInChildren<TMP_Text>(true)) label.text = "배치";
                foreach (var label in hireTab.GetComponentsInChildren<TMP_Text>(true)) label.text = "공고";
            }
            if (view.RestTab == null) // 주문 전화기 4탭 (M56-3 보충, 사용자 2026-12-16): 트럭 · 물류 · 쉼 · 꾸미기
            {
                view.RestTab = CloneTab(objectTab, "RestTab", "쉼");
                view.DecorTab = CloneTab(objectTab, "DecorTab", "꾸미기");
                foreach (var label in objectTab.GetComponentsInChildren<TMP_Text>(true)) label.text = "물류";
            }
            SetViewArrays();
            closeButton.onClick.AddListener(Close);
            beltInstallButton.onClick.AddListener(() => CloseThen(() =>
            {
                if (beltPlacer != null) beltPlacer.Begin();
            }));
            view.TabColors = new Color[tabs.Length];
            for (var i = 0; i < tabs.Length; i++)
            {
                var index = (Tab)i;
                if (index == Tab.Place) tabs[i].onClick.AddListener(() => CloseThen(() => { if (objectPlacer != null) objectPlacer.Begin(); }));
                else tabs[i].onClick.AddListener(() => SelectTab(index, false));
                view.TabColors[i] = tabs[i].image.color;
            }
            var y0 = Rect(hireTab).anchoredPosition.y;
            var step = Rect(rosterTab).anchoredPosition.y - y0;
            view.TabY = new float[tabs.Length]; // 사장실 Lv.2 = 탭 6개 (스탯 · 구역 · 배치 · 벨트 · 오브젝트 · 트럭)
            for (var i = 0; i < view.TabY.Length; i++) view.TabY[i] = y0 + step * i;
            view.TabX = Rect(hireTab).anchoredPosition.x;
            Rect(closeButton).localScale *= closeButtonScale;
            SetViewArrays();
        }

        static void SetLabel(Button tab, string text)
        {
            foreach (var label in tab.GetComponentsInChildren<TMP_Text>(true)) label.text = text;
        }

        static Button CloneTab(Button source, string name, string text)
        {
            var tab = Core.Spawn.Instantiate(source, source.transform.parent);
            tab.name = name;
            SetLabel(tab, text);
            return tab;
        }

        void SetViewArrays()
        {
            tabs = new[] { hireTab, rosterTab, upgradeTab, placeTab, facilityTab, truckTab, beltTab, objectTab, listTab, restTab, decorTab };
            // `배치` = 페이지 없음(누르면 오브젝트 배치). 옛 칸 지도(ModulePanel)는 R6-4, 옛 `구역` 구매(ZoneShopPanel)는 M55-1에서 삭제
            pages = new[] { hirePage, rosterPage, upgradePage, null, facilityPage, truckPage, beltPage, objectPage, rosterPage, objectPage, objectPage }; // 쉼 · 꾸미기 = 오브젝트 페이지를 분류만 바꿔 (M56-3 보충) // 목록 = 배치 페이지를 목록 모양으로 (M50-13)
            tabColors = view.TabColors;
            tabY = view.TabY;
            tabX = view.TabX;
        }

        int lastScreenW, lastScreenH;

        // 열려 있는 동안 화면이 돌거나 해상도가 바뀌면 가로 · 세로 화면을 바꿔 켜거나(같은 책상 · 같은 탭) 탭 자리를 다시 잡는다.
        // LateUpdate = HUD CanvasScaler(OrientationCanvasScaler가 기준 해상도를 바꿈)가 Update에서 크기를 다시 잡은 뒤
        void LateUpdate()
        {
            UpdatePlaceHint();
            if (!IsOpen) return;
            if (portraitView != null && IsPortrait() != portrait)
            {
                lastScreenW = Screen.width;
                lastScreenH = Screen.height;
                var previous = view;
                SetView(IsPortrait());
                previous.gameObject.SetActive(false);
                ShowView(current);
                return;
            }
            if (Screen.width != lastScreenW || Screen.height != lastScreenH)
            {
                lastScreenW = Screen.width;
                lastScreenH = Screen.height;
                Canvas.ForceUpdateCanvases();
                PlaceTabs();
            }
        }

        /// <summary>튜토리얼이 놓을 오브젝트(ObjectPlacer.HintId)가 아직 없으면 [배치] 탭을 콕콕 (옛 칸 지도 페이지의 [오브젝트 배치] 손짓, 2026-12-14).</summary>
        void UpdatePlaceHint()
        {
            var show = IsOpen && ObjectPlacer.HintId != null && placeTab.gameObject.activeInHierarchy && Site.PlacedObjects.CountPlaced(placedObjects, ObjectPlacer.HintId) == 0;
            if (placeHint != null && show && placeHint.transform.parent != panel) placeHint.transform.SetParent(panel, false); // 가로 · 세로 화면을 바꾸면 따라감
            TapHint.Show(ref placeHint, panel, show ? Rect(placeTab) : null);
        }

        static RectTransform Rect(Component c) => (RectTransform)c.transform;

        /// <param name="desk">인사 책상 = `공고 | 배치 | 목록`, 모형 탁자 = `설비 | 트럭 | 배치 | 벨트`, 컴퓨터 = `스탯`, 전화기 = `트럭 | 물류 | 쉼 | 꾸미기` (ShowView).</param>
        public void Open(Desk desk) => Open(desk, desk switch { Desk.Office => Tab.Facility, Desk.Boss => Tab.Upgrade, Desk.Phone => Tab.Object, _ => Tab.Hire });

        /// <summary>
        /// 튜토리얼(M46-11) · 열림 안내(M48): 정해 두면 그 탭이 있는 컴퓨터는 그 탭으로 열리고 다른 탭을 못 누른다. 닫기(X)는 늘 된다 (2026-12-14 사용자 — 닫기 잠금 삭제, 갇히는 문제가 많았다).
        /// 그 탭이 없는 컴퓨터는 잠그지 않는다 (잘못 연 컴퓨터에 갇히지 않게). null = 보통.
        /// </summary>
        public static Tab? TutorialTab { get; private set; }

        /// <summary>튜토리얼 탭 잠금을 바꾼다. 열려 있으면 바로 그 탭으로.</summary>
        public void SetTutorialTab(Tab? tab)
        {
            TutorialTab = tab;
            if (!IsOpen) return;
            ApplyTutorialLock();
            if (tab is { } t && pages[(int)t] != null && System.Array.IndexOf(shownTabs, tabs[(int)t]) >= 0) SelectTab(t, false);
        }

        bool LockedHere() => TutorialTab is { } t && shownTabs != null && System.Array.IndexOf(shownTabs, tabs[(int)t]) >= 0;

        void ApplyTutorialLock()
        {
            var locked = LockedHere();
            foreach (var t in tabs) t.interactable = !locked || t == tabs[(int)TutorialTab];
        }

        void Open(Desk desk, Tab tab)
        {
            if (IsOpen) return;
            transition?.Complete(); // 닫는 연출 중이면 마저 닫음 — 그냥 Kill하면 ClosePopup이 빠져 게임이 멈춘 채로 남음
            IsOpen = true;
            SetView(IsPortrait());
            openDesk = desk;
            ShowView((int)tab);
            gameManager.OpenPopup(stopTime: false); // 컴퓨터 창은 시간이 흐른다 (2026-12-14 사용자, 옛: timeScale 0)

            transition?.Kill();
            group.alpha = 0f;
            panel.localScale = Vector3.one * 0.85f;
            transition = DOTween.Sequence()
                .Append(group.DOFade(1f, 0.15f))
                .Join(panel.DOScale(1f, 0.25f).SetEase(Ease.OutBack))
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        Desk openDesk;

        /// <summary>열려 있는 컴퓨터 (닫혀 있으면 마지막으로 연 것).</summary>
        public Desk OpenedDesk => openDesk;

        /// <summary>지금 화면을 켜고 연 책상의 탭만 놓은 뒤 tab 페이지를 바로 보인다 (열 때 · 열린 채 화면을 바꿀 때).</summary>
        void ShowView(int tab)
        {
            lastScreenW = Screen.width;
            lastScreenH = Screen.height;
            body.SetActive(true);
            group.alpha = 1f;
            panel.localScale = Vector3.one;
            var beltOpen = levelProgress.Level.CurrentValue >= database.Logistics.BeltUnlockLevel; // 벨트는 Lv.3부터 (M56-1, 옛 M45-4 Lv.2)
            if (fullMap != null && fullMap.Config.Castle) // 새 물류센터: 벨트 탭 없음, 인사는 알바 수 하나
            {
                shownTabs = openDesk switch { Desk.Office => new[] { placeTab, facilityTab, truckTab }, Desk.Boss => new[] { upgradeTab }, Desk.Phone => new[] { objectTab, restTab, decorTab, truckTab }, _ => new[] { rosterTab } };
                SetLabel(objectTab, "주요 건물"); // 사기 = 주요 건물 · 하위 건물 · 꾸미기 (N1-5, GDD 4.6). 트럭은 게이트마다 1대가 될 때(N2-1)까지만
                SetLabel(restTab, "하위 건물");
                if (openDesk == Desk.Hr)
                {
                    HeadcountPanel.Replace(rosterPage);
                    tab = (int)Tab.Roster;
                    SetLabel(rosterTab, "알바 수");
                }
            }
            else shownTabs = openDesk switch
            {
                Desk.Office => beltOpen ? new[] { facilityTab, truckTab, placeTab, beltTab } : new[] { facilityTab, truckTab, placeTab },
                Desk.Boss => new[] { upgradeTab },
                Desk.Phone => new[] { truckTab, objectTab, restTab, decorTab }, // 트럭 · 물류 · 쉼 · 꾸미기 (M56-3 보충, 사용자 2026-12-16). 트럭 강화는 모형 탁자 (M56-7)
                _ => new[] { hireTab, rosterTab, listTab },
            };
            foreach (var t in tabs) t.gameObject.SetActive(System.Array.IndexOf(shownTabs, t) >= 0);
            PlaceTabs();
            ApplyTutorialLock();
            if (LockedHere()) tab = (int)TutorialTab.Value; // 튜토리얼 · 열림 안내가 고른 탭으로 연다
            if (pages[tab] == null) tab = (int)Tab.Facility; // [배치]는 페이지가 없다 — 모형 탁자 첫 탭을 보이고 [배치]만 눌리게
            current = -1;
            SelectTab((Tab)tab, true);
        }

        public void Close() => CloseThen(null);

        /// <summary>닫고 나서 then.</summary>
        public void CloseThen(System.Action then)
        {
            if (!IsOpen) return;
            IsOpen = false;
            then?.Invoke();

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

        public enum Tab { Hire, Roster, Upgrade, Place, Facility, Truck, Belt, Object, List, Rest, Decor } // Object = 전화기 `물류`, Rest · Decor = 전화기 `쉼` · `꾸미기` (M56-3 보충)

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
                if (pages[i] != null) pages[i].SetActive(pages[i] == pages[index]); // 배치 · 목록은 같은 페이지 (M50-13)
                SetTabLook(i, i == index, instant);
            }
            if (pages[index].TryGetComponent<RosterPanel>(out var roster)) roster.SetListMode(tab == Tab.List);
            if (pages[index].TryGetComponent<ObjectShopPanel>(out var shop)) shop.SetCategory(tab == Tab.Rest ? ObjectShopPanel.Category.Rest : tab == Tab.Decor ? ObjectShopPanel.Category.Decor : ObjectShopPanel.Category.Logistics);
            stampArea.SetActive(tab == Tab.Hire);
            sheetTitle.text = index == (int)Tab.Truck && openDesk == Desk.Phone ? "트럭 · 지게차 주문" : index == (int)Tab.Object && fullMap.IsCenter() ? "주요 건물 구매" : index == (int)Tab.Rest && fullMap.IsCenter() ? "하위 건물 구매" : index == (int)Tab.Roster && shownTabs.Length == 1 ? "알바 수 조절" : Titles[index]; // 전화기 = 사기만 (M56-7 · 8)
            if (sheetDesc != null) sheetDesc.gameObject.SetActive(false);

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
        /// 선택 탭은 앞 종이 위로 나오고 커지며 밝아짐, 나머지는 종이 밑으로 7 들어가고 어두워짐.
        /// 가로 = 오른쪽 탭이 왼쪽(종이 쪽)으로, 세로 = 아래 탭이 위쪽(종이 쪽)으로 들어간다.
        /// </summary>
        void SetTabLook(int i, bool active, bool instant)
        {
            var rt = Rect(tabs[i]);
            rt.SetParent(active ? tabsFront : tabsBehind, true);
            var x = active ? tabX : tabX - 7f;
            var y = active ? portraitTabTuck : portraitTabTuck + 7f;
            var scale = active ? ActiveTabScale : 0.97f;
            var bright = active ? 1.03f : 0.84f;
            var color = new Color(tabColors[i].r * bright, tabColors[i].g * bright, tabColors[i].b * bright, 1f);
            var image = tabs[i].image;

            rt.DOKill();
            image.DOKill();
            if (instant)
            {
                rt.anchoredPosition = portrait ? new Vector2(0f, y) : new Vector2(x, rt.anchoredPosition.y);
                rt.localScale = Vector3.one * scale;
                image.color = color;
                return;
            }
            if (portrait) rt.DOAnchorPosY(y, 0.25f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true);
            else rt.DOAnchorPosX(x, 0.25f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true);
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
            if (stampArea != null && stampArea.activeInHierarchy) Shuffle((RectTransform)stampArea.transform, duration); // 가로 · 세로 모두 도장 패널도 앞 종이와 같이 흔들림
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

        readonly System.Collections.Generic.HashSet<GameObject> stencilShapes = new(); // 마스크 모양용으로 붙인 Image가 있는 오브젝트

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
