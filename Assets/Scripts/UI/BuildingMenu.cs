using APC.Controls;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Site;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 주요 건물 원형 메뉴 (2026-12-29, UI 문서 13). 센터에서 주요 건물(`CenterBuilding.csv`의 Main)을 짧게 누르면 건물 위쪽 반원에 정보 · 업그레이드 · 닫기가 뜬다. 시간은 흐른다.
    /// 정보 = 설명 팝업(34, <see cref="ObjectInfoPopup"/>), 업그레이드 = 확인창(2). 센터 확장 건물 = 땅 넓히기, 분류기 = 다음 부품 사기(N2-5), 기차역 = 기찻길 그리기(N7-1). 나머지는 정보만.
    /// 잠긴 구역은 개방 말풍선(<see cref="LockedAreaPopup"/>)이 맡는다. 버튼은 씬에 놓아 두고 `SetActive`로 켠다.
    /// </summary>
    public sealed class BuildingMenu : MonoBehaviour
    {
        [SerializeField, Tooltip("버튼 묶음 (꺼진 채, 크기 0 = 건물 중심)")] RectTransform ring;
        [SerializeField] Button infoButton, upgradeButton, closeButton;
        [SerializeField, Tooltip("업그레이드 비용 캡슐 — 지금 살 것이 없으면 숨김")] GameObject costPill;
        [SerializeField] TMP_Text cost;
        [SerializeField] ObjectInfoPopup info;
        [SerializeField, Tooltip("짧은 탭을 넘겨준다")] LockedAreaPopup lockedArea;

        const float SideReach = 370f, TopReach = 430f, LowReach = 90f; // 묶음 중심에서 버튼 끝까지 + 여백
        const float HudTop = 120f, JoystickTop = 640f; // 세로 화면 1080 × 1920 기준 (UI 문서 13)

        [Inject] GameManager gameManager;
        [Inject] GameDatabase database;
        [Inject] Wallet wallet;
        [Inject] DialogUI dialog;
        [Inject] SiteExpansion site;
        [Inject] CastleWorks works;
        [Inject] Rail.IRailDrawing drawing;
        [Inject] Registry<PlacedObject> placedObjects;

        CenterRules rules;
        PlacedObject building;
        ObjectDefinition definition;
        Vector3 center;
        int shownCost = -1;

        public bool IsOpen => ring.gameObject.activeSelf || info.gameObject.activeSelf;

        void Awake()
        {
            Hide();
            rules = new CenterRules(database, placedObjects);
            infoButton.onClick.AddListener(ShowInfo);
            upgradeButton.onClick.AddListener(AskUpgrade);
            closeButton.onClick.AddListener(Hide);
            lockedArea.TappedElsewhere += OnTapped;
        }

        /// <summary>뒤로가기: 설명 팝업까지 닫는다.</summary>
        public void Close()
        {
            Hide();
            info.gameObject.SetActive(false);
        }

        void Hide()
        {
            building = null;
            ring.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!ring.gameObject.activeSelf) return;
            if (building == null || !building.isActiveAndEnabled || gameManager.IsGameplayInputBlocked || dialog.IsOpen || lockedArea.IsOpen) Hide();
        }

        void LateUpdate() // 카메라가 움직인 뒤
        {
            if (!ring.gameObject.activeSelf || building == null) return;
            Place();
            Refresh();
        }

        /// <summary>건물이면 연다. 빈 곳이거나 이미 뜬 건물이면 닫는다.</summary>
        void OnTapped(Vector2 screen)
        {
            var target = Find(Camera.main.ScreenPointToRay(screen), out var bounds);
            if (target == null || target == building)
            {
                Hide();
                return;
            }
            building = target;
            definition = database.Objects.Get(target.Id);
            center = bounds.center;
            upgradeButton.gameObject.SetActive(target.Id is CenterMap.Castle or CenterMap.Sorter or CenterMap.Train); // 나머지는 스스로 강화되지 않는다
            ring.gameObject.SetActive(true);
            ring.DOKill();
            ring.localScale = Vector3.one * 0.6f;
            ring.DOScale(1f, 0.22f).SetEase(Ease.OutBack, 1.4f).SetLink(ring.gameObject);
        }

        /// <summary>광선에 가장 먼저 닿는 열린 주요 건물.</summary>
        PlacedObject Find(Ray ray, out Bounds bounds)
        {
            PlacedObject best = null;
            bounds = default;
            var nearest = float.MaxValue;
            foreach (var placed in placedObjects)
            {
                if (!rules.IsMain(placed.Id)) continue;
                var root = placed.transform.Find("Art") is { } art ? art : placed.transform.Find("Models") is { } models ? models : placed.transform; // 바닥 자리 · 줄은 뺀다
                var hit = false;
                var all = new Bounds();
                foreach (var part in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (part.GetComponentInParent<InteractionZone>() != null) continue; // 발판 · 바닥 구역
                    if (all.size == Vector3.zero) all = part.bounds;
                    else all.Encapsulate(part.bounds);
                    if (!part.bounds.IntersectRay(ray, out var distance) || distance >= nearest) continue;
                    nearest = distance;
                    hit = true;
                }
                if (hit) (best, bounds) = (placed, all);
            }
            return best;
        }

        int Stage => building.Id switch
        {
            CenterMap.Castle => site.Stage.CurrentValue,
            CenterMap.Sorter => works.SorterLevel + 1,
            _ => 1,
        };

        /// <summary>지금 살 것의 값. 살 것이 없으면 0 (끝까지 샀거나, 나온 부품부터 끼워야 한다).</summary>
        int Price => building.Id switch
        {
            CenterMap.Castle => site.UpgradePrice,
            CenterMap.Sorter when !works.PartWaiting && works.SorterLevel > 0 => works.NextPartPrice, // 첫 부품은 공짜로 나와 있다
            _ => 0,
        };

        void Refresh()
        {
            var price = Price;
            costPill.SetActive(price > 0);
            upgradeButton.interactable = building.Id == CenterMap.Train || price > 0 && wallet.Cash.CurrentValue >= price; // 기찻길 값은 그린 길이만큼 저장할 때
            if (price > 0 && shownCost != price) cost.text = $"{shownCost = price:N0}";
        }

        void ShowInfo()
        {
            info.Open(new ShopItem
            {
                Name = definition.displayName, Description = definition.description, Icon = definition.icon,
                Size = $"{definition.Cells.x} × {definition.Cells.y}칸", Stage = StageNow(Stage),
            });
            Hide();

            static System.Func<int> StageNow(int stage) => () => stage;
        }

        void AskUpgrade()
        {
            var id = building.Id;
            var price = Price;
            Hide();
            if (id == CenterMap.Train) drawing.Begin();
            else if (id == CenterMap.Castle)
                dialog.Confirm("센터 확장", $"땅을 {site.NextStage.size.x} × {site.NextStage.size.y}칸으로 넓힐까요?\n필요 재화 {price:N0}", () => site.TryUpgrade()); // 묻는 동안 돈이 줄었으면 안 산다
            else
                dialog.Confirm("분류기 강화", $"{Korean.Object(works.NextPartName)} 살까요? 필요 재화 {price:N0}\n분류기 앞에 나오면 들어서 끼우세요.", () => works.TryBuyPart());
        }

        /// <summary>건물 중심에 묶음 중심. 버튼이 화면 옆 · 위, 세로 화면의 조이스틱 자리로 나가지 않게 민다.</summary>
        void Place()
        {
            var at = Camera.main.WorldToScreenPoint(center);
            var scale = ring.lossyScale.x / ring.localScale.x;
            var side = SideReach * scale;
            var low = ((ScreenLayout.Portrait ? JoystickTop : 0f) - LowReach) * scale;
            ring.position = new Vector2(Mathf.Clamp(at.x, side, Mathf.Max(side, Screen.width - side)),
                Mathf.Clamp(at.y, low, Mathf.Max(low, Screen.height - (HudTop + TopReach) * scale)));
        }
    }
}
