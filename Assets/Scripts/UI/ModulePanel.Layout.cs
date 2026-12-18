using System.Collections.Generic;
using APC.Site;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 모듈 탭 화면 구성 (UI 시안 module_placement_ui_mobile.html, 2026-11-26). 가로 · 세로 같은 부품, 배치만 다르다 —
    /// 판정은 책상 팝업의 화면 방향 플래그(ContractPopup.portrait)를 받아 쓴다 (<see cref="Layout"/>).
    /// 부품: 범례 줄(색 = 칸 종류 | 보이는 열) · 도면 패널(6 × 4 좌우 스크롤, 열 번호 · 격자 · 가장자리 그늘 · 화살표) · 위치 바 ·
    /// 벨트 철거 경고 배너(있을 때만) · 설명 카드(고른 칸 배지 · 이름 · 태그 · 안내 | [회전] [취소]) · [되돌리기] [배치 적용] (2 : 3).
    /// 세로 = 위에서부터 한 줄로 쌓음 (시안 그대로). 가로 = 왼쪽 범례 · 도면 · 위치 바 | 오른쪽 설명 카드(세로로 긴) · 경고 · 버튼.
    /// [회전]은 돌릴 수 있는 칸을 골랐을 때만 [취소] 옆에 뜬다. UI는 Build에서 코드로 만든다. 크기 = 시안 px × 약 2.4, 값은 모두 `임시`.
    /// </summary>
    public sealed partial class ModulePanel
    {
        [Header("배치 (임시, 가로 · 세로 공통)")]
        [SerializeField, Min(0f), Tooltip("페이지 내용 바깥 여백에 더하는 안여백 (좌우 · 위 · 아래)")] float contentInset = 28f;
        [SerializeField, Min(0f), Tooltip("도면 패널 안쪽 여백")] float boardPadding = 22f;
        [SerializeField, Min(0f), Tooltip("칸 사이")] float cellGap = 14f;
        [SerializeField, Min(0.5f), Tooltip("칸 가로 ÷ 세로 (1 = 정사각형)")] float cellAspect = 1f;
        [SerializeField, Tooltip("칸 높이 최소 · 최대")] Vector2 cellHeightRange = new(90f, 220f);
        [SerializeField, Range(0.2f, 0.45f), Tooltip("가로 배치: 오른쪽 칸(설명 카드 · 버튼) 너비 비율 (최소 폭 기준)")] float landscapeSideRatio = 0.32f;
        [SerializeField, Min(0f), Tooltip("끄는 동안 이 거리 안이 도면 가장자리면 자동 스크롤")] float autoScrollEdge = 110f;
        [SerializeField, Min(0f), Tooltip("가장자리 자동 스크롤 속도 (px/초)")] float autoScrollSpeed = 1100f;

        [Header("보관함")]
        [SerializeField, Tooltip("보관함 셀 중앙정렬 (꺼지면 왼쪽 위 정렬)")] bool invCenterAlign = true;
        [SerializeField, Min(1), Tooltip("가로 배치 보관함 열 수")] int invLandscapeColumns = 2;
        [SerializeField, Min(0f), Tooltip("보관함 셀 간격 (0이면 칸 간격 cellGap 사용)")] float invCellGap;
        [SerializeField, Min(0f), Tooltip("보관함 셀 크기 직접 지정 (0이면 뷰포트 크기에 자동 맞춤)")] float invCellSizeOverride;

        // 시안 색
        static readonly Color PaperColor = new(0.984f, 0.965f, 0.922f);   // #fbf6eb
        static readonly Color TitleColor = new(0.23f, 0.15f, 0.07f);      // #3b2513
        static readonly Color SoftText = new(0.48f, 0.36f, 0.24f);        // #7a5b3e
        static readonly Color LegendText = new(0.43f, 0.31f, 0.2f);       // #6e4e32
        static readonly Color HeaderText = new(0.54f, 0.43f, 0.30f);      // #8a6d4d
        static readonly Color BoardColor = new(0.937f, 0.898f, 0.82f);    // #efe5d1
        static readonly Color BoardLine = new(0.796f, 0.714f, 0.58f);     // #cbb694
        static readonly Color InvFill = new(0.953f, 0.922f, 0.859f);      // #f3ebdb
        static readonly Color BoxBodyColor = new(0.76f, 0.54f, 0.31f);
        static readonly Color BoxLidColor = new(0.87f, 0.67f, 0.43f);
        static readonly Color BoxTapeColor = new(0.97f, 0.91f, 0.72f);
        static readonly Color BoxLineColor = new(0.47f, 0.31f, 0.16f);
        static readonly Color GridLine = new(0.545f, 0.396f, 0.27f, 0.10f);
        static readonly Color Shade = new(0.243f, 0.153f, 0.082f, 0.24f); // 가장자리 그늘
        static readonly Color ArrowFill = new(0.165f, 0.106f, 0.07f, 0.75f);
        static readonly Color Amber100 = new(0.996f, 0.953f, 0.78f);      // #fef3c7
        static readonly Color Amber400 = new(0.984f, 0.749f, 0.141f);     // #fbbf24
        static readonly Color Amber800 = new(0.573f, 0.251f, 0.055f);     // #92400e
        static readonly Color Amber900 = new(0.47f, 0.208f, 0.059f);      // #78350f
        static readonly Color Amber950 = new(0.271f, 0.102f, 0.012f);     // #451a03
        static readonly Color TrackFill = new(0.894f, 0.835f, 0.725f);    // #e4d5b9
        static readonly Color TrackLine = new(0.8f, 0.718f, 0.573f);      // #ccb792
        static readonly Color ThumbFill = new(0.62f, 0.447f, 0.278f);     // #9e7247
        static readonly Color CardFill = new(1f, 0.992f, 0.98f);          // #fffdfa
        static readonly Color CardLine = new(0.839f, 0.769f, 0.647f);     // #d6c4a5
        static readonly Color BadgeIdle = new(0.937f, 0.886f, 0.784f);    // #efe2c8
        static readonly Color ResetFill = new(0.929f, 0.882f, 0.796f);    // #ede1cb
        static readonly Color ResetText = new(0.33f, 0.216f, 0.114f);     // #54371d
        static readonly Color ResetLine = new(0.78f, 0.69f, 0.537f);      // #c7b089
        static readonly Color ApplyFill = new(0.31f, 0.616f, 0.451f);     // #4f9d73
        static readonly Color ApplyLine = new(0.157f, 0.38f, 0.259f);     // #286142
        static readonly Color CancelFill = new(0.961f, 0.961f, 0.957f);   // stone-100
        static readonly Color CancelText = new(0.341f, 0.325f, 0.306f);   // stone-600
        static readonly Color ToastFill = new(0.165f, 0.102f, 0.063f, 0.95f); // #2a1a10

        const float LegendHeight = 34f, ToolbarHeight = 44f, ToolbarGap = 10f, SectionGap = 16f, MapGap = 10f, IndicatorHeight = 44f; // 위치 바 = 끄는 터치 높이
        const float WarnHeight = 72f, CardHeight = 220f, BarHeight = 68f;
        const float PortraitBarDrop = 18f; // 세로: 버튼 줄을 아래 여백 쪽으로 이만큼 내려 카드 자리를 늘림 (탭 피하는 선은 그대로 넘지 않음)
        const float HeaderClearance = 24f; // 종이 머리 구분선 ↔ 범례
        const float CardPad = 24f, BadgeSize = 86f, CardButton = 110f;
        const float InvPad = 18f, InvPadTop = 14f, InvPadBottom = 14f, InvHeaderHeight = 32f, InvHeaderGap = 10f, InvRingMargin = 8f;
        const float InvScrollBtnHeight = 36f, InvScrollBtnWidth = 44f, InvScrollBtnGap = 4f;
        const float ColGap = 22f, MinLandscapeSideWidth = 360f;
        const float ZoomMin = 0.6f, ZoomMax = 2.0f;

        [Header("하이어라키 참조 — 시트 UI")]
        [SerializeField] GameObject sheetUi;
        [SerializeField] RectTransform board, content, indicator, thumb, warning, card, tagPill, toastBack;
        [SerializeField] RectTransform inventoryPanel, invHeader, invViewport, invContent, invCountPill;
        [SerializeField] ScrollRect scroll, invScroll;
        [SerializeField] Image gridPattern, fadeLeft, fadeRight, cardBadge;
        [SerializeField] Button scrollLeft, scrollRight, scrollUp, scrollDown, invScrollPrev, invScrollNext, cancelButton, cardRotate, cardReturn;
        [SerializeField] TMP_Text warningLabel, refundLabel, badgeLabel, cardTitle, cardTag, cardDesc;
        [SerializeField] TMP_Text invTitle, invCount, invEmpty, invScrollPrevLabel, invScrollNextLabel;
        readonly List<(TMP_Text text, float size)> designFonts = new(); // 세로 팝업이 작은 글씨를 키워도(ContractPopup) 시안 크기로
        RectTransform layoutHeader;
        float layoutBottom, layoutSide;
        bool hasLayout, warningShown;
        float toastMaxWidth = 600f;
        float zoomScale = 1f;
        float prevPinchDist;
        bool pinching;
        Vector2 invCellSize, invViewportSize;
        Vector2? dragPoint;
        Tween toastTween;

        /// <summary>끄는 칸의 화면 좌표 (ModuleCell). null = 끌기 끝. 도면 가장자리면 Update가 자동 스크롤.</summary>
        public void SetDragPoint(Vector2? point) => dragPoint = point;

        void Update()
        {
            if (board == null || !board.gameObject.activeInHierarchy) return;

            UpdateZoomInput();

            if (dragPoint is not { } point) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(board, point, null, out var local)) return; // Screen Space Overlay
            var area = board.rect;
            var dirX = local.x < area.xMin + autoScrollEdge ? -1f : local.x > area.xMax - autoScrollEdge ? 1f : 0f;
            var dirY = local.y < area.yMin + autoScrollEdge ? -1f : local.y > area.yMax - autoScrollEdge ? 1f : 0f;
            var rangeX = content.rect.width - area.width;
            var rangeY = content.rect.height - area.height;
            if (dirX != 0f && rangeX > 1f)
                scroll.horizontalNormalizedPosition = Mathf.Clamp01(scroll.horizontalNormalizedPosition + dirX * autoScrollSpeed * Time.unscaledDeltaTime / rangeX);
            if (dirY != 0f && rangeY > 1f)
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + dirY * autoScrollSpeed * Time.unscaledDeltaTime / rangeY);
        }

        void UpdateZoomInput()
        {
            // 모바일: 두 손가락 핀치 줌
            var ts = Touchscreen.current;
            if (ts != null)
            {
                var count = 0;
                Vector2 p0 = default, p1 = default;
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed) continue;
                    if (count == 0) p0 = t.position.ReadValue();
                    else if (count == 1) p1 = t.position.ReadValue();
                    count++;
                    if (count >= 2) break;
                }
                if (count >= 2 && (RectTransformUtility.RectangleContainsScreenPoint(board, p0, null) || RectTransformUtility.RectangleContainsScreenPoint(board, p1, null)))
                {
                    var dist = Vector2.Distance(p0, p1);
                    if (!pinching)
                    {
                        pinching = true;
                        prevPinchDist = dist;
                        if (scroll != null) { scroll.StopMovement(); scroll.enabled = false; }
                    }
                    else if (prevPinchDist > 1f && dist > 1f)
                    {
                        SetZoom(zoomScale * (dist / prevPinchDist));
                        prevPinchDist = dist;
                    }
                    return;
                }
            }
            if (pinching)
            {
                pinching = false;
                prevPinchDist = 0f;
                if (scroll != null) scroll.enabled = true;
            }

            // PC: 마우스 휠 줌
            var mouse = Mouse.current;
            if (mouse != null && RectTransformUtility.RectangleContainsScreenPoint(board, mouse.position.ReadValue(), null))
            {
                var scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f) SetZoom(zoomScale + Mathf.Sign(scrollY) * 0.1f);
            }
        }

        void ScrollToStart()
        {
            if (scroll != null) scroll.horizontalNormalizedPosition = 0f; // 왼쪽(사무실 · 하차)부터
            if (invScroll != null)
            {
                DOTween.Kill(invScroll);
                invScroll.StopMovement();
                invScroll.horizontalNormalizedPosition = 0f;
                invScroll.verticalNormalizedPosition = 1f;
            }
            UpdateInvScrollButtons();
        }

        /// <summary>
        /// 화면 방향에 맞춰 배치한다 (ContractPopup이 열 때 · 방향이 바뀔 때). portrait = 팝업의 방향 플래그.
        /// headerLine = 종이 머리 구분선 (그 아래부터 씀), bottom · side = 페이지 아래 · 좌우 여백 (세로 아래는 종이 밑으로 들어간 탭을 피한 값). 여기에 contentInset을 더한다.
        /// </summary>
        /// <summary>
        /// 하이어라키에 배치된 도면(Board) · 보관함(InvViewport) 크기를 읽어 그리드 · 셀 · 상태만 갱신한다.
        /// </summary>
        public void Layout(bool portrait, RectTransform headerLine, float bottom, float side)
        {
            Build();
            this.portrait = portrait;
            (layoutHeader, layoutBottom, layoutSide) = (headerLine, bottom, side);
            hasLayout = true;
            if (sheetUi != null) sheetUi.SetActive(true);
            if (hint != null) hint.gameObject.SetActive(false);
            if (rotateButton != null) rotateButton.gameObject.SetActive(false);
            if (reasonLabel != null) reasonLabel.color = new Color(Amber100.r, Amber100.g, Amber100.b, reasonLabel.alpha);
            if (warning != null) warning.gameObject.SetActive(warningShown);

            Canvas.ForceUpdateCanvases();

            var boardSize = board != null ? board.rect.size : new Vector2(800f, 500f);
            if (boardSize.x <= 1f && board != null) boardSize = board.sizeDelta;
            LayoutGrid(boardSize.x, boardSize.y);

            if (indicator != null) indicator.gameObject.SetActive(!portrait && scroll != null && scroll.horizontal);

            if (invViewport != null)
            {
                invViewportSize = invViewport.rect.size;
                if (invViewportSize.x <= 1f) invViewportSize = invViewport.sizeDelta;
                var gap = invCellGap > 0f ? invCellGap : cellGap;
                var cols = Mathf.Max(1, invLandscapeColumns);
                var invCell = invCellSizeOverride > 0f
                    ? invCellSizeOverride
                    : portrait
                        ? Mathf.Clamp(Mathf.Floor(invViewportSize.y - InvRingMargin * 2f), 64f, 112f)
                        : Mathf.Clamp(Mathf.Floor((invViewportSize.x - gap * (cols - 1) - InvRingMargin * 2f) / cols), 64f, 128f);
                invCellSize = new Vector2(invCell, invCell);
            }
            if (invScroll != null)
            {
                var axisChanged = invScroll.horizontal != portrait;
                invScroll.horizontal = portrait;
                invScroll.vertical = !portrait;
                if (axisChanged)
                {
                    DOTween.Kill(invScroll);
                    invScroll.StopMovement();
                    invScroll.horizontalNormalizedPosition = 0f;
                    invScroll.verticalNormalizedPosition = 1f;
                }
            }

            UpdateCardInventoryView();
            if (cells.Count > 0) Render();
            UpdateScrollMarks();
            UpdateInvScrollButtons();
        }

        /// <summary>카드 버튼 활성/비활성만 갱신 (위치 · 크기는 씬 하이어라키 값 사용).</summary>
        void LayoutCardParts()
        {
            if (cancelButton != null) cancelButton.gameObject.SetActive(HasSelection);
            if (cardRotate != null) cardRotate.gameObject.SetActive(SelectedRotatable);
            if (cardReturn != null) cardReturn.gameObject.SetActive(SelectedReturnable);
        }

        void GetVisibleBounds(out int minCol, out int maxCol, out int minRow, out int maxRow)
        {
            if (!showUnlockedOnly || cells.Count == 0)
            {
                (minCol, maxCol, minRow, maxRow) = (1, Columns, MinRow, MaxRow);
                return;
            }
            minCol = int.MaxValue; maxCol = int.MinValue;
            minRow = int.MaxValue; maxRow = int.MinValue;
            var any = false;
            foreach (var cell in cells.Keys)
            {
                if (!siteCells.Contains(cell) || IsLockedAt(cell)) continue;
                any = true;
                if (cell.x < minCol) minCol = cell.x;
                if (cell.x > maxCol) maxCol = cell.x;
                if (cell.y < minRow) minRow = cell.y;
                if (cell.y > maxRow) maxRow = cell.y;
            }
            if (!any) (minCol, maxCol, minRow, maxRow) = (1, Columns, MinRow, MaxRow);
        }

        Vector2 ComputeCellSize(float boardWidth, float boardHeight)
        {
            GetVisibleBounds(out var minCol, out var maxCol, out var minRow, out var maxRow);
            var dispCols = maxCol - minCol + 1;
            var dispRows = maxRow - minRow + 1;
            var gridRoomH = boardHeight - boardPadding * 2f;
            var maxCellH = (gridRoomH - cellGap * (dispRows - 1)) / dispRows;
            var minCell = dispRows > 4 ? 40f : cellHeightRange.x;
            var cellHeight = Mathf.Clamp(maxCellH, minCell, cellHeightRange.y);
            var cellWidth = cellHeight * cellAspect;
            var maxCellW = (boardWidth - boardPadding * 2f - cellGap * (dispCols - 1)) / dispCols;
            if (cellWidth > maxCellW && maxCellW >= minCell * cellAspect)
            {
                cellWidth = maxCellW;
                cellHeight = cellWidth / cellAspect;
            }
            return new Vector2(cellWidth * zoomScale, cellHeight * zoomScale);
        }

        bool NeedsHorizontalScroll(float boardWidth, float boardHeight)
        {
            GetVisibleBounds(out var minCol, out var maxCol, out _, out _);
            var dispCols = maxCol - minCol + 1;
            var size = ComputeCellSize(boardWidth, boardHeight);
            var neededWidth = size.x * dispCols + cellGap * (dispCols - 1) + boardPadding * 2f;
            return neededWidth > boardWidth + 1f;
        }

        /// <summary>칸: 보이는 부지 크기에 맞춰 정사각형 비율 유지 · 확대/축소 반영 (넘치면 상하좌우 스크롤).</summary>
        void LayoutGrid(float boardWidth, float boardHeight)
        {
            GetVisibleBounds(out var minCol, out var maxCol, out var minRow, out var maxRow);
            var dispCols = maxCol - minCol + 1;
            var dispRows = maxRow - minRow + 1;
            var size = ComputeCellSize(boardWidth, boardHeight);
            var cellWidth = size.x;
            var cellHeight = size.y;
            var gridHeight = cellHeight * dispRows + cellGap * (dispRows - 1);
            var gridWidth = cellWidth * dispCols + cellGap * (dispCols - 1);
            var contentWidth = Mathf.Max(boardWidth, gridWidth + boardPadding * 2f);
            var contentHeight = Mathf.Max(boardHeight, gridHeight + boardPadding * 2f);
            var leftOffset = (contentWidth - gridWidth) * 0.5f;
            var gridTop = contentHeight > boardHeight + 1f
                ? boardPadding
                : (boardHeight - gridHeight) * 0.5f;
            content.sizeDelta = new Vector2(contentWidth, contentHeight);
            if (scroll != null)
            {
                scroll.horizontal = contentWidth > boardWidth + 1f;
                scroll.vertical = contentHeight > boardHeight + 1f;
                if (!scroll.horizontal) scroll.horizontalNormalizedPosition = 0f;
                if (!scroll.vertical) scroll.verticalNormalizedPosition = 1f;
            }
            gridParent = content;
            gridSize = new Vector2(cellWidth, cellHeight);
            gridStep = gridSize + Vector2.one * cellGap;
            gridOrigin = new Vector2(leftOffset + cellWidth * 0.5f, -gridTop - cellHeight * 0.5f);
        }

        // 보관함 크기 · 위치는 씬 하이어라키(InventoryPanel · InvViewport)에서 직접 조절한다.

        void RenderInventory(Data.SiteLayout layout)
        {
            if (inventoryPanel == null) return;
            var count = stagedInventory.Count;
            var countText = $"{count}개";
            invCount.text = countText;
            var pillWidth = Mathf.Max(42f, invCount.GetPreferredValues(countText).x + 16f);
            invCountPill.sizeDelta = new Vector2(pillWidth, 28f);

            while (invCells.Count < count)
            {
                var created = Core.Spawn.Instantiate(cellTemplate, invContent);
                invCells.Add(created);
            }

            var gap = invCellGap > 0f ? invCellGap : cellGap;
            var cols = Mathf.Max(1, invLandscapeColumns);
            var activeCols = portrait ? Mathf.Max(1, count) : Mathf.Min(cols, Mathf.Max(1, count));
            var totalW = activeCols * invCellSize.x + Mathf.Max(0, activeCols - 1) * gap;
            var rows = portrait ? 1 : Mathf.CeilToInt((float)count / cols);
            var totalH = rows * invCellSize.y + Mathf.Max(0, rows - 1) * gap;
            var contentW = portrait ? Mathf.Max(invViewportSize.x, totalW + InvRingMargin * 2f) : invViewportSize.x;
            var contentH = portrait ? invViewportSize.y : Mathf.Max(invViewportSize.y, totalH + InvRingMargin * 2f);
            var startX = invCenterAlign ? Mathf.Max(InvRingMargin, (contentW - totalW) * 0.5f) : InvRingMargin;
            var startY = invCenterAlign && !portrait && totalH + InvRingMargin * 2f <= invViewportSize.y
                ? (invViewportSize.y - totalH) * 0.5f
                : InvRingMargin;

            for (var i = 0; i < invCells.Count; i++)
            {
                var cell = invCells[i];
                if (cell.transform.parent != invContent) cell.transform.SetParent(invContent, false);
                if (i >= count)
                {
                    cell.InventoryId = null;
                    cell.gameObject.SetActive(false);
                    continue;
                }
                var id = stagedInventory[i];
                cell.name = $"Inv_{i}_{id}";
                cell.InventoryId = id;
                cell.Cell = new Vector2Int(-1 - i, -1);
                cell.Draggable = true;
                cell.gameObject.SetActive(true);
                cell.Resize(invCellSize);
                cell.Rect.anchorMin = cell.Rect.anchorMax = new Vector2(0f, 1f);
                cell.Rect.pivot = new Vector2(0.5f, 0.5f);
                cell.Rect.localScale = Vector3.one * (selectedInventory == id ? selectedScale : 1f);

                float x, y;
                if (portrait)
                {
                    x = startX + invCellSize.x * 0.5f + i * (invCellSize.x + gap);
                    y = -invViewportSize.y * 0.5f;
                }
                else
                {
                    var col = i % cols;
                    var row = i / cols;
                    x = startX + invCellSize.x * 0.5f + col * (invCellSize.x + gap);
                    y = -(startY + invCellSize.y * 0.5f + row * (invCellSize.y + gap));
                }
                cell.Rect.anchoredPosition = new Vector2(x, y);
                cell.ShowTruckSide(null, truckBarColor, truckBarThickness);

                var color = NewColor(id);
                var textColor = color.grayscale < 0.5f ? Color.white : darkText;
                cell.Show(layout.GetDisplayName(id), color, textColor);
            }

            invContent.sizeDelta = new Vector2(contentW, contentH);
            invEmpty.gameObject.SetActive(count == 0);
            var range = portrait ? invContent.sizeDelta.x - invViewportSize.x : invContent.sizeDelta.y - invViewportSize.y;
            if (range <= 1f)
            {
                DOTween.Kill(invScroll);
                invScroll.StopMovement();
                if (portrait) invScroll.horizontalNormalizedPosition = 0f;
                else invScroll.verticalNormalizedPosition = 1f;
            }
            UpdateInvScrollButtons();
        }

        void RenderInventoryMarks()
        {
            for (var i = 0; i < invCells.Count; i++)
            {
                var cell = invCells[i];
                if (!cell.gameObject.activeSelf) continue;
                var isSelected = !string.IsNullOrEmpty(selectedInventory) && selectedInventory == cell.InventoryId;
                var (border, width) = isSelected ? (SelectedRing, 7f) : (ModuleBorder, 4f);
                cell.SetMarks(border, width, false, false);
            }
        }

        /// <summary>Render 끝: 경고 배너 · 설명 카드 · [배치 적용] 글자.</summary>
        void RenderPanels(SiteGrid grid, Data.SiteLayout layout)
        {
            if (sheetUi == null || !sheetUi.activeSelf) return; // 아직 Layout 전
            var changes = UnsavedChanges();
            // 가로는 오른쪽 칸 버튼이 좁아 건수를 다음 줄에 작게
            if (applyLabel != null)
                applyLabel.text = changes == 0 ? "배치 적용" : portrait ? $"배치 적용 ({changes}건 변경)" : $"배치 적용\n<size=75%>({changes}건 변경)</size>";

            var belts = BeltsOnMoved();
            if (belts.Count > 0)
            {
                var refund = 0;
                foreach (var belt in belts) refund += belt.Cost;
                warningLabel.text = $"연결된 벨트 {belts.Count}개 철거 예정";
                refundLabel.text = $"+₩{refund:N0} 전액 환불";
                FitBadge(refundLabel, 14f);
            }
            if (belts.Count > 0 != warningShown)
            {
                warningShown = belts.Count > 0;
                Layout(portrait, layoutHeader, layoutBottom, layoutSide); // 배너가 생기거나 없어진 만큼 다시 배치 (다시 Render)
                return;
            }
            UpdateCardInventoryView();
            RenderCard(grid, layout);
        }

        /// <summary>설명 카드 (시안 인스펙터): 아무것도 안 고름 = 대기 안내, 보관함/옮길 수 있는 모듈 = 배치 · 이동 안내 + [보관함] [회전] [취소], 그 밖 = 칸 설명 + [취소].</summary>
        void RenderCard(SiteGrid grid, Data.SiteLayout layout)
        {
            var movable = SelectedMovable;
            var rotatable = SelectedRotatable;
            var returnable = SelectedReturnable;
            cancelButton.gameObject.SetActive(HasSelection);
            cardRotate.gameObject.SetActive(rotatable);
            if (cardReturn != null) cardReturn.gameObject.SetActive(returnable);
            LayoutCardParts();

            string title, tag, desc, letter;
            Color badge, badgeText, tagFill, tagText;
            if (!string.IsNullOrEmpty(selectedInventory))
            {
                var name = layout.GetDisplayName(selectedInventory);
                var color = NewColor(selectedInventory);
                var textColor = color.grayscale < 0.5f ? Color.white : darkText;
                var isLot = layout.TryGetPlacement(selectedInventory, out var placement) && IsLot(placement.module);
                (title, letter, badge, badgeText) = (name, name.Length > 0 ? name.Substring(0, 1) : "?", color, textColor);
                tag = "보관함";
                desc = isLot
                    ? "도면의 빈 부지(노란 테두리)를 탭하거나 끌어 놓아 배치하세요. 하차는 오른쪽, 상차는 왼쪽 바깥 테두리에만 놓여요."
                    : "도면의 빈 부지(노란 테두리)를 탭하거나 끌어 놓아 배치하세요.";
                (tagFill, tagText) = (new Color(0.992f, 0.902f, 0.541f), Amber900);
            }
            else if (selected is not { } cell)
            {
                (title, tag, desc, letter) = ("도면을 선택하세요", "대기", "모듈을 탭해 고르고, 다른 칸을 탭하거나 끌어 놓아 배치 · 이동해요.", "< >");
                (badge, badgeText, tagFill, tagText) = (BadgeIdle, ResetText, new Color(0.906f, 0.898f, 0.894f), CancelText);
            }
            else if (placing.TryGetValue(cell, out var pending))
            {
                var name = layout.GetDisplayName(pending.id);
                var color = NewColor(pending.id);
                var textColor = color.grayscale < 0.5f ? Color.white : darkText;
                var isLot = layout.TryGetPlacement(pending.id, out var placement) && IsLot(placement.module);
                (title, letter, badge, badgeText) = (name, name.Length > 0 ? name.Substring(0, 1) : "?", color, textColor);
                tag = "놓을 예정";
                desc = isLot
                    ? "노란 테두리 칸을 탭하거나 끌어 옮겨요. 하차는 오른쪽, 상차는 왼쪽 바깥 테두리에만. [배치 적용]으로 건설."
                    : "노란 테두리 칸을 탭하거나 끌어 옮겨요. [회전]으로 돌리고 [배치 적용]으로 건설.";
                (tagFill, tagText) = (new Color(0.992f, 0.902f, 0.541f), Amber900);
            }
            else if (IsLockedAt(cell))
            {
                (title, tag, desc, letter) = (LockedName(cell, layout), UnlockText(cell, layout), "해금 전인 부지예요. 해금하면 모듈을 놓을 수 있어요.", "잠");
                (badge, badgeText, tagFill, tagText) = (new Color(0.839f, 0.827f, 0.82f), new Color(0.267f, 0.251f, 0.235f), new Color(0.839f, 0.827f, 0.82f), new Color(0.267f, 0.251f, 0.235f));
            }
            else if (!staged.TryGetValue(cell, out var module) || module == null || module.Kind == SiteModule.ModuleKind.Empty)
            {
                (title, letter, badge, badgeText) = ("빈 공간", "빈", emptyColor, EmptyText);
                (tag, desc) = ("빈 부지", "보관함이나 다른 모듈을 옮겨 놓을 수 있어요.");
                (tagFill, tagText) = (new Color(0.922f, 0.89f, 0.827f), new Color(0.431f, 0.341f, 0.243f));
            }
            else
            {
                var (name, color, textColor) = Look(module, grid, layout);
                (title, letter, badge, badgeText) = (name, name.Length > 0 ? name.Substring(0, 1) : "?", color, textColor);
                if (movable)
                {
                    tag = "이동 선택됨";
                    desc = IsLot(module)
                        ? "노란 테두리 칸을 탭해 옮기세요. 하차는 오른쪽, 상차는 왼쪽 바깥 테두리에만 놓여요."
                        : "노란 테두리 칸을 탭해 옮기세요. [회전]으로 90°씩 돌려요.";
                    (tagFill, tagText) = (new Color(0.992f, 0.902f, 0.541f), Amber900);
                }
                else
                {
                    (tag, desc) = ("고정 시설", "고정 시설이라 옮길 수 없어요.");
                    (tagFill, tagText) = (new Color(0.341f, 0.325f, 0.306f), Color.white);
                }
            }

            cardBadge.color = badge;
            badgeLabel.text = letter;
            badgeLabel.color = badgeText;
            cardTag.text = tag;
            cardTag.color = tagText;
            tagPill.GetComponent<Image>().color = tagFill;
            cardDesc.text = FormatCardDesc(desc);
            cardTitle.text = title;
        }

        /// <summary>스크롤이 움직일 때: 가장자리 그늘 · 상하좌우 화살표 · 위치 바 · `n~m열 보기`.</summary>
        void UpdateScrollMarks()
        {
            if (scroll == null || board == null) return;
            var viewW = board.rect.width > 1f ? board.rect.width : board.sizeDelta.x;
            var viewH = board.rect.height > 1f ? board.rect.height : board.sizeDelta.y;
            var rangeX = content.sizeDelta.x - viewW;
            var rangeY = content.sizeDelta.y - viewH;
            var posX = rangeX > 1f ? Mathf.Clamp01(scroll.horizontalNormalizedPosition) : 0f;
            var posY = rangeY > 1f ? Mathf.Clamp01(scroll.verticalNormalizedPosition) : 1f;
            var canLeft = rangeX > 1f && posX > 0.01f;
            var canRight = rangeX > 1f && posX < 0.99f;
            var canUp = rangeY > 1f && posY < 0.99f;
            var canDown = rangeY > 1f && posY > 0.01f;
            fadeLeft.gameObject.SetActive(canLeft);
            scrollLeft.gameObject.SetActive(canLeft);
            fadeRight.gameObject.SetActive(canRight);
            scrollRight.gameObject.SetActive(canRight);
            if (scrollUp != null) scrollUp.gameObject.SetActive(canUp);
            if (scrollDown != null) scrollDown.gameObject.SetActive(canDown);
        }

        /// <summary>화살표: 한 열만큼 부드럽게 밀기.</summary>
        void ScrollByColumn(int dir)
        {
            var range = content.rect.width - board.rect.width;
            if (range <= 1f) return;
            var target = Mathf.Clamp01(scroll.horizontalNormalizedPosition + dir * gridStep.x / range);
            scroll.StopMovement();
            DOTween.Kill(scroll);
            DOTween.To(() => scroll.horizontalNormalizedPosition, v => scroll.horizontalNormalizedPosition = v, target, 0.25f)
                .SetEase(Ease.OutCubic).SetUpdate(true).SetTarget(scroll).SetLink(gameObject);
        }

        /// <summary>상하 화살표: 한 행만큼 부드럽게 밀기.</summary>
        void ScrollByRow(int dir)
        {
            var range = content.rect.height - board.rect.height;
            if (range <= 1f) return;
            var target = Mathf.Clamp01(scroll.verticalNormalizedPosition + dir * gridStep.y / range);
            scroll.StopMovement();
            DOTween.Kill(scroll);
            DOTween.To(() => scroll.verticalNormalizedPosition, v => scroll.verticalNormalizedPosition = v, target, 0.25f)
                .SetEase(Ease.OutCubic).SetUpdate(true).SetTarget(scroll).SetLink(gameObject);
        }

        void UpdateInvScrollButtons()
        {
            if (invScroll == null || invScrollPrev == null || invScrollNext == null) return;
            var range = portrait ? invContent.sizeDelta.x - invViewportSize.x : invContent.sizeDelta.y - invViewportSize.y;
            var scrollable = range > 1f;
            invScrollPrev.gameObject.SetActive(scrollable);
            invScrollNext.gameObject.SetActive(scrollable);
            if (!scrollable)
            {
                invScrollPrev.interactable = false;
                invScrollNext.interactable = false;
                return;
            }

            bool canPrev, canNext;
            if (portrait)
            {
                var pos = Mathf.Clamp01(invScroll.horizontalNormalizedPosition);
                canPrev = pos > 0.01f;
                canNext = pos < 0.99f;
            }
            else
            {
                var pos = Mathf.Clamp01(invScroll.verticalNormalizedPosition);
                canPrev = pos < 0.99f;
                canNext = pos > 0.01f;
            }

            invScrollPrev.interactable = canPrev;
            invScrollNext.interactable = canNext;
            var disabledArrow = new Color(Amber100.r, Amber100.g, Amber100.b, 0.35f);
            if (invScrollPrevLabel != null) invScrollPrevLabel.color = canPrev ? Amber100 : disabledArrow;
            if (invScrollNextLabel != null) invScrollNextLabel.color = canNext ? Amber100 : disabledArrow;
        }

        /// <summary>보관함 화살표: 1칸(세로 배치) · 1행(가로 배치)만큼 부드럽게 스크롤.</summary>
        void ScrollInventory(int dir)
        {
            if (invScroll == null) return;
            var range = portrait ? invContent.sizeDelta.x - invViewportSize.x : invContent.sizeDelta.y - invViewportSize.y;
            if (range <= 1f) return;

            invScroll.StopMovement();
            DOTween.Kill(invScroll);
            if (portrait)
            {
                var step = invCellSize.x + cellGap;
                var target = Mathf.Clamp01(invScroll.horizontalNormalizedPosition + dir * step / range);
                DOTween.To(() => invScroll.horizontalNormalizedPosition, v => invScroll.horizontalNormalizedPosition = v, target, 0.25f)
                    .SetEase(Ease.OutCubic).SetUpdate(true).SetTarget(invScroll).SetLink(gameObject)
                    .OnComplete(UpdateInvScrollButtons);
            }
            else
            {
                var step = invCellSize.y + cellGap;
                var target = Mathf.Clamp01(invScroll.verticalNormalizedPosition - dir * step / range);
                DOTween.To(() => invScroll.verticalNormalizedPosition, v => invScroll.verticalNormalizedPosition = v, target, 0.25f)
                    .SetEase(Ease.OutCubic).SetUpdate(true).SetTarget(invScroll).SetLink(gameObject)
                    .OnComplete(UpdateInvScrollButtons);
            }
        }

        /// <summary>사유 글자 뒤 어두운 알약 — 길이는 글자에 맞춤(도면 폭까지, 넘으면 글자를 줄임), 글자와 같이 사라진다.</summary>
        void ShowToastBack(string text, float hold)
        {
            if (toastBack == null) return;
            reasonLabel.enableAutoSizing = false;
            reasonLabel.fontSize = 30f;
            var width = Mathf.Min(toastMaxWidth, reasonLabel.GetPreferredValues(text).x + 70f);
            toastBack.sizeDelta = new Vector2(width, 72f);
            reasonLabel.rectTransform.sizeDelta = new Vector2(width - 40f, 64f);
            reasonLabel.enableAutoSizing = true; // 도면 폭보다 길면 줄여서 한 줄
            reasonLabel.fontSizeMin = 18f;
            reasonLabel.fontSizeMax = 30f;
            var image = toastBack.GetComponent<Image>();
            toastTween?.Kill();
            toastBack.gameObject.SetActive(true);
            image.color = ToastFill;
            toastTween = image.DOFade(0f, 0.4f).SetDelay(hold).SetUpdate(true).SetLink(gameObject)
                .OnComplete(() => toastBack.gameObject.SetActive(false));
        }

        // ── 만들기 ───────────────────────────────────────────

        /// <summary>하이어라키에 배치된 시트 UI에 이벤트 리스너 · 런타임 스프라이트 · 디자인 폰트를 연결한다.</summary>
        void BindSheetUi()
        {
            if (sheetUi == null) return;
            if (gridPattern != null && gridPattern.sprite == null) gridPattern.sprite = GridSprite();
            var fade = (fadeLeft != null && fadeLeft.sprite == null) || (fadeRight != null && fadeRight.sprite == null) ? FadeSprite() : null;
            if (fade != null)
            {
                if (fadeLeft != null && fadeLeft.sprite == null) fadeLeft.sprite = fade;
                if (fadeRight != null && fadeRight.sprite == null) fadeRight.sprite = fade;
            }
            if (scroll != null) scroll.onValueChanged.AddListener(_ => UpdateScrollMarks());
            if (invScroll != null) invScroll.onValueChanged.AddListener(_ => UpdateInvScrollButtons());
            if (scrollLeft != null) scrollLeft.onClick.AddListener(() => ScrollByColumn(-1));
            if (scrollRight != null) scrollRight.onClick.AddListener(() => ScrollByColumn(1));
            if (scrollUp != null) scrollUp.onClick.AddListener(() => ScrollByRow(1));
            if (scrollDown != null) scrollDown.onClick.AddListener(() => ScrollByRow(-1));
            if (invScrollPrev != null) invScrollPrev.onClick.AddListener(() => ScrollInventory(-1));
            if (invScrollNext != null) invScrollNext.onClick.AddListener(() => ScrollInventory(1));
            if (cancelButton != null) cancelButton.onClick.AddListener(ClearSelection);
            if (cardRotate != null) cardRotate.onClick.AddListener(Rotate);
            if (cardReturn != null) cardReturn.onClick.AddListener(ReturnToInventory);
            foreach (var text in sheetUi.GetComponentsInChildren<TMP_Text>(true))
            {
                if (designFonts.Exists(f => f.text == text)) continue;
                designFonts.Add((text, text.fontSize));
            }
            if (resetButton != null && resetButton.GetComponentInChildren<TMP_Text>(true) is { } rl && !designFonts.Exists(f => f.text == rl)) designFonts.Add((rl, 30f));
            if (applyButton != null && applyButton.GetComponentInChildren<TMP_Text>(true) is { } al && !designFonts.Exists(f => f.text == al)) designFonts.Add((al, 30f));
            if (toastBack != null) toastBack.gameObject.SetActive(false);
            sheetUi.SetActive(false);
        }

        void UpdateCardInventoryView()
        {
            if (card != null) card.gameObject.SetActive(!inventoryOpen);
            if (inventoryPanel != null) inventoryPanel.gameObject.SetActive(inventoryOpen);
            if (inventoryOpen) UpdateInvScrollButtons();
        }

        void SetZoom(float target)
        {
            var next = Mathf.Clamp(Mathf.Round(target * 100f) / 100f, ZoomMin, ZoomMax);
            if (Mathf.Approximately(next, zoomScale)) return;
            zoomScale = next;
            if (hasLayout) Layout(portrait, layoutHeader, layoutBottom, layoutSide);
            else Render();
        }

        static Sprite GridSprite()
        {
            const int size = 43;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            var pixels = new Color[size * size];
            for (var i = 0; i < pixels.Length; i++)
            {
                var x = i % size;
                var y = i / size;
                pixels[i] = x < 2 || y >= size - 2 ? GridLine : Color.clear;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>왼쪽 진함 → 오른쪽 투명 (가장자리 그늘).</summary>
        static Sprite FadeSprite()
        {
            var texture = new Texture2D(32, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (var x = 0; x < 32; x++) texture.SetPixel(x, 0, new Color(1f, 1f, 1f, 1f - x / 31f));
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, 32, 1), new Vector2(0.5f, 0.5f));
        }

        // ── 도우미 ───────────────────────────────────────────

        /// <summary>버튼 바탕 · 글자 색 + 테두리.</summary>
        static void Style(Button button, Color fill, Color text, Color line)
        {
            button.image.color = fill;
            if (button.GetComponentInChildren<TMP_Text>(true) is { } label) label.color = text;
            AddLine(button.image, line, 3f);
        }

        static void AddLine(Graphic graphic, Color color, float width)
        {
            if (!graphic.TryGetComponent(out Outline outline)) outline = graphic.gameObject.AddComponent<Outline>();
            outline.enabled = true;
            outline.useGraphicAlpha = false;
            outline.effectColor = color;
            outline.effectDistance = new Vector2(width, -width);
        }

        /// <summary>환불 배지처럼 글자 너비에 맞춰 늘어나는 알약.</summary>
        static void FitBadge(TMP_Text label, float padding)
        {
            var rect = (RectTransform)label.transform.parent;
            rect.sizeDelta = new Vector2(label.GetPreferredValues(label.text).x + padding * 2f, 44f);
        }

        /// <summary>부모를 채우되 좌 · 우 · 위 · 아래 여백.</summary>
        static void Stretch(RectTransform r, float left, float right, float top = 0f, float bottom = 0f)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(left, bottom);
            r.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>부모 왼쪽 가운데 기준: 왼쪽 x, 너비 · 높이.</summary>
        static void SetLeftMiddle(RectTransform r, float x, float width, float height)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(x, 0f);
            r.sizeDelta = new Vector2(width, height);
        }

        /// <summary>부모 왼쪽 위 기준: 왼쪽 x, 위에서 y, 너비 · 높이.</summary>
        static void SetLeftTop(RectTransform r, float x, float y, float width, float height)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(Mathf.Max(0f, width), Mathf.Max(0f, height));
        }

        /// <summary>페이지 왼쪽 아래 기준 가운데 자리 · 크기.</summary>
        static void Put(RectTransform r, Vector2 center, Vector2 size) => Put(r, Vector2.zero, center, size);

        static void Put(RectTransform r, Vector2 anchor, Vector2 position, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = position;
            r.sizeDelta = size;
        }

        static string FormatCardDesc(string desc)
        {
            if (string.IsNullOrEmpty(desc)) return string.Empty;
            return desc.Replace(". ", ".\n").TrimEnd();
        }

        static void PlaceButton(Button button, Vector2 center, Vector2 size) => PlaceButton(button, Vector2.zero, center, size);

        /// <summary>버튼 자리 · 크기 + 글자 칸도 버튼 크기에 맞춤 (DialogButton 글자는 240 × 80 고정).</summary>
        static void PlaceButton(Button button, Vector2 anchor, Vector2 position, Vector2 size)
        {
            Put((RectTransform)button.transform, anchor, position, size);
            if (button.GetComponentInChildren<TMP_Text>(true) is { } label) label.rectTransform.sizeDelta = size - new Vector2(16f, 8f);
        }
    }
}
