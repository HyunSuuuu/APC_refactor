using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 모듈 탭 미니맵의 칸 1개 (GDD 4.4). 보관 · 반품 칸만 끌 수 있고, 다른 칸에 놓으면 ModulePanel.Drop이 이동 · 교체 · 실패를 정한다.
    /// 끄는 동안은 맨 위로 올려 손가락을 따라가고, 원래 자리에는 반투명 자리 표시(ghost)가 남는다. 놓으면 패널이 다시 그려 제자리(또는 새 자리)로 간다.
    /// 세로 배치: 칸은 가로 스크롤 도면 안에 있다 — 못 끄는 칸을 끌면 도면 스크롤로 넘기고, 끄는 칸은 마스크 밖(패널)으로 꺼낸다.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ModuleCell : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        [SerializeField] Image background;
        [SerializeField] TMP_Text label;
        [SerializeField, Range(0f, 1f), Tooltip("끄는 동안 원래 자리에 남는 표시의 불투명도")] float ghostAlpha = 0.35f;

        CanvasGroup group;
        Vector2 grabOffset;
        bool dragging;
        GameObject ghost;

        /// <summary>미니맵 칸 (x = 열, y = 행).</summary>
        public Vector2Int Cell { get; set; }
        /// <summary>독립 보관함 패널의 구역 id (그리드 칸이면 null).</summary>
        public string InventoryId { get; set; }
        public bool IsInventory => !string.IsNullOrEmpty(InventoryId);
        public bool Draggable { get; set; }
        public RectTransform Rect => (RectTransform)transform;

        void Awake() => group = GetComponent<CanvasGroup>();

        void OnDisable() => EndDragState();

        public void Show(string text, Color color, Color textColor)
        {
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.text = string.IsNullOrEmpty(text) ? string.Empty : text.Replace(' ', '\n');
            label.color = textColor;
            background.color = color;
        }

        Image ring;
        Tween ringPulse;
        Image changedDot;
        RectTransform dashedRoot;
        CanvasGroup dashedGroup;
        readonly Image[] dashedEdges = new Image[4];
        static Sprite dashHorizontal;
        static Sprite dashVertical;

        // 테두리가 칸 안쪽으로 덮는 폭 — 칸 둥근 모서리(반지름 5)와 네모난 테두리 안쪽 사이 틈의 깊이 = 5 × (1 − 1/√2) ≈ 1.5.
        // 더 크면 얇은 테두리(2)가 예전보다 두꺼워 보인다
        const float RingInset = 1.5f;

        /// <summary>
        /// 칸 테두리 (시안 module_placement_ui_mobile): 종류별 얇은 테두리, 고른 칸 = 굵은 호박색, 놓을 수 있는 칸 = 깜박이는 호박색 (pulse).
        /// changed = 적용 전 자리 · 방향이 바뀐 모듈 (오른쪽 위 초록 점). width 0 = 테두리 없음. dashed = true면 실선 대신 4변 점선 테두리.
        /// 테두리 = 칸과 같은 둥근 스프라이트를 가운데를 비운 9슬라이스(fillCenter 끔)로 칸 밖 width만큼 크게 (2026-11-27).
        /// 예전 UI Outline은 칸을 대각선 4방향으로 밀어 복사하는 방식이라 6~7 두께에서 겹친 사각형 선(격자처럼)과 깨진 모서리가 보였다.
        /// </summary>
        public void SetMarks(Color border, float width, bool pulse, bool changed, bool dashed = false)
        {
            ringPulse?.Kill();
            var showBorder = width > 0f;

            if (dashed)
            {
                if (ring != null) ring.gameObject.SetActive(false);
                if (showBorder)
                {
                    EnsureDashedRing();
                    dashedRoot.gameObject.SetActive(true);
                    dashedGroup.alpha = 1f;
                    var canvas = dashedEdges[0].canvas;
                    var ppuScale = canvas != null ? canvas.referencePixelsPerUnit / 100f : 1f;
                    for (var i = 0; i < 4; i++)
                    {
                        dashedEdges[i].color = border;
                        dashedEdges[i].pixelsPerUnitMultiplier = ppuScale;
                    }
                    // 0 = Top, 1 = Bottom, 2 = Left, 3 = Right (모서리 겹침 없음)
                    var top = dashedEdges[0].rectTransform;
                    top.offsetMin = new Vector2(-width, -RingInset);
                    top.offsetMax = new Vector2(width, width);
                    var bottom = dashedEdges[1].rectTransform;
                    bottom.offsetMin = new Vector2(-width, -width);
                    bottom.offsetMax = new Vector2(width, RingInset);
                    var left = dashedEdges[2].rectTransform;
                    left.offsetMin = new Vector2(-width, RingInset);
                    left.offsetMax = new Vector2(RingInset, -RingInset);
                    var right = dashedEdges[3].rectTransform;
                    right.offsetMin = new Vector2(-RingInset, RingInset);
                    right.offsetMax = new Vector2(width, -RingInset);
                    if (pulse)
                    {
                        ringPulse = DOTween.To(() => dashedGroup.alpha, a => dashedGroup.alpha = a, 0.2f, 0.65f)
                            .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject);
                    }
                }
                else if (dashedRoot != null)
                {
                    dashedRoot.gameObject.SetActive(false);
                }
            }
            else
            {
                if (dashedRoot != null) dashedRoot.gameObject.SetActive(false);
                if (ring == null)
                {
                    ring = new GameObject("Ring", typeof(RectTransform)).AddComponent<Image>();
                    ring.transform.SetParent(transform, false);
                    ring.transform.SetAsFirstSibling(); // 글자 아래
                    ring.sprite = background.sprite;
                    ring.type = Image.Type.Sliced;
                    ring.fillCenter = false;
                    ring.raycastTarget = false;
                    var rect = ring.rectTransform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.pivot = new Vector2(0.5f, 0.5f);
                }
                ring.gameObject.SetActive(showBorder);
                ring.color = border;
                if (showBorder)
                {
                    ring.rectTransform.offsetMin = new Vector2(-width, -width);
                    ring.rectTransform.offsetMax = new Vector2(width, width);
                    // 9슬라이스 테두리 두께(캔버스 단위) = 스프라이트 테두리 픽셀 × (캔버스 기준 PPU ÷ 스프라이트 PPU) ÷ 배율
                    // → 배율로 두께(칸 밖 width + 안쪽 RingInset)를 맞춘다 (UISprite: 테두리 10, PPU 200)
                    var sprite = ring.sprite;
                    var canvasPpu = ring.canvas != null ? ring.canvas.referencePixelsPerUnit : 100f;
                    var borderUnits = sprite != null ? Mathf.Max(1f, sprite.border.x) * canvasPpu / sprite.pixelsPerUnit : 5f;
                    ring.pixelsPerUnitMultiplier = borderUnits / (width + RingInset);
                }
                if (pulse)
                {
                    ringPulse = DOTween.To(() => ring.color.a, a => ring.color = new Color(border.r, border.g, border.b, a), border.a * 0.2f, 0.65f)
                        .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject);
                }
            }

            if (changed && changedDot == null)
            {
                changedDot = new GameObject("Changed", typeof(RectTransform)).AddComponent<Image>();
                changedDot.transform.SetParent(transform, false);
                changedDot.sprite = background.sprite;
                changedDot.type = Image.Type.Sliced;
                changedDot.pixelsPerUnitMultiplier = 0.2f; // 거의 원
                changedDot.color = new Color(0.02f, 0.59f, 0.41f); // emerald-600
                changedDot.raycastTarget = false;
                var rect = changedDot.rectTransform;
                rect.anchorMin = rect.anchorMax = Vector2.one;
                rect.anchoredPosition = new Vector2(-4f, -4f);
                rect.sizeDelta = new Vector2(30f, 30f);
            }
            if (changedDot != null) changedDot.gameObject.SetActive(changed);
        }

        void EnsureDashedRing()
        {
            if (dashedRoot != null) return;
            var go = new GameObject("DashedRing", typeof(RectTransform), typeof(CanvasGroup));
            dashedRoot = go.GetComponent<RectTransform>();
            dashedRoot.SetParent(transform, false);
            dashedRoot.SetAsFirstSibling(); // 글자 아래
            dashedRoot.anchorMin = Vector2.zero;
            dashedRoot.anchorMax = Vector2.one;
            dashedRoot.offsetMin = dashedRoot.offsetMax = Vector2.zero;
            dashedGroup = go.GetComponent<CanvasGroup>();
            dashedGroup.blocksRaycasts = false;
            dashedGroup.interactable = false;

            if (dashHorizontal == null) dashHorizontal = CreateDashSprite(horizontal: true);
            if (dashVertical == null) dashVertical = CreateDashSprite(horizontal: false);

            dashedEdges[0] = CreateDashEdge("Top", new Vector2(0f, 1f), new Vector2(1f, 1f), dashHorizontal);
            dashedEdges[1] = CreateDashEdge("Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), dashHorizontal);
            dashedEdges[2] = CreateDashEdge("Left", new Vector2(0f, 0f), new Vector2(0f, 1f), dashVertical);
            dashedEdges[3] = CreateDashEdge("Right", new Vector2(1f, 0f), new Vector2(1f, 1f), dashVertical);
        }

        Image CreateDashEdge(string edgeName, Vector2 anchorMin, Vector2 anchorMax, Sprite sprite)
        {
            var img = new GameObject(edgeName, typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(dashedRoot, false);
            img.sprite = sprite;
            img.type = Image.Type.Tiled;
            img.raycastTarget = false;
            var rect = img.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            return img;
        }

        static Sprite CreateDashSprite(bool horizontal)
        {
            const int dash = 10;
            const int gap = 6;
            const int period = dash + gap;
            var w = horizontal ? period : 1;
            var h = horizontal ? 1 : period;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color[period];
            for (var i = 0; i < period; i++) pixels[i] = i < dash ? Color.white : Color.clear;
            texture.SetPixels(pixels);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        Image truckBar;
        const float TruckBarInset = 2f; // 칸 가장자리 안쪽에 붙여 셀 텍스트와 겹치지 않게 여백

        /// <summary>
        /// 상 · 하차장 차량 출입구 변 안쪽에 연한 붉은 반투명 영역 (M20-3). side = 칸 방향 (x = 열 +1 오른쪽, y = 행 +1 아래), null이면 숨김.
        /// 라벨 글자 뒤 · 테두리 안쪽에 들어간다.
        /// </summary>
        public void ShowTruckSide(Vector2Int? side, Color color, float thickness)
        {
            if (side is not { } d)
            {
                if (truckBar != null) truckBar.gameObject.SetActive(false);
                return;
            }
            if (truckBar == null)
            {
                var go = new GameObject("TruckBar", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(transform, false);
                truckBar = go.GetComponent<Image>();
                truckBar.raycastTarget = false;
            }
            if (label != null)
            {
                var labelIndex = label.transform.GetSiblingIndex();
                if (truckBar.transform.GetSiblingIndex() > labelIndex)
                    truckBar.transform.SetSiblingIndex(labelIndex); // 글자(label) 뒤에 그려져 가독성 유지
            }
            truckBar.gameObject.SetActive(true);
            truckBar.color = color;
            var rect = truckBar.rectTransform;
            var anchor = new Vector2(0.5f + d.x * 0.5f, 0.5f - d.y * 0.5f); // 행 +1 = 아래
            var horizontal = d.x == 0;
            rect.anchorMin = new Vector2(horizontal ? 0f : anchor.x, horizontal ? anchor.y : 0f);
            rect.anchorMax = new Vector2(horizontal ? 1f : anchor.x, horizontal ? anchor.y : 1f);
            rect.pivot = anchor; // 출입구 변 안쪽으로 뻗게
            rect.sizeDelta = horizontal ? new Vector2(-TruckBarInset * 2f, thickness) : new Vector2(thickness, -TruckBarInset * 2f);
            rect.anchoredPosition = new Vector2(-d.x * TruckBarInset, d.y * TruckBarInset);
        }

        /// <summary>칸 크기 (세로 배치는 도면 높이에 맞춰 바뀜). 글자 칸은 사방 11 안쪽 (출입구 띠와 겹침 방지). 확대/축소에 맞춰 글자 크기 범위도 비례 조절.</summary>
        public void Resize(Vector2 size)
        {
            Rect.sizeDelta = size;
            label.rectTransform.sizeDelta = size - new Vector2(22f, 22f);
            label.fontSizeMin = Mathf.Clamp(size.y * 0.08f, 8f, 20f);
            label.fontSizeMax = Mathf.Clamp(size.y * 0.25f, 16f, 64f);
        }

        ScrollRect forwardTo; // 못 끄는 칸을 끌면 도면(ScrollRect)이 대신 받는다
        ModulePanel panel;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!Draggable)
            {
                // 칸이 끌기 이벤트를 받아 버리면 부모 ScrollRect가 못 받으므로 넘겨 준다 (세로 배치 좌우 스크롤)
                forwardTo = GetComponentInParent<ScrollRect>();
                if (forwardTo != null) forwardTo.OnBeginDrag(eventData);
                return;
            }
            dragging = true;
            panel = GetComponentInParent<ModulePanel>();
            group.blocksRaycasts = false; // 아래 칸이 레이캐스트에 잡히게
            ghost = Core.Spawn.Instantiate(gameObject, transform.parent);
            ghost.name = name + "_Ghost";
            ghost.GetComponent<ModuleCell>().enabled = false; // 꺼진 컴포넌트는 끌기 이벤트를 받지 않는다
            var ghostGroup = ghost.GetComponent<CanvasGroup>();
            ghostGroup.alpha = ghostAlpha;
            ghostGroup.blocksRaycasts = true; // 원래 자리에 놓으면 제자리 (FindCell이 자기로 돌려줌)
            ghost.transform.SetSiblingIndex(transform.GetSiblingIndex());
            if (panel != null) transform.SetParent(panel.transform, true); // 도면 마스크 밖으로 — 끄는 칸이 잘리지 않게 (놓으면 패널 Render가 제자리 부모로)
            transform.SetAsLastSibling();
            grabOffset = (Vector2)transform.position - eventData.position;
            if (panel != null)
            {
                panel.SetDragPoint(eventData.position);
                panel.BeginDrag(this); // 고른 칸 + 놓을 수 있는 칸 표시
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (forwardTo != null)
            {
                forwardTo.OnDrag(eventData);
                return;
            }
            if (!dragging) return;
            transform.position = eventData.position + grabOffset; // Screen Space Overlay: 월드 = 화면 좌표
            if (panel != null) panel.SetDragPoint(eventData.position); // 도면 가장자리면 자동 스크롤
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (forwardTo != null)
            {
                forwardTo.OnEndDrag(eventData);
                forwardTo = null;
                return;
            }
            if (!dragging) return;
            var target = FindCell(eventData); // 레이캐스트를 다시 켜기 전에 찾는다 (켜면 손가락 아래의 자기 자신이 잡힘)
            var owner = panel;
            EndDragState();
            if (owner != null) owner.Drop(this, target);
        }

        /// <summary>누르기만 하면(끌지 않음) ModulePanel.Select — 칸 고르기(설명 · [회전]) 또는 고른 모듈을 이 칸으로 옮기기. 끌기가 시작되면 Unity가 클릭을 보내지 않는다.</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            var panel = GetComponentInParent<ModulePanel>();
            if (panel != null) panel.Select(this);
        }

        void EndDragState()
        {
            dragging = false;
            forwardTo = null;
            if (panel != null) panel.SetDragPoint(null);
            panel = null;
            if (group != null) group.blocksRaycasts = true;
            if (ghost != null) Destroy(ghost);
            ghost = null;
        }

        static readonly System.Collections.Generic.List<RaycastResult> Hits = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Hits.Clear();
            dashHorizontal = null;
            dashVertical = null;
        }

        ModuleCell FindCell(PointerEventData eventData)
        {
            Hits.Clear();
            EventSystem.current.RaycastAll(eventData, Hits);
            foreach (var hit in Hits)
            {
                var cell = hit.gameObject.GetComponentInParent<ModuleCell>();
                if (cell == null) continue;
                if (!cell.enabled) return this; // 자리 표시 = 원래 자리
                if (cell != this) return cell;
            }
            return null;
        }
    }
}
