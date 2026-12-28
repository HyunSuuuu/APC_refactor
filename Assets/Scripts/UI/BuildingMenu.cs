using APC.Controls;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Rail;
using APC.Site;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 주요 건물 원형 메뉴 (2026-12-29, UI 문서 13). 센터에서 주요 건물(`CastleStages`의 랜드마크)을 짧게 누르면 건물 위쪽 반원에 정보 · 업그레이드 · 닫기가 뜬다. 시간은 흐른다.
    /// 정보 = 설명 팝업(34, <see cref="ObjectInfoPopup"/>), 업그레이드 = 확인창(2) → 그 건물 발판에 돈을 한 번에 낸다. 성은 땅 넓히기 발판.
    /// 아직 잠긴 건물은 개방 말풍선(<see cref="LockedAreaPopup"/>)이 맡는다. 버튼은 씬에 놓아 두고 `SetActive`로 켠다.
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
        [Inject] Registry<PlacedObject> placedObjects;

        PlacedObject building;
        ObjectDefinition definition;
        ExpansionPad pad;
        Vector3 center;
        int shownCost = -1;

        public bool IsOpen => ring.gameObject.activeSelf || info.gameObject.activeSelf;

        void Awake()
        {
            Hide();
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
            upgradeButton.gameObject.SetActive(target.Id is not (CastleStages.Sorter or CastleStages.Cold or CastleStages.Warm)); // 스스로 강화되지 않는 건물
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
                if (!IsMain(placed.Id) || placed.TryGetComponent<LockedLandmark>(out var locked) && !locked.Unlocked) continue;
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

        static bool IsMain(string id) => id is CastleStages.Castle or CastleStages.Sorter or CastleStages.Cold or CastleStages.Warm or CastleStages.Train
            or CastleStages.Rest or CastleStages.Training or CastleStages.Workshop;

        /// <summary>그 건물이 지금 파는 강화 발판. 여럿이면(기차) 가장 싼 것 `임시`. 다 샀거나 다음 발판이 아직 안 나왔으면 null.</summary>
        ExpansionPad FindPad()
        {
            if (building.Id == CastleStages.Castle) return site.Pad;
            ExpansionPad best = null;
            foreach (var each in building.GetComponentsInChildren<ExpansionPad>())
                if (each.enabled && (best == null || each.Remaining < best.Remaining)) best = each;
            return best;
        }

        int Stage => building.Id switch
        {
            CastleStages.Castle => site.Stage.CurrentValue,
            CastleStages.Rest => works.Level(ZoneBuilding.Kind.Rest) + 1,
            CastleStages.Training => works.Level(ZoneBuilding.Kind.Training) + 1,
            CastleStages.Workshop or CastleStages.Sorter => works.SorterLevel + 1,
            CastleStages.Train => building.GetComponent<TrainLandmark>().Level,
            _ => 1,
        };

        void Refresh()
        {
            pad = FindPad();
            costPill.SetActive(pad != null && upgradeButton.gameObject.activeSelf);
            upgradeButton.interactable = pad != null && pad.CanPay && wallet.Cash.CurrentValue >= pad.Remaining;
            if (pad != null && shownCost != pad.Remaining) cost.text = $"{shownCost = pad.Remaining:N0}";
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
            var buying = pad;
            dialog.Confirm($"{definition.displayName} 업그레이드", $"{buying.Title.Replace("\n", " · ")}\n필요 재화 {buying.Remaining:N0}", () =>
            {
                if (buying != null && wallet.Cash.CurrentValue >= buying.Remaining) buying.PayAll(); // 묻는 동안에도 시간이 흐른다
            });
            Hide();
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
