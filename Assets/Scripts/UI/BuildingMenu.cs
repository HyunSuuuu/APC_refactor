using System;
using System.Collections.Generic;
using APC.Controls;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Staff;
using APC.Visuals;
using DG.Tweening;
using UnityEngine;
using VContainer;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace APC.UI
{
    /// <summary>
    /// 건물 원형 메뉴 (N1-1, GDD 9.1 · 11.3): 건물을 짧게 누르면 그 위에 둥글게 단추가 뜬다. 다른 곳을 누르거나 창이 열리면 닫힌다.
    /// 센터 확장 건물 = 땅 넓히기, 분류기 = 다음 부품 사기(N2-5), 기차역 = 기찻길 그리기(N7-1). 건물마다 무엇이 뜨는지는 <see cref="Items"/>에 더한다. 새 물류센터(`FullMapLifetimeScope`)에서만 만든다.
    /// </summary>
    public sealed class BuildingMenu : MonoBehaviour
    {
        const float TapSeconds = 0.35f, TapSlopPx = 20f; // 알바 탭(StaffDragger)과 같게
        const float Circle = 150f, Radius = 190f;        // 단추 지름 · 건물에서 떨어진 거리 (UI px) `임시`

        const float Edge = 140f;                         // 화면 끝에서 이만큼은 안쪽 (UI px)

        readonly struct Item
        {
            public readonly string Label, Sub;
            public readonly Action Run; // null = 눌러도 안 됨
            public Item(string label, string sub, Action run) => (Label, Sub, Run) = (label, sub, run);
        }

        [Inject] GameManager game;
        [Inject] Registry<PlacedObject> placedObjects;
        [Inject] SiteExpansion expansion;
        [Inject] Wallet wallet;
        [Inject] CenterDialogs dialogs;
        [Inject] CastleWorks works;
        [Inject] Rail.IRailDrawing drawing;

        RectTransform ring;
        PlacedObject target;
        int pressId = int.MinValue, staffTapFrame = -1;
        Vector2 pressAt;
        float pressTime;

        /// <summary>메뉴가 떠 있는 건물 (없으면 null).</summary>
        public PlacedObject Target => target;

        public static void Create(IObjectResolver resolver)
        {
            var menu = UiKit.Screen<BuildingMenu>(440); // HUD 위, 명찰 시트(450) 아래
            resolver.Inject(menu);
            resolver.Resolve<StaffTaps>().Tapped += _ => menu.staffTapFrame = Time.frameCount;
        }

        void Update()
        {
            if (game.IsGameplayInputBlocked)
            {
                Close();
                pressId = int.MinValue;
                return;
            }
            if (target != null && !target.isActiveAndEnabled) Close();
            foreach (var pointer in PointerInput.Active)
            {
                if (pointer.Phase == TouchPhase.Began && !UiHitTest.IsOverUi(pointer.Position))
                {
                    Close();
                    (pressId, pressAt, pressTime) = (pointer.Id, pointer.Position, Time.unscaledTime);
                }
                else if (pointer.Id == pressId && pointer.IsEnding)
                {
                    pressId = int.MinValue;
                    // 건물 앞의 알바를 누른 것이면 알바 정보만 (StaffDragger가 이 프레임에 먼저 알린다)
                    if (staffTapFrame != Time.frameCount && Time.unscaledTime - pressTime < TapSeconds && Vector2.Distance(pressAt, pointer.Position) <= TapSlopPx) TapAt(pointer.Position);
                }
            }
        }

        void LateUpdate()
        {
            if (target == null) return;
            var at = Camera.main.WorldToScreenPoint(target.transform.position + Vector3.up * 2f);
            var side = Edge * ring.lossyScale.x; // 건물이 화면 끝에 걸려도 단추는 화면 안에
            ring.position = new Vector2(Mathf.Clamp(at.x, side, Screen.width - side), Mathf.Clamp(at.y, 0f, Screen.height - side * 2f));
        }

        /// <summary>화면 자리를 눌렀다 (자동 검사도 부른다): 메뉴가 있는 건물 중 카메라에서 가장 가까운 것.</summary>
        public void TapAt(Vector2 screen)
        {
            var ray = Camera.main.ScreenPointToRay(screen);
            PlacedObject best = null;
            var nearest = float.MaxValue;
            foreach (var placed in placedObjects)
            {
                if (Items(placed) == null) continue;
                foreach (var r in placed.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled || !r.bounds.IntersectRay(ray, out var distance) || distance >= nearest) continue;
                    nearest = distance;
                    best = placed;
                }
            }
            if (best != null) Open(best);
        }

        /// <summary>그 건물의 단추들. 메뉴가 없는 건물은 null.</summary>
        List<Item> Items(PlacedObject placed)
        {
            if (placed.Id == CenterMap.Sorter)
                return new List<Item> { works.SorterMaxed ? new Item("업그레이드", "최고 단계", null)
                    : works.PartWaiting || works.SorterLevel == 0 ? new Item("업그레이드", "부품부터 끼우기", null)
                    : new Item("업그레이드", $"{works.NextPartName} ₩{works.NextPartPrice:N0}", AskPart) };
            if (placed.Id == CenterMap.Train) return new List<Item> { new Item("기찻길", "그리기", drawing.Begin) };
            if (placed.Id != CenterMap.Castle) return null;
            return new List<Item> { expansion.IsMaxStage ? new Item("업그레이드", "최고 레벨", null) : new Item("업그레이드", $"₩{expansion.UpgradePrice:N0}", AskUpgrade) };
        }

        void AskUpgrade()
        {
            var size = expansion.NextStage.size;
            var price = expansion.UpgradePrice;
            var lack = price - wallet.Cash.CurrentValue;
            dialogs.Ask("센터 확장", $"땅을 {size.x} × {size.y}칸으로 넓힐까요?\n₩{price:N0}", () => expansion.TryUpgrade(), lack > 0 ? $"₩{lack:N0} 모자라요" : null);
        }

        void AskPart()
        {
            var lack = works.NextPartPrice - wallet.Cash.CurrentValue;
            dialogs.Ask("분류기 강화", $"{Korean.Object(works.NextPartName)} 살까요? ₩{works.NextPartPrice:N0}\n분류기 앞에 나오면 들어서 끼우세요.", () => works.TryBuyPart(), lack > 0 ? $"₩{lack:N0} 모자라요" : null);
        }

        void Open(PlacedObject placed)
        {
            Close();
            target = placed;
            ring = UiKit.Node("Ring", transform);
            ring.sizeDelta = Vector2.zero;
            var items = Items(placed);
            for (var i = 0; i < items.Count; i++)
            {
                var angle = (90f + ((items.Count - 1) * 0.5f - i) * 55f) * Mathf.Deg2Rad; // 위쪽 부채꼴에 왼쪽부터
                Add(items[i], new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Radius, i * 0.05f);
            }
            LateUpdate();
        }

        void Add(Item item, Vector2 at, float delay)
        {
            var circle = UiKit.Shape(item.Label, ring, item.Run != null ? UiKit.Green : UiKit.Grey, 0f, UiKit.Brown, 6f, UIShape.Kind.Circle);
            circle.raycastTarget = true;
            var rect = circle.rectTransform;
            rect.sizeDelta = Vector2.one * Circle;
            rect.anchoredPosition = Vector2.zero;
            var arrow = UiKit.Node("Arrow", rect).gameObject.AddComponent<UnityEngine.UI.Image>();
            arrow.sprite = Arrow;
            arrow.color = UiKit.Cream;
            arrow.raycastTarget = false;
            arrow.rectTransform.sizeDelta = Vector2.one * 74f;
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f); // 그림은 아래 꼭짓점
            var plate = UiKit.Shape("Plate", rect, UiKit.Cream, 22f, UiKit.Brown, 5f).rectTransform;
            plate.anchoredPosition = new Vector2(0f, -Circle * 0.5f - 34f);
            plate.sizeDelta = new Vector2(230f, 92f);
            var label = UiKit.Text("Label", plate, 30f, UiKit.Brown);
            UiKit.Fill(label.rectTransform);
            label.text = $"{item.Label}\n<size=85%><color=#8A7058>{item.Sub}</color></size>";
            if (item.Run != null)
            {
                var button = circle.gameObject.AddComponent<UnityEngine.UI.Button>();
                button.targetGraphic = circle;
                button.onClick.AddListener(() =>
                {
                    Close();
                    item.Run();
                });
            }
            rect.localScale = Vector3.zero;
            rect.DOScale(1f, 0.22f).SetDelay(delay).SetEase(Ease.OutBack).SetUpdate(true).SetLink(circle.gameObject);
            rect.DOAnchorPos(at, 0.22f).SetDelay(delay).SetEase(Ease.OutBack).SetUpdate(true).SetLink(circle.gameObject);
        }

        Sprite arrowSprite;
        Sprite Arrow => arrowSprite != null ? arrowSprite : arrowSprite = GuideArrow.CreateTriangle();

        public void Close()
        {
            target = null;
            if (ring != null) Destroy(ring.gameObject);
            ring = null;
        }
    }
}
