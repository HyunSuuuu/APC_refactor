using System.Collections.Generic;
using APC.Core;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 센터 모형 탁자 `설비` 탭 = 선반별 강화 (GDD 7.4 · 4.2, M31-7 2026-11-30 — 엑셀 `정책)업그레이드`: 컴퓨터에서만 · 한 단계씩).
    /// 놓인 선반마다 카드 한 장(구매 페이지와 같은 모양, 스크롤): 아이콘(테두리 = 지금 단계 색 흰 · 동 · 은 · 금) · '보관 구역 N · 색 M번' ·
    /// 상자 수 → 다음 단계 · [₩비용] / [최대]. 위 색 필터(전체 · 빨강 · 초록 · 파랑 · 노랑). 비용 = `EconomyConfig.shelfStageCosts`(단계 수 = 길이 + 1).
    /// 카드는 `cardTemplate`(자식 Frame · Icon · Name · Info · Owned · Buy(+Label))을 복제해 탭이 켜질 때 · 필터를 바꿀 때 다시 만든다.
    /// </summary>
    public sealed class FacilityPanel : MonoBehaviour
    {
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Logistics.Warehouse warehouse; // R2-5
        [Inject] APC.Core.Registry<RestSeat> restSeats; // 옛 Find (남김 다시 고치기)
        [SerializeField, Tooltip("카드 원본 (꺼진 채, 격자 Content 아래)")] RectTransform cardTemplate;
        [SerializeField, Tooltip("색 필터 버튼 — 순서대로 filterIds와 짝")] Button[] filterButtons;
        [SerializeField, Tooltip("필터 버튼이 고르는 오브젝트 id (빈 문자 = 전체)")] string[] filterIds = { "", "ShelfBrown", "ShelfGreen", "ShelfBlue", "ShelfPurple" };
        [SerializeField] Color filterOn = new(1f, 0.85f, 0.4f);
        [SerializeField] Color filterOff = new(0.85f, 0.85f, 0.85f);
        [SerializeField, Tooltip("선반이 없을 때 안내")] TMP_Text emptyLabel;
        [SerializeField, Tooltip("강화 단계 테두리 색 (1단계부터, 넘치면 마지막) — ObjectPlacer 보관함 카드와 같게")] Color[] stageColors =
        {
            Color.white, new(0.80f, 0.50f, 0.25f), new(0.78f, 0.80f, 0.86f), new(1f, 0.80f, 0.20f),
        };

        readonly List<RectTransform> cards = new();
        readonly List<Component> shelves = new(); // 선반(Shelf) · 휴게 물건(RestSeat, M46-8)
        readonly List<string> names = new();
        int filter;

        void Awake()
        {
            for (var i = 0; i < filterButtons.Length; i++)
            {
                var index = i;
                filterButtons[i].onClick.AddListener(() =>
                {
                    filter = index;
                    Rebuild();
                });
            }
        }

        void Start()
        {
            wallet.Cash.Subscribe(_ => Refresh()).AddTo(this);
            // 필터 글자 = 선반 이름 앞말 (빨강 선반 → 빨강) — 색 이름이 바뀌어도 씬을 안 고치게 (2026-12-11 갈색 → 빨강)
            for (var i = 0; i < filterButtons.Length && i < filterIds.Length; i++)
            {
                var definition = string.IsNullOrEmpty(filterIds[i]) ? null : database.Objects.Get(filterIds[i]);
                if (definition != null && filterButtons[i].GetComponentInChildren<TMP_Text>(true) is { } label) label.text = definition.displayName.Split(' ')[0];
            }
        }

        void OnEnable() => Rebuild();

        void Rebuild()
        {
            foreach (var card in cards) Destroy(card.gameObject);
            cards.Clear();
            shelves.Clear();
            names.Clear();
            cardTemplate.gameObject.SetActive(false);
            for (var i = 0; i < filterButtons.Length; i++) filterButtons[i].image.color = i == filter ? filterOn : filterOff;
            if (warehouse == null) return;
            var catalog = database.Objects;
            var id = filter < filterIds.Length ? filterIds[filter] : "";

            // 색 번호 = 같은 색 선반 순서 (M53-4: 보관 구역이 없어 부지 전체에서 셈)
            foreach (var shelf in warehouse.Shelves)
            {
                if (shelf == null || !shelf.TryGetComponent<PlacedObject>(out var placed)) continue;
                if (id.Length > 0 && placed.Id != id) continue;
                var colorIndex = 0;
                foreach (var other in warehouse.Shelves)
                {
                    if (other == null || other.Item != shelf.Item) continue;
                    colorIndex++;
                    if (other == shelf) break;
                }
                var definition = catalog != null ? catalog.Get(placed.Id) : null;
                var colorName = definition != null ? definition.displayName.Split(' ')[0] : shelf.Item.DisplayName;
                names.Add($"{colorName} 선반 {colorIndex}번");
                shelves.Add(shelf);
            }
            // 휴게 물건 (소파 · 자판기 · 간식 바구니, M46-8) — '전체' 필터에서만
            if (id.Length == 0 && database.Center == null) // 새 물류센터의 휴게실은 강화 대신 카페 · 놀이터 (GDD 10.5)
            {
                var n = 0;
                var seats = new List<RestSeat>(restSeats);
                seats.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID())); // 화면 번호 = 옛 Find(InstanceID) 순서
                foreach (var seat in seats)
                {
                    if (!seat.TryGetComponent<PlacedObject>(out var placed)) continue;
                    var definition = catalog != null ? catalog.Get(placed.Id) : null;
                    names.Add($"휴게 · {(definition != null ? definition.displayName : placed.Id)} {++n}번");
                    shelves.Add(seat);
                }
            }
            if (emptyLabel != null) emptyLabel.gameObject.SetActive(shelves.Count == 0);

            for (var i = 0; i < shelves.Count; i++)
            {
                var shelf = shelves[i];
                var card = Core.Spawn.Instantiate(cardTemplate, cardTemplate.parent);
                card.gameObject.SetActive(true);
                card.Find("Name").GetComponent<TMP_Text>().text = names[i];
                var definition = catalog != null ? catalog.Get(shelf.GetComponentInParent<PlacedObject>().Id) : null;
                var icon = card.Find("Icon").GetComponent<Image>();
                icon.sprite = definition != null ? definition.icon : null;
                icon.enabled = icon.sprite != null;
                card.Find("Buy").GetComponent<Button>().onClick.AddListener(() => Buy(shelf));
                cards.Add(card);
            }
            ((RectTransform)cardTemplate.parent).anchoredPosition = Vector2.zero;
            Refresh();
        }

        int[] CostsOf(Component c) => c is Shelf ? database.Economy.ShelfStageCosts : database.Economy.RestStageCosts;
        static int StageOf(Component c) => c is Shelf s ? s.Stage : ((RestSeat)c).Stage;

        /// <summary>마지막 단계 (그 뒤 '최대'). 쓰레기통 강화는 M53-6에서 삭제.</summary>
        int MaxStageOf(Component c) => CostsOf(c).Length + 1;

        void Buy(Component target)
        {
            var costs = CostsOf(target);
            var stage = StageOf(target);
            if (stage >= MaxStageOf(target) || !wallet.TrySpend(costs[stage - 1])) return;
            if (target is Shelf shelf) warehouse.RaiseShelfStage(shelf);
            else
            {
                ((RestSeat)target).Stage++;
                target.transform.DOKill(true);
                target.transform.DOPunchScale(Vector3.one * 0.12f, 0.35f, 6, 0.5f).SetLink(target.gameObject);
            }
            var card = cards[shelves.IndexOf(target)];
            card.DOKill(true);
            card.DOPunchScale(Vector3.one * 0.08f, 0.3f, 6, 0.5f).SetUpdate(true).SetLink(gameObject);
            Refresh();
        }

        void Refresh()
        {
            if (warehouse == null) return;
            var cash = wallet.Cash.CurrentValue;
            for (var i = 0; i < cards.Count; i++)
            {
                if (shelves[i] == null) continue;
                var costs = CostsOf(shelves[i]);
                var card = cards[i];
                var stage = StageOf(shelves[i]);
                card.Find("Frame").GetComponent<Image>().color = stageColors[Mathf.Clamp(stage - 1, 0, stageColors.Length - 1)];
                var info = card.Find("Info").GetComponent<TMP_Text>();
                var buy = card.Find("Buy").GetComponent<Button>();
                var label = buy.GetComponentInChildren<TMP_Text>();
                var shelf = shelves[i] as Shelf;
                var seat = shelves[i] as RestSeat;
                card.Find("Owned").GetComponent<TMP_Text>().text = shelf != null ? $"{stage}단계 · 상자 {shelf.Count.CurrentValue}/{shelf.Capacity}" : $"{stage}단계";
                var prefix = shelf != null ? "상자" : "회복";
                string Value(int s) => shelf != null ? shelf.CapacityAt(s).ToString() : $"+{Mathf.RoundToInt(seat.BonusAt(s) * 100f)}%";
                if (stage >= MaxStageOf(shelves[i]))
                {
                    info.text = $"{prefix} {Value(stage)} (최대)";
                    label.text = "최대";
                    buy.interactable = false;
                    continue;
                }
                info.text = $"{prefix} {Value(stage)} → {Value(stage + 1)}";
                label.text = $"₩{costs[stage - 1]:N0}";
                buy.interactable = cash >= costs[stage - 1];
            }
        }
    }
}
