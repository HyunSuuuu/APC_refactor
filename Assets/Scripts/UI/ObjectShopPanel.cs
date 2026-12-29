using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Site;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 주문 전화기 `물류 · 쉼 · 꾸미기` 탭 = 오브젝트 구매 페이지 (M31-4, GDD 4.3 2026-11-30).
    /// 리퀴드 알약 토글([기능 ↔ 꾸미기]) + 상단 빠른 필터 칩 + 구역별 섹션(컬러 점 · 구역명 · 개수 · 구분선 + 카드 격자).
    /// 잠긴 카드는 해금 레벨, 최대 개수 · 돈 부족이면 [구매] 막힘. 사면 보관함(`GameManager.Objects`)에만 — 놓기는 HUD [배치].
    /// 필수 오브젝트(방 컴퓨터 · 확장 저금통)는 안 보임. 테두리(`Frame`)는 상점이라 늘 흰색 (강화 색은 보관함 카드, M31-5).
    /// </summary>
    public sealed class ObjectShopPanel : MonoBehaviour
    {
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Site.ObjectInventory objectInventory; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.UI.ObjectPlacer objectPlacer; // R2-5
        [Inject] APC.UI.ContractPopup contractPopup; // R2-5
        [Inject] APC.Site.CenterShop shop; // 새 물류센터에만 — 탭 · 묶음 · 잠긴 까닭 (N1-5)
        [Inject] Rail.IRailDrawing drawing; // 전체 맵에만 — 기찻길 카드 (N7-1)
        [Inject] CenterDialogs dialogs; // 새 물류센터에만 — 구매 확인 · 완료창
        [Header("레이아웃 · 참조")]
        [SerializeField, Tooltip("카드 원본 (꺼진 채)")] RectTransform cardTemplate;
        [SerializeField, Tooltip("[기능 | 꾸미기] 리퀴드 알약 토글")] PlacementModeToggle kindToggle;
        [SerializeField, Tooltip("빠른 필터 칩 줄")] RectTransform filterBar;
        [SerializeField, Tooltip("섹션들이 들어갈 스크롤 Content")] RectTransform contentRoot;
        [SerializeField, Tooltip("한 줄 열 수 (가로 3, 세로 2)")] int columns = 3;
        [SerializeField, Tooltip("카드 크기 (px)")] Vector2 cardSize = new(430f, 340f);
        [SerializeField, Tooltip("카드 간격 (px)")] Vector2 cardSpacing = new(24f, 20f);
        [SerializeField, Tooltip("잠긴 카드 아이콘 색")] Color lockedTint = new(0.55f, 0.55f, 0.55f, 1f);

        [SerializeField, HideInInspector] Button functionTab;
        [SerializeField, HideInInspector] Button decorTab;

        static readonly Color FadedIcon = new(1f, 1f, 1f, 0.4f); // 그림 바탕이 카드 색이라 어둡게 칠하면 네모로 보인다
        static readonly Color[] GroupColors = { new(0.85f, 0.58f, 0.24f), new(0.76f, 0.50f, 0.24f), new(0.26f, 0.60f, 0.49f), new(0.84f, 0.44f, 0.37f), new(0.36f, 0.47f, 0.74f), new(0.56f, 0.44f, 0.75f) }; // 새 물류센터 묶음 점
        static readonly Color HeaderText = new(0.23f, 0.15f, 0.07f);
        static readonly Color CountBg = new(0.937f, 0.886f, 0.784f);
        static readonly Color CountLine = new(0.839f, 0.769f, 0.647f);
        static readonly Color CountText = new(0.47f, 0.208f, 0.059f);
        static readonly Color DividerColor = new(0.839f, 0.769f, 0.647f, 0.85f);
        static readonly Color ChipOnBg = new(0.33f, 0.216f, 0.114f);
        static readonly Color ChipOnLine = new(0.23f, 0.15f, 0.07f);
        static readonly Color ChipOnText = new(1f, 0.98f, 0.93f);
        static readonly Color ChipOffBg = new(0.953f, 0.922f, 0.859f);
        static readonly Color ChipOffLine = new(0.80f, 0.718f, 0.573f);
        static readonly Color ChipOffText = new(0.43f, 0.31f, 0.20f);

        struct CardEntry
        {
            public ObjectDefinition Definition;
            public RectTransform Card;
            public TMP_Text OwnedText;
            public Image IconImage;
            public Button BuyButton;
            public TMP_Text BuyLabel;
        }

        sealed class ZoneGroup
        {
            public string Title;
            public Color Color;
            public int Order;
            public readonly List<ObjectDefinition> Items = new();
        }

        readonly List<CardEntry> entries = new();
        readonly List<GameObject> spawnedSections = new();
        readonly List<GameObject> spawnedChips = new();
        readonly List<ZoneGroup> groups = new();

        ObjectKind kind = ObjectKind.Function;

        /// <summary>주문 전화기 탭 (M56-3 보충, 사용자 2026-12-16): 물류 = 기능 중 쉼 아닌 것, 쉼 = 놓는 구역이 쉼(Rest)인 기능, 꾸미기 = 꾸미기. 새 물류센터는 물류 = 주요 건물, 쉼 = 하위 건물 (N1-5).</summary>
        public enum Category { Logistics, Rest, Decor }

        Category category = Category.Logistics;

        /// <summary>탭이 고른 분류로 바꾼다 (ContractPopup.SelectTab — 세 탭이 이 페이지를 같이 씀).</summary>
        public void SetCategory(Category value)
        {
            EnsureInit();
            if (category == value && kind == KindOf(value)) return;
            category = value;
            kind = KindOf(value);
            zoneFilter = null;
            if (isActiveAndEnabled) Rebuild(true);
        }

        static ObjectKind KindOf(Category c) => c == Category.Decor ? ObjectKind.Decor : ObjectKind.Function;

        static bool IsRest(ObjectDefinition d) => d.zones != ObjectZone.All && (d.zones & ObjectZone.Rest) != 0;
        string zoneFilter; // null = 전체
        Sprite pillSprite;
        TMP_FontAsset uiFont;
        bool initialized;

        void Awake() => EnsureInit();

        void Start()
        {
            var gm = gameManager;
            wallet.Cash.Subscribe(_ => Refresh()).AddTo(this);
            levelProgress.Level.Subscribe(_ => Refresh()).AddTo(this);
            objectInventory?.Changed.Subscribe(_ => Refresh()).AddTo(this);
        }

        // 첫 튜토리얼 자리가 바뀌면 (전화기가 열린 채 다음 단계) 카드를 다시 — 놓을 물건만 · 무료 (M56-12)
        string builtHintId;
        Rect? builtHintRect;

        void Update()
        {
            if (builtHintId == ObjectPlacer.HintId && builtHintRect == ObjectPlacer.HintRect) return;
            Rebuild(false);
        }

        void OnEnable()
        {
            EnsureInit();
            if (kindToggle != null) kindToggle.SelectLeft(kind == ObjectKind.Function, true);
            Rebuild(true);
        }

        void EnsureInit()
        {
            if (initialized) return;
            initialized = true;

            if (functionTab != null) functionTab.gameObject.SetActive(false);
            if (decorTab != null) decorTab.gameObject.SetActive(false);

            if (contentRoot == null && cardTemplate != null)
                contentRoot = cardTemplate.parent as RectTransform;
            if (contentRoot == null)
                contentRoot = transform.Find("Scroll/Viewport/Content") as RectTransform;

            if (cardTemplate != null)
            {
                cardTemplate.gameObject.SetActive(false);
                if (cardTemplate.parent == contentRoot && contentRoot != null && contentRoot.parent != null)
                    cardTemplate.SetParent(contentRoot.parent, false);

                var buyImg = cardTemplate.Find("Buy")?.GetComponent<Image>();
                if (buyImg != null) pillSprite = buyImg.sprite;
                var nameTxt = cardTemplate.Find("Name")?.GetComponent<TMP_Text>();
                if (nameTxt != null) uiFont = nameTxt.font;
            }

            EnsureContentLayout();
            EnsureFilterBarLayout();

            if (kindToggle != null) kindToggle.gameObject.SetActive(false); // 기능 · 꾸미기는 전화기 탭으로 (M56-3 보충)
            if (kindToggle != null)
            {
                kindToggle.SetLabels("기능", "꾸미기");
                kindToggle.SelectLeft(kind == ObjectKind.Function, true);
                kindToggle.OnSelectionChanged += isLeft => SelectKind(isLeft ? ObjectKind.Function : ObjectKind.Decor);
            }
        }

        void EnsureContentLayout()
        {
            if (contentRoot == null) return;
            if (contentRoot.TryGetComponent<GridLayoutGroup>(out var oldGrid))
            {
                oldGrid.enabled = false;
                Destroy(oldGrid);
            }
            var vlg = contentRoot.GetComponent<VerticalLayoutGroup>();
            if (vlg == null) vlg = contentRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.spacing = 22f;
            vlg.padding = new RectOffset(20, 20, 10, 24);
            vlg.childAlignment = TextAnchor.UpperLeft;

            var fitter = contentRoot.GetComponent<ContentSizeFitter>();
            if (fitter == null) fitter = contentRoot.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        void EnsureFilterBarLayout()
        {
            if (filterBar == null) return;
            if (shop != null) MakeFilterScroll(); // 묶음이 많아 종이 밖으로 나간다
            var hlg = filterBar.GetComponent<HorizontalLayoutGroup>();
            if (hlg == null) hlg = filterBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = true;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.spacing = 10f;
            hlg.padding = new RectOffset(0, 0, 0, 0);
            hlg.childAlignment = TextAnchor.MiddleLeft;
        }

        /// <summary>필터 줄을 옆으로 미는 줄로: 원래 자리는 창이 되고 칩은 그 안의 줄에.</summary>
        void MakeFilterScroll()
        {
            var window = filterBar;
            if (window.TryGetComponent<HorizontalLayoutGroup>(out var old)) DestroyImmediate(old); // 창에 남으면 줄의 폭을 다시 정한다
            filterBar = (RectTransform)new GameObject("Chips", typeof(RectTransform)).transform;
            filterBar.SetParent(window, false);
            filterBar.anchorMin = Vector2.zero;
            filterBar.anchorMax = new Vector2(0f, 1f);
            filterBar.pivot = new Vector2(0f, 0.5f);
            filterBar.sizeDelta = Vector2.zero;
            filterBar.anchoredPosition = Vector2.zero;
            filterBar.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            window.gameObject.AddComponent<RectMask2D>();
            var scroll = window.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = window;
            scroll.content = filterBar;
            scroll.vertical = false;
        }

        void SelectKind(ObjectKind value)
        {
            if (kind == value) return;
            kind = value;
            zoneFilter = null;
            Rebuild(true);
        }

        void SelectFilter(string filterTitle)
        {
            if (zoneFilter == filterTitle) return;
            zoneFilter = filterTitle;
            Rebuild(true);
        }

        void Rebuild(bool resetScroll)
        {
            builtHintId = ObjectPlacer.HintId;
            builtHintRect = ObjectPlacer.HintRect;
            ClearSpawned();
            if (cardTemplate != null) cardTemplate.gameObject.SetActive(false);

            var catalog = gameManager != null ? database.Objects : null;
            if (catalog == null || contentRoot == null || cardTemplate == null) return;

            BuildGroups(catalog.Objects);

            if (zoneFilter != null && FindGroup(zoneFilter) == null)
                zoneFilter = null;

            BuildFilterChips();

            var cols = Mathf.Max(1, columns);
            for (var g = 0; g < groups.Count; g++)
            {
                var group = groups[g];
                if (zoneFilter != null && group.Title != zoneFilter) continue;
                CreateSectionHeader(group);
                CreateSectionGrid(group, cols);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRoot);
            if (resetScroll) contentRoot.anchoredPosition = Vector2.zero;
            Refresh();
        }

        void ClearSpawned()
        {
            for (var i = 0; i < spawnedSections.Count; i++)
            {
                var go = spawnedSections[i];
                if (go == null) continue;
                go.SetActive(false);
                go.transform.SetParent(null, false);
                Destroy(go);
            }
            spawnedSections.Clear();
            entries.Clear();

            for (var i = 0; i < spawnedChips.Count; i++)
            {
                var go = spawnedChips[i];
                if (go == null) continue;
                go.SetActive(false);
                go.transform.SetParent(null, false);
                Destroy(go);
            }
            spawnedChips.Clear();
        }

        void BuildGroups(IReadOnlyList<ObjectDefinition> catalogObjects)
        {
            groups.Clear();
            for (var i = 0; i < catalogObjects.Count; i++)
            {
                var definition = catalogObjects[i];
                if (definition.kind != kind || definition.required || definition.id == UpgradePanel.ForkliftId) continue; // 지게차는 전화기 [트럭] 탭 (M56-8)
                if (kind == ObjectKind.Function && (shop != null ? !shop.IsMain(definition.id) : IsRest(definition)) != (category == Category.Rest)) continue; // 물류 · 쉼 탭 나눔
                if (ObjectPlacer.HintRect != null && ObjectPlacer.HintId != null && definition.id != ObjectPlacer.HintId) continue; // 첫 튜토리얼: 놓을 물건만 (M56-12)
                var (title, order) = shop != null ? shop.GroupOf(definition.id) : (ZoneText(definition.zones), ZoneSortOrder(definition.zones));
                var group = FindGroup(title);
                if (group == null)
                {
                    group = new ZoneGroup { Title = title, Order = order, Color = shop != null ? GroupColors[order % GroupColors.Length] : ZoneColor(definition.zones) };
                    groups.Add(group);
                }
                group.Items.Add(definition);
            }

            groups.Sort((a, b) =>
            {
                return a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Title, b.Title);
            });

            for (var i = 0; i < groups.Count; i++)
            {
                groups[i].Items.Sort((a, b) => LevelOf(a) != LevelOf(b) ? LevelOf(a).CompareTo(LevelOf(b)) : a.price.CompareTo(b.price));
            }
        }

        int LevelOf(ObjectDefinition definition) => shop != null ? shop.LevelOf(definition.id) : definition.unlockLevel;

        ZoneGroup FindGroup(string title)
        {
            for (var i = 0; i < groups.Count; i++)
            {
                if (groups[i].Title == title) return groups[i];
            }
            return null;
        }

        void BuildFilterChips()
        {
            if (filterBar == null) return;
            CreateChip("전체", null, zoneFilter == null, default);
            for (var i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                CreateChip(g.Title, g.Title, zoneFilter == g.Title, g.Color);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(filterBar);
        }

        void CreateChip(string labelText, string filterValue, bool active, Color dotColor)
        {
            var go = new GameObject(filterValue == null ? "Chip_All" : "Chip_" + filterValue, typeof(RectTransform));
            go.transform.SetParent(filterBar, false);
            spawnedChips.Add(go);

            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(100f, 44f);

            var bg = go.AddComponent<Image>();
            bg.sprite = pillSprite;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 0.22f;
            bg.color = active ? ChipOnBg : ChipOffBg;

            var outline = go.AddComponent<Outline>();
            outline.useGraphicAlpha = false;
            outline.effectColor = active ? ChipOnLine : ChipOffLine;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            var captured = filterValue;
            btn.onClick.AddListener(() =>
            {
                rt.DOKill(true);
                rt.DOPunchScale(Vector3.one * 0.08f, 0.2f, 6, 0.5f).SetUpdate(true).SetLink(go);
                SelectFilter(captured);
            });

            var hasDot = filterValue != null;
            var leftPad = hasDot ? 34f : 18f;
            var rightPad = 18f;

            if (hasDot)
            {
                var dotGo = new GameObject("Dot", typeof(RectTransform));
                dotGo.transform.SetParent(rt, false);
                var dotRt = (RectTransform)dotGo.transform;
                dotRt.anchorMin = dotRt.anchorMax = dotRt.pivot = new Vector2(0f, 0.5f);
                dotRt.anchoredPosition = new Vector2(14f, 0f);
                dotRt.sizeDelta = new Vector2(12f, 12f);
                var dotImg = dotGo.AddComponent<Image>();
                dotImg.sprite = pillSprite;
                dotImg.type = Image.Type.Sliced;
                dotImg.pixelsPerUnitMultiplier = 0.1f;
                dotImg.color = dotColor;
                dotImg.raycastTarget = false;
            }

            var txtGo = new GameObject("Label", typeof(RectTransform));
            txtGo.transform.SetParent(rt, false);
            var txtRt = (RectTransform)txtGo.transform;
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(leftPad, 2f);
            txtRt.offsetMax = new Vector2(-rightPad, -2f);

            var tmp = txtGo.AddComponent<TextMeshProUGUI>();
            tmp.font = uiFont;
            tmp.fontStyle = FontStyles.Bold;
            tmp.fontSize = 22f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 16f;
            tmp.fontSizeMax = 22f;
            tmp.color = active ? ChipOnText : ChipOffText;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            tmp.text = labelText;

            var prefW = Mathf.Ceil(tmp.GetPreferredValues(labelText, 400f, 40f).x) + leftPad + rightPad + 4f;
            var le = go.AddComponent<LayoutElement>();
            le.minWidth = prefW;
            le.preferredWidth = prefW;
            le.minHeight = 44f;
            le.preferredHeight = 44f;
        }

        void CreateSectionHeader(ZoneGroup group)
        {
            var headerGo = new GameObject("Header_" + group.Title, typeof(RectTransform));
            headerGo.transform.SetParent(contentRoot, false);
            spawnedSections.Add(headerGo);

            var le = headerGo.AddComponent<LayoutElement>();
            le.minHeight = 44f;
            le.preferredHeight = 44f;

            var hlg = headerGo.AddComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = true;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.spacing = 12f;
            hlg.padding = new RectOffset(4, 4, 2, 2);
            hlg.childAlignment = TextAnchor.MiddleLeft;

            // 1. 컬러 점
            var dotGo = new GameObject("Dot", typeof(RectTransform));
            dotGo.transform.SetParent(headerGo.transform, false);
            var dotImg = dotGo.AddComponent<Image>();
            dotImg.sprite = pillSprite;
            dotImg.type = Image.Type.Sliced;
            dotImg.pixelsPerUnitMultiplier = 0.1f;
            dotImg.color = group.Color;
            dotImg.raycastTarget = false;
            var dotRt = (RectTransform)dotGo.transform;
            dotRt.sizeDelta = new Vector2(18f, 18f);
            var dotLe = dotGo.AddComponent<LayoutElement>();
            dotLe.minWidth = 18f;
            dotLe.preferredWidth = 18f;
            dotLe.minHeight = 18f;
            dotLe.preferredHeight = 18f;

            // 2. 분류명
            var titleGo = new GameObject("Title", typeof(RectTransform));
            titleGo.transform.SetParent(headerGo.transform, false);
            var titleTmp = titleGo.AddComponent<TextMeshProUGUI>();
            titleTmp.font = uiFont;
            titleTmp.fontStyle = FontStyles.Bold;
            titleTmp.fontSize = 28f;
            titleTmp.color = HeaderText;
            titleTmp.alignment = TextAlignmentOptions.MidlineLeft;
            titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
            titleTmp.raycastTarget = false;
            titleTmp.text = group.Title;
            var titleW = Mathf.Ceil(titleTmp.GetPreferredValues(group.Title, 600f, 40f).x) + 4f;
            var titleRt = (RectTransform)titleGo.transform;
            titleRt.sizeDelta = new Vector2(titleW, 38f);
            var titleLe = titleGo.AddComponent<LayoutElement>();
            titleLe.minWidth = titleW;
            titleLe.preferredWidth = titleW;

            // 3. 개수 배지
            var countGo = new GameObject("CountPill", typeof(RectTransform));
            countGo.transform.SetParent(headerGo.transform, false);
            var countBg = countGo.AddComponent<Image>();
            countBg.sprite = pillSprite;
            countBg.type = Image.Type.Sliced;
            countBg.pixelsPerUnitMultiplier = 0.25f;
            countBg.color = CountBg;
            countBg.raycastTarget = false;
            var countOutline = countGo.AddComponent<Outline>();
            countOutline.useGraphicAlpha = false;
            countOutline.effectColor = CountLine;
            countOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var countLabelGo = new GameObject("Label", typeof(RectTransform));
            countLabelGo.transform.SetParent(countGo.transform, false);
            var countLabelRt = (RectTransform)countLabelGo.transform;
            countLabelRt.anchorMin = Vector2.zero;
            countLabelRt.anchorMax = Vector2.one;
            countLabelRt.offsetMin = new Vector2(10f, 2f);
            countLabelRt.offsetMax = new Vector2(-10f, -2f);
            var countTmp = countLabelGo.AddComponent<TextMeshProUGUI>();
            countTmp.font = uiFont;
            countTmp.fontStyle = FontStyles.Bold;
            countTmp.fontSize = 20f;
            countTmp.color = CountText;
            countTmp.alignment = TextAlignmentOptions.Center;
            countTmp.textWrappingMode = TextWrappingModes.NoWrap;
            countTmp.raycastTarget = false;
            var countStr = $"{group.Items.Count}개";
            countTmp.text = countStr;
            var countW = Mathf.Ceil(countTmp.GetPreferredValues(countStr, 200f, 32f).x) + 24f;
            var countRt = (RectTransform)countGo.transform;
            countRt.sizeDelta = new Vector2(countW, 32f);
            var countLe = countGo.AddComponent<LayoutElement>();
            countLe.minWidth = countW;
            countLe.preferredWidth = countW;

            // 4. 구분선
            var lineGo = new GameObject("Divider", typeof(RectTransform));
            lineGo.transform.SetParent(headerGo.transform, false);
            var lineImg = lineGo.AddComponent<Image>();
            lineImg.color = DividerColor;
            lineImg.raycastTarget = false;
            var lineRt = (RectTransform)lineGo.transform;
            lineRt.sizeDelta = new Vector2(100f, 2f);
            var lineLe = lineGo.AddComponent<LayoutElement>();
            lineLe.minWidth = 24f;
            lineLe.flexibleWidth = 1f;
        }

        void CreateSectionGrid(ZoneGroup group, int cols)
        {
            var gridGo = new GameObject("Grid_" + group.Title, typeof(RectTransform));
            gridGo.transform.SetParent(contentRoot, false);
            spawnedSections.Add(gridGo);

            var grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = cardSize;
            grid.spacing = cardSpacing;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = cols;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.padding = new RectOffset(0, 0, 0, 6);

            var rows = Mathf.CeilToInt((float)group.Items.Count / cols);
            var gridH = rows * cardSize.y + Mathf.Max(0, rows - 1) * cardSpacing.y + 6f;
            var le = gridGo.AddComponent<LayoutElement>();
            le.minHeight = gridH;
            le.preferredHeight = gridH;

            for (var i = 0; i < group.Items.Count; i++)
            {
                var definition = group.Items[i];
                var card = Core.Spawn.Instantiate(cardTemplate, gridGo.transform);
                card.gameObject.SetActive(true);
                card.name = definition.id;

                var id = definition.id;
                var buyBtn = card.Find("Buy").GetComponent<Button>();
                buyBtn.onClick.AddListener(() => Buy(id));

                var nameTxt = card.Find("Name").GetComponent<TMP_Text>();
                nameTxt.text = definition.displayName;
                ConfigureAutoSize(nameTxt, 18f, 30f, true);

                var infoTxt = card.Find("Info").GetComponent<TMP_Text>();
                infoTxt.text = $"{definition.body.x:0.#}×{definition.body.y:0.#}m · {group.Title}"; // 몸체 크기 (M32-3)
                ConfigureAutoSize(infoTxt, 15f, 22f, true);

                var ownedTxt = card.Find("Owned").GetComponent<TMP_Text>();
                ConfigureAutoSize(ownedTxt, 15f, 22f, true);

                var buyLabel = buyBtn.GetComponentInChildren<TMP_Text>(true);
                if (buyLabel != null) ConfigureAutoSize(buyLabel, 18f, 34f, true);

                var icon = card.Find("Icon").GetComponent<Image>();
                icon.sprite = definition.icon;
                icon.enabled = definition.icon != null;
                card.Find("Frame").GetComponent<Image>().color = Color.white; // 상점 = 강화 전 흰 테두리

                entries.Add(new CardEntry
                {
                    Definition = definition,
                    Card = card,
                    OwnedText = ownedTxt,
                    IconImage = icon,
                    BuyButton = buyBtn,
                    BuyLabel = buyLabel,
                });
            }
        }

        static void ConfigureAutoSize(TMP_Text text, float min, float max, bool noWrap)
        {
            if (text == null) return;
            text.enableAutoSizing = true;
            text.fontSizeMin = min;
            text.fontSizeMax = max;
            if (noWrap) text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Truncate;
        }

        /// <summary>첫 튜토리얼 (M56-12, 사용자 2026-12-16 '튜토리얼만 바로 놓기'): 보관함에 든 무료 시작 세트를 카드로 바로 놓는다.</summary>
        bool TutorialPlace(string id, ObjectInventory inventory)
            => ObjectPlacer.HintRect != null && ObjectPlacer.HintId == id && inventory.Count(id, 1) > 0 && objectPlacer != null;

        void Buy(string id)
        {
            if (shop != null)
            {
                AskBuy(id);
                return;
            }
            var inventory = objectInventory;
            if (inventory != null && TutorialPlace(id, inventory))
            {
                contractPopup.CloseThen(() => objectPlacer.BeginWith(id, () => contractPopup.Open(Contracts.Desk.Phone))); // 놓고 닫으면 전화기로
                return;
            }
            if (inventory == null || !inventory.Buy(id)) return;
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].Definition.id != id) continue;
                var card = entries[i].Card;
                card.DOKill(true);
                card.DOPunchScale(Vector3.one * 0.08f, 0.3f, 6, 0.5f).SetUpdate(true).SetLink(gameObject);
                break;
            }
        }

        /// <summary>새 물류센터: 확인창 → 산 뒤 완료창 (GDD 11.3).</summary>
        void AskBuy(string id)
        {
            if (objectInventory.CanBuy(id) != ObjectInventory.BuyBlock.None) return;
            if (id == CenterLayoutTable.Rail)
            {
                contractPopup.CloseThen(drawing.Begin); // 값은 그린 길이만큼 저장할 때
                return;
            }
            var definition = database.Objects.Get(id);
            var name = definition.displayName;
            dialogs.Ask("구매", $"{Korean.Object(name)} ₩{objectInventory.PriceOf(definition):N0}에 살까요?", () =>
            {
                if (objectInventory.Buy(id)) dialogs.Show("구매 완료", $"{Korean.Object(name)} {(id == CenterMap.TrainCar ? "샀어요.\n기찻길을 바로 달려요." : "보관함에 넣었어요.\n센터 모형 탁자의 배치에서 놓으세요.")}", definition.icon);
            });
        }

        string OwnedText(ObjectDefinition definition, bool locked)
        {
            if (locked) return shop != null ? shop.LockOf(definition.id, objectInventory.Owned) : $"Lv.{definition.unlockLevel}에 열림";
            if (shop != null && definition.id == CenterLayoutTable.Rail) return "그린 길이만큼 내요";
            var owned = objectInventory.OwnedForLimit(definition);
            var max = objectInventory.MaxOf(definition);
            return max == int.MaxValue ? $"가진 개수 {owned}" : $"가진 개수 {owned}/{max}";
        }

        void Refresh()
        {
            var inventory = gameManager != null ? objectInventory : null;
            if (inventory == null) return;
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                var definition = entry.Definition;
                var block = inventory.CanBuy(definition.id);
                if (TutorialPlace(definition.id, inventory)) block = ObjectInventory.BuyBlock.None;
                var locked = block == ObjectInventory.BuyBlock.Locked;
                entry.OwnedText.text = OwnedText(definition, locked);
                entry.IconImage.color = !locked ? Color.white : shop != null ? FadedIcon : lockedTint;
                entry.BuyButton.interactable = block == ObjectInventory.BuyBlock.None;
                if (entry.BuyLabel != null)
                {
                    entry.BuyLabel.text = block switch
                    {
                        ObjectInventory.BuyBlock.Locked => "잠김",
                        ObjectInventory.BuyBlock.Max => "최대",
                        _ when TutorialPlace(definition.id, inventory) => "무료",
                        _ when shop != null && definition.id == CenterLayoutTable.Rail => $"₩{definition.price:N0}/m",
                        _ => $"₩{inventory.PriceOf(definition):N0}", // 살수록 오름 (M56-4)
                    };
                }
            }
        }

        static int ZoneSortOrder(ObjectZone zones)
        {
            if (zones == ObjectZone.Storage) return 0;
            if (zones == ObjectZone.Scan) return 1;
            if (zones == ObjectZone.Rest) return 2;
            if (zones == ObjectZone.Inbound) return 3;
            if (zones == ObjectZone.Outbound) return 4;
            if (zones == ObjectZone.Office) return 5;
            if (zones == ObjectZone.Forklift) return 6;
            if (zones == ObjectZone.Empty) return 7;
            if (zones == ObjectZone.All) return 8;
            return 9;
        }

        static Color ZoneColor(ObjectZone zones)
        {
            if (zones == ObjectZone.All) return new(0.43f, 0.58f, 0.38f);
            if ((zones & ObjectZone.Storage) != 0) return new(0.76f, 0.50f, 0.24f);
            if ((zones & ObjectZone.Scan) != 0) return new(0.26f, 0.60f, 0.49f);
            if ((zones & ObjectZone.Rest) != 0) return new(0.84f, 0.44f, 0.37f);
            if ((zones & ObjectZone.Office) != 0) return new(0.36f, 0.47f, 0.74f);
            if ((zones & ObjectZone.Inbound) != 0) return new(0.85f, 0.58f, 0.24f);
            if ((zones & ObjectZone.Outbound) != 0) return new(0.42f, 0.52f, 0.76f);
            if ((zones & ObjectZone.Forklift) != 0) return new(0.56f, 0.44f, 0.75f);
            return new(0.62f, 0.55f, 0.46f);
        }

        static string ZoneText(ObjectZone zones)
        {
            if (zones == ObjectZone.All) return "어디든";
            var names = new List<string>(2);
            if ((zones & ObjectZone.Inbound) != 0) names.Add("하차");
            if ((zones & ObjectZone.Outbound) != 0) names.Add("상차");
            if ((zones & ObjectZone.Scan) != 0) names.Add("분류");
            if ((zones & ObjectZone.Storage) != 0) names.Add("보관");
            if ((zones & ObjectZone.Office) != 0) names.Add("사무실");
            if ((zones & ObjectZone.Rest) != 0) names.Add("휴게실");
            if ((zones & ObjectZone.Forklift) != 0) names.Add("지게차");
            if ((zones & ObjectZone.Empty) != 0) names.Add("빈 칸");
            return string.Join(" · ", names) + " 구역";
        }
    }
}
