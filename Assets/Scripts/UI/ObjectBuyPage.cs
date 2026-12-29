using System;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Site;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>구매 페이지 카드 하나 = 살 수 있는 것 (카탈로그 오브젝트 또는 트럭).</summary>
    public sealed class ShopItem
    {
        public string Name, Size, Description;
        public Sprite Icon;
        public Func<int, string> Lock; // 지금 레벨에서 잠긴 까닭 (살 수 있으면 null)
        public Func<int> Owned, Max, Stage;
        public Func<int, int> Price; // 지금부터 n개 더 산 뒤의 다음 1개 값
        public Func<bool> Buy;
        public Action Run; // 사는 대신 바로 하는 일 (기찻길 그리기)
        public string PriceText; // 값 대신 쓸 글
        public string BoughtText;

        public int Total(int count)
        {
            var sum = 0;
            for (var i = 0; i < count; i++) sum += Price(i);
            return sum;
        }
    }

    /// <summary>
    /// 오브젝트 구매 페이지 (2026-12-28, UI 문서 33): 사장실 주문 전화기 → 원목 기차(<see cref="BuyTrain"/>)가 들어온다. 칸 3개(주요 건물 · 하위 건물 · 꾸미기) + 카드 두 칸씩. 카드를 누르면 <see cref="ObjectInfoPopup"/>(34).
    /// 주요 건물 = 상하차장 · 역(벽 · 기찻길에 붙는 큰 시설), 하위 건물 = 나머지 기능 오브젝트 + 트럭 `임시`. 필수 오브젝트는 팔지 않는다.
    /// UI는 씬 `HudTop/ObjectShop`에 꺼진 채 있고, 카드만 `cardTemplate`을 복제한다. 시험 씬은 아직 옛 클립보드(<see cref="ObjectShopPanel"/>)를 쓴다.
    /// </summary>
    public sealed class ObjectBuyPage : MonoBehaviour
    {
        const string StationId = "RailStation";

        [Serializable]
        struct TruckCard
        {
            public string name, description;
            public Sprite icon;
        }

        [SerializeField] BuyTrain train;
        [SerializeField] Button close;
        [SerializeField] TMP_Text cash;
        [SerializeField, Tooltip("주요 건물 · 하위 건물 · 꾸미기 순서")] Button[] tabs;
        [SerializeField, Tooltip("고른 칸의 버튼 그림 (탭 순서)")] Sprite[] tabOn;
        [SerializeField] Sprite tabOff;
        [SerializeField, Tooltip("칸마다 하나씩 (탭 순서)")] ScrollRect[] scrolls;
        [SerializeField, Tooltip("카드 원본 (꺼진 채)")] ObjectBuyCard cardTemplate;
        [SerializeField] ObjectInfoPopup info;
        [SerializeField] TruckCard unloadTruck, loadTruck;

        [Inject] GameDatabase database;
        [Inject] ObjectInventory inventory;
        [Inject] PlayerUpgrades upgrades;
        [Inject] Wallet wallet;
        [Inject] LevelProgress level;
        [Inject] CenterShop shop; // 새 물류센터에만 — 잠긴 까닭 (N1-5)
        [Inject] Rail.IRailDrawing drawing;
        [Inject] GameManager gameManager;
        [Inject] BossRoomView bossRoom;

        readonly List<ShopItem>[] items = { new(), new(), new() };
        readonly List<ObjectBuyCard>[] cards = { new(), new(), new() };
        int tab;
        bool leaving;

        void Awake()
        {
            close.onClick.AddListener(Leave);
            for (var i = 0; i < tabs.Length; i++)
            {
                var index = i;
                tabs[i].onClick.AddListener(() => Go(index));
            }
            var sorted = new List<ObjectDefinition>(database.Objects.Objects);
            if (shop != null) sorted.Sort((a, b) => shop.LevelOf(a.id) != shop.LevelOf(b.id) ? shop.LevelOf(a.id).CompareTo(shop.LevelOf(b.id)) : a.price.CompareTo(b.price)); // 먼저 열리는 것부터
            foreach (var definition in sorted)
            {
                if (definition.required || definition.id == UpgradePanel.ForkliftId) continue;
                items[TabOf(definition, shop)].Add(Of(definition));
            }
            if (shop == null) items[1].Add(new ShopItem // 새 물류센터는 게이트마다 트럭 1대라 안 산다 (N2-1)
            {
                Name = unloadTruck.name, Description = unloadTruck.description, Icon = unloadTruck.icon, BoughtText = "하차장으로 와요",
                Owned = () => upgrades.UnloadTrucks, Max = () => upgrades.UnloadTruckCap, Stage = () => upgrades.UnloadStage,
                Price = n => upgrades.UnloadTruckCostAt(upgrades.UnloadTrucks + n), Buy = upgrades.TryBuyUnloadTruck,
            });
            if (shop == null) items[1].Add(new ShopItem
            {
                Name = loadTruck.name, Description = loadTruck.description, Icon = loadTruck.icon, BoughtText = "상차장으로 와요",
                Owned = () => upgrades.LoadTrucks, Max = () => upgrades.LoadTruckCap, Stage = () => upgrades.LoadStage,
                Price = n => upgrades.LoadTruckCostAt(upgrades.LoadTrucks + n), Buy = upgrades.TryBuyLoadTruck,
            });

            for (var i = 0; i < items.Length; i++)
                foreach (var item in items[i])
                {
                    var card = Spawn.Instantiate(cardTemplate, scrolls[i].content);
                    card.gameObject.SetActive(true);
                    card.Show(item, info.Open);
                    cards[i].Add(card);
                }

            wallet.Cash.Subscribe(_ => Refresh()).AddTo(this);
            level.Level.Subscribe(_ => Refresh()).AddTo(this);
            inventory.Changed.Subscribe(_ => Refresh()).AddTo(this);
            upgrades.TrucksChanged.Subscribe(_ => Refresh()).AddTo(this);
        }

        /// <summary>탭 번호 — 0 주요 건물 · 1 하위 건물 · 2 꾸미기 (배치 페이지와 같이 씀).</summary>
        public static int TabOf(ObjectDefinition definition, CenterShop shop)
            => definition.kind == ObjectKind.Decor ? 2 : shop != null ? shop.IsMain(definition.id) ? 0 : 1 // 새 물류센터: 게이트 · 선반 · 기찻길도 하위 건물 (GDD 4.6)
                : definition.required || definition.mount != WallMount.None || definition.id == StationId ? 0 : 1;

        ShopItem Of(ObjectDefinition definition) => new()
        {
            Name = definition.displayName, Description = definition.description, Icon = definition.icon,
            Lock = now => shop != null ? shop.LockOf(definition.id, inventory.Owned) : now < definition.unlockLevel ? $"Lv.{definition.unlockLevel}에 열림" : null,
            Size = $"{definition.Cells.x} × {definition.Cells.y}칸", BoughtText = definition.id == CenterMap.TrainCar ? "기찻길을 바로 달려요" : "보관함에 넣었어요",
            PriceText = definition.id == CenterLayoutTable.Rail ? $"1m {definition.price:N0}" : null, Run = definition.id == CenterLayoutTable.Rail ? DrawRail : null,
            Owned = () => inventory.OwnedForLimit(definition), Max = () => inventory.MaxOf(definition), Stage = () => 1,
            Price = n => inventory.PriceOf(definition, n), Buy = () => inventory.Buy(definition.id),
        };

        public void Open()
        {
            gameObject.SetActive(true);
            info.gameObject.SetActive(false);
            leaving = false;
            bossRoom.ShowButtons(false);
            foreach (var scroll in scrolls)
            {
                scroll.StopMovement();
                scroll.content.anchoredPosition = Vector2.zero;
            }
            Mark(0);
            Refresh();
            train.Enter();
        }

        void Leave()
        {
            if (leaving) return;
            leaving = true;
            info.gameObject.SetActive(false);
            bossRoom.ShowButtons(true);
            train.Leave(() => gameObject.SetActive(false));
        }

        bool alone; // 사장실 화면 없이 열었다 (상점 추가 안내) — 조작은 이 페이지가 막는다

        /// <summary>센터 화면에서 바로 연다 (상점 추가 안내의 [상점으로 이동]).</summary>
        public void OpenAlone()
        {
            if (!alone && !bossRoom.IsOpen)
            {
                alone = true;
                gameManager.OpenPopup(stopTime: false);
            }
            Open();
        }

        /// <summary>기찻길은 사지 않고 그린다 — 값은 그린 길이만큼 저장할 때 (GDD 7.8).</summary>
        void DrawRail()
        {
            gameObject.SetActive(false);
            bossRoom.ShowButtons(true);
            bossRoom.Leave();
            drawing.Begin();
        }

        void OnDisable() // 설명 팝업은 이 페이지 밖에 있다 (건물 원형 메뉴도 쓴다)
        {
            if (alone) gameManager.ClosePopup(stopTime: false);
            alone = false;
            if (info != null) info.gameObject.SetActive(false);
        }

        void Go(int index)
        {
            if (leaving || index == tab) return;
            Mark(index);
            train.Go(index);
        }

        void Mark(int index)
        {
            tab = index;
            for (var i = 0; i < tabs.Length; i++) tabs[i].image.sprite = i == tab ? tabOn[i] : tabOff;
        }

        void Refresh()
        {
            if (!isActiveAndEnabled) return; // 닫힌 동안은 안 고친다 — 열 때 다시 부른다
            cash.text = wallet.Cash.CurrentValue.ToString("N0");
            foreach (var car in cards)
                foreach (var card in car) card.Refresh(level.Level.CurrentValue);
            if (info.isActiveAndEnabled) info.Refresh();
        }
    }
}
