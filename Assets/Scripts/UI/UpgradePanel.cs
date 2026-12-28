using APC.Core;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 컴퓨터 창의 `스탯` 탭 = 사장 강화 (GDD 5.2). 줄마다 `지금 → 다음` 값과 비용 버튼.
    /// 레벨이 모자라면 `Lv.N 해금`, 돈이 모자라면 버튼이 꺼진다 (보유 재화만, 저금통은 못 씀). 최대면 `최대`.
    /// 열고 닫기 · 게임 멈춤은 ContractPopup이 한다.
    /// </summary>
    public sealed class UpgradePanel : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Logistics.OutboundBay> outboundBays; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.InboundBay> inboundBays; // R3-1
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Site.ObjectInventory objectInventory; // R2-5
        [Inject] APC.Core.PlayerUpgrades playerUpgrades; // R2-5
        [Inject] APC.UI.ContractPopup contractPopup; // R2-5
        [System.Serializable]
        struct Row
        {
            public TMP_Text valueLabel;
            public Button buyButton;
            public TMP_Text buyLabel;
        }

        [SerializeField, Tooltip("적재 도구 줄")] Row carryRow;
        [SerializeField, Tooltip("이동 속도 줄")] Row speedRow;
        [SerializeField, Tooltip("켜면 `트럭` 탭: 상차 칸이 있는 색마다 한 줄 — 대수 · 단계, [+1대] · [강화] (2026-12-12 사용자: 구매와 업그레이드 분리, 옛 M46-5 공용 단계 한 줄). speedRow는 숨김")] bool truckPage;


        /// <summary>트럭 탭 한 줄 = 한 색.</summary>
        struct TruckRow
        {
            public TMP_Text name;
            public Row buy;
            public Row upgrade;
            public System.Collections.Generic.List<GameObject> parts; // 켜고 끄기
        }

        readonly System.Collections.Generic.List<TruckRow> truckRows = new();

        void Awake()
        {
            if (truckPage) return; // 트럭 줄은 Refresh에서 색마다 만든다
            carryRow.buyButton.onClick.AddListener(() => Buy(PlayerUpgradeKind.Carry));
            speedRow.buyButton.onClick.AddListener(() => Buy(PlayerUpgradeKind.MoveSpeed));
        }

        void Start()
        {
            var gm = gameManager;
            wallet.Cash.Subscribe(_ => Refresh()).AddTo(this);
            levelProgress.Level.Subscribe(_ => Refresh()).AddTo(this);
            if (truckPage) playerUpgrades.TrucksChanged.Subscribe(_ => Refresh()).AddTo(this);
            if (truckPage) objectInventory.Changed.Subscribe(_ => Refresh()).AddTo(this); // 지게차 줄 (M56-8)
        }

        void OnEnable() => Refresh();

        void Buy(PlayerUpgradeKind kind)
        {
            if (!playerUpgrades.TryBuy(kind)) return;
            var row = kind == PlayerUpgradeKind.MoveSpeed ? speedRow : carryRow;
            row.valueLabel.rectTransform.DOKill(true);
            row.valueLabel.rectTransform.DOPunchScale(Vector3.one * 0.15f, 0.3f, 6, 0.5f).SetUpdate(true).SetLink(gameObject);
            Refresh();
        }

        void Refresh()
        {
            var gm = gameManager;
            if (gm == null || playerUpgrades == null) return;
            if (truckPage)
            {
                RefreshTrucks(gm);
                return;
            }
            // 적재량 · 이동 속도 따로 (M33-2, 2026-12-01 — M32-1의 한 줄 합침을 되돌림)
            Fill(carryRow, PlayerUpgradeKind.Carry, gm, playerUpgrades.Capacity.ToString(), "개");
            Fill(speedRow, PlayerUpgradeKind.MoveSpeed, gm, playerUpgrades.MoveSpeed.ToString("0.0"), " m/s");
        }

        void Fill(Row row, PlayerUpgradeKind kind, GameManager gm, string current, string unit)
        {
            var upgrades = playerUpgrades;
            var name = upgrades.CurrentName(kind);
            if (!upgrades.TryGetNext(kind, out var next))
            {
                row.valueLabel.text = $"{name}  {current}{unit}";
                row.buyLabel.text = "최대";
                row.buyButton.interactable = false;
                return;
            }

            var nextValue = kind == PlayerUpgradeKind.MoveSpeed ? next.value.ToString("0.0") : next.value.ToString("0");
            row.valueLabel.text = $"{name}  {current}{unit}  →  {next.name}  {nextValue}{unit}";
            var locked = levelProgress.Level.CurrentValue < next.unlockLevel;
            row.buyLabel.text = locked ? $"Lv.{next.unlockLevel} 해금" : $"₩{next.cost:N0}";
            row.buyButton.interactable = upgrades.CanBuy(kind);
        }

        // ── 트럭 탭 (2026-12-12 사용자) ──

        // 상차 · 하차 트럭 두 줄 (M56-5 · 6). M56-7: 주문 전화기 = [+1대]만, 센터 모형 탁자 = [강화]만 (같은 종류 트럭 전체가 한 번에). 옛 2026-12-12: 색마다 한 줄
        void RefreshTrucks(GameManager gm)
        {
            while (truckRows.Count < 3) truckRows.Add(MakeTruckRow(truckRows.Count));
            var phone = contractPopup != null && contractPopup.OpenedDesk == Contracts.Desk.Phone;
            var u = playerUpgrades;
            var config = gm.Database.Logistics;
            var brown = gm.Database.Companies[0];
            FillTruck(truckRows[0], gm, phone, "상차 트럭", u.LoadTrucks, u.LoadStage, outboundBays.Count, "상차장", u.LoadTrucksPerDock,
                u.LoadTrucks >= u.LoadTruckCap, u.LoadTrucks >= u.LoadTruckLevelMax, u.LoadTruckCost, u.CanBuyLoadTruck,
                s => $"{brown.DisplayName} {brown.GetOutboundCapacity(s)}상자 · {brown.GetOutboundReturn(s):0}초 · 1개 {config.GetOutboundLoadSeconds(s):0.##}초",
                u.TryGetNextLoadStage(out var nextLoad), nextLoad, u.CanUpgradeLoadTrucks);
            FillTruck(truckRows[1], gm, phone, "하차 트럭", u.UnloadTrucks, u.UnloadStage, inboundBays.Count, "하차장", config.InboundTrucksPerDock,
                u.UnloadTrucks >= u.UnloadTruckCap, false, u.UnloadTruckCost, u.CanBuyUnloadTruck,
                s => $"{config.GetNormalTruckCapacity(s - 1)}상자 · {config.GetInboundReturn(s):0}초",
                u.TryGetNextUnloadStage(out var nextUnload), nextUnload, u.CanUpgradeUnloadTrucks);
            SetTruckRowActive(truckRows[2], phone); // 지게차는 사기만 (강화 없음)
            if (phone) FillForklift(truckRows[2], gm);
        }

        // 지게차 (M56-8, 레벨디자인 v2 `트럭` 탭): 사면 주차 자리 오브젝트가 보관함으로 — 놓은 뒤 인사 책상 · 열쇠 HUD에서 알바에게 장착
        void FillForklift(TruckRow row, GameManager gm)
        {
            var inventory = objectInventory;
            var definition = gm.Database.Objects.Get(ForkliftId);
            if (definition == null) return;
            var block = inventory.CanBuy(ForkliftId);
            row.name.text = definition.displayName;
            row.upgrade.buyButton.gameObject.SetActive(false);
            row.buy.valueLabel.text = $"{inventory.Owned(ForkliftId)}대  (보관함 {inventory.CountAll(ForkliftId)})";
            row.buy.buyLabel.text = block switch
            {
                Site.ObjectInventory.BuyBlock.Locked => $"Lv.{definition.unlockLevel} 해금",
                Site.ObjectInventory.BuyBlock.Max => "최대 대수",
                _ => $"+1대 ₩{inventory.PriceOf(definition):N0}",
            };
            row.buy.buyButton.interactable = block == Site.ObjectInventory.BuyBlock.None;
        }

        /// <summary>지게차 주차 자리 오브젝트 id (카탈로그).</summary>
        public const string ForkliftId = "Forklift";

        void FillTruck(TruckRow row, GameManager gm, bool phone, string title, int count, int stage, int docks, string dock, int perDock,
            bool full, bool levelMax, int cost, bool canBuy, System.Func<int, string> effect, bool hasNext, Data.PlayerUpgradeStep next, bool canUpgrade)
        {
            row.name.text = title;
            row.buy.buyButton.gameObject.SetActive(phone);
            row.upgrade.buyButton.gameObject.SetActive(!phone);
            if (phone)
            {
                row.buy.valueLabel.text = count == 0 ? "없음" : $"{count}대  {dock} {docks}곳 × 최대 {perDock}대";
                row.buy.buyLabel.text = full ? (levelMax ? "최대 대수" : $"{dock} 더 필요") : cost == 0 ? "+1대 무료" : $"+1대 ₩{cost:N0}";
                row.buy.buyButton.interactable = !full && canBuy;
                return;
            }
            row.buy.valueLabel.text = hasNext ? $"{stage}단계 {effect(stage)}  →  {effect(stage + 1)}" : $"{stage}단계 {effect(stage)}";
            if (!hasNext)
            {
                row.upgrade.buyLabel.text = "최대 단계";
                row.upgrade.buyButton.interactable = false;
                return;
            }
            var locked = playerUpgrades.TruckStageLocked(stage + 1);
            row.upgrade.buyLabel.text = locked ? $"{(gm.Database.Center != null ? "센터 " : "")}Lv.{playerUpgrades.TruckStageLevel(stage + 1)} 해금" : count == 0 ? "트럭 먼저" : $"강화 ₩{next.cost:N0}";
            row.upgrade.buyButton.interactable = canUpgrade;
        }

        void BuyTruck(int index, bool upgrade)
        {
            var row = truckRows[index];
            var upgrades = playerUpgrades;
            var done = index switch
            {
                2 => objectInventory.Buy(ForkliftId),
                1 => upgrade ? upgrades.TryUpgradeUnloadTrucks() : upgrades.TryBuyUnloadTruck(),
                _ => upgrade ? upgrades.TryUpgradeLoadTrucks() : upgrades.TryBuyLoadTruck(),
            };
            if (!done) return;
            row.buy.valueLabel.rectTransform.DOKill(true);
            row.buy.valueLabel.rectTransform.DOPunchScale(Vector3.one * 0.15f, 0.3f, 6, 0.5f).SetUpdate(true).SetLink(gameObject);
            Refresh();
        }

        // 줄 index: 0 = 씬의 Row0, 그 아래는 Row0을 복제해 Row0 → Row1 간격만큼씩. [강화] = [+1대] 버튼을 같은 자리에 복제 (창마다 하나만 보인다)
        TruckRow MakeTruckRow(int index)
        {
            var row = new TruckRow { parts = new System.Collections.Generic.List<GameObject>() };
            var parts = new System.Collections.Generic.List<RectTransform>();
            foreach (Transform child in transform) if (child.name.StartsWith("Row0")) parts.Add((RectTransform)child);
            foreach (var src in parts)
            {
                var suffix = src.name.Substring(4);
                var part = src;
                if (index > 0)
                {
                    var row1 = transform.Find("Row1" + suffix) as RectTransform;
                    part = Core.Spawn.Instantiate(src, transform);
                    part.name = $"Truck{index}{suffix}";
                    part.anchoredPosition = src.anchoredPosition + (row1 != null ? row1.anchoredPosition - src.anchoredPosition : new Vector2(0f, -150f)) * index;
                }
                row.parts.Add(part.gameObject);
                if (suffix == "Name") row.name = part.GetComponent<TMP_Text>();
                if (suffix == "Value") row.buy.valueLabel = part.GetComponent<TMP_Text>();
                if (suffix != "Buy") continue;
                row.buy.buyButton = part.GetComponent<Button>();
                row.buy.buyButton.onClick.RemoveAllListeners();
                row.buy.buyLabel = part.GetComponentInChildren<TMP_Text>(true);
                var copy = Core.Spawn.Instantiate(part, transform);
                copy.name = $"Truck{index}Upgrade";
                row.parts.Add(copy.gameObject);
                row.upgrade.buyButton = copy.GetComponent<Button>();
                row.upgrade.buyButton.onClick.RemoveAllListeners();
                row.upgrade.buyLabel = copy.GetComponentInChildren<TMP_Text>(true);
                row.upgrade.buyLabel.enableAutoSizing = true; // `센터 Lv.2 해금`도 한 줄로
                row.upgrade.buyLabel.fontSizeMax = row.buy.buyLabel.fontSize;
                row.upgrade.buyLabel.textWrappingMode = TextWrappingModes.NoWrap;
                row.upgrade.buyLabel.margin = new Vector4(12f, 0f, 12f, 0f);
            }
            var i = index;
            row.buy.buyButton.onClick.AddListener(() => BuyTruck(i, false));
            row.upgrade.buyButton.onClick.AddListener(() => BuyTruck(i, true));
            return row;
        }

        static void SetTruckRowActive(TruckRow row, bool active)
        {
            foreach (var part in row.parts) part.SetActive(active);
        }
    }
}
