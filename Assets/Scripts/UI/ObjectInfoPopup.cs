using APC.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 오브젝트 설명 팝업 (2026-12-28, UI 문서 34): 그림 → 정보 3줄 → 수량 → 가격 → 구매하기. 구매 페이지 카드가 연다.
    /// 건물 원형 메뉴(<see cref="BuildingMenu"/>)의 [정보]도 연다 — 파는 것이 아니면(`Buy` = null) 수량 · 가격 · 구매하기 없이 정보만.
    /// 수량은 남은 자리(최대 − 가진 수)까지, 가격은 하나마다 오르는 값을 더한 합계. 사면 닫히고 안내 메시지가 뜬다.
    /// </summary>
    public sealed class ObjectInfoPopup : MonoBehaviour
    {
        const float WindowSpace = 1320f; // 창 1240 + 위아래 여백
        const float SaleHeight = 1240f, InfoHeight = 840f;

        [SerializeField] RectTransform window;
        [SerializeField] Button close, minus, plus, buy;
        [SerializeField] Image icon;
        [SerializeField, Tooltip("파는 것일 때만 켜는 것 — 수량 · 가격 · 구매하기")] GameObject[] saleParts;
        [SerializeField] TMP_Text title, infoLabel, countLabel, priceLabel, buyLabel;

        [Inject] Wallet wallet;
        [Inject] LevelProgress level;
        [Inject] Toasts toasts;

        ShopItem item;
        int count;

        void Awake()
        {
            close.onClick.AddListener(() => gameObject.SetActive(false));
            minus.onClick.AddListener(() => Step(-1));
            plus.onClick.AddListener(() => Step(1));
            buy.onClick.AddListener(Buy);
        }

        void OnRectTransformDimensionsChange() => window.localScale = Vector3.one * Mathf.Min(1f, ((RectTransform)transform).rect.height / WindowSpace);

        public void Open(ShopItem shown)
        {
            item = shown;
            count = 1;
            gameObject.SetActive(true);
            title.text = item.Name;
            icon.sprite = item.Icon;
            icon.enabled = item.Icon != null;
            foreach (var part in saleParts) part.SetActive(item.Buy != null);
            window.sizeDelta = new Vector2(window.sizeDelta.x, item.Buy != null ? SaleHeight : InfoHeight);
            Refresh();
        }

        void Step(int by)
        {
            count += by;
            Refresh();
        }

        public void Refresh()
        {
            if (item.Buy == null)
            {
                infoLabel.text = $"크기: {item.Size}\n하는 일: {item.Description}\n단계: {item.Stage()}단계";
                return;
            }
            var owned = item.Owned();
            var left = item.Run != null ? 1 : item.Max() - owned; // 기찻길은 수량 없이 그린다
            count = Mathf.Clamp(count, 1, Mathf.Max(1, left));
            var total = item.Total(count);
            var locked = item.Lock?.Invoke(level.Level.CurrentValue);

            var first = item.Size == null ? $"가진 수: {owned} / {item.Max()}대" : $"크기: {item.Size}";
            infoLabel.text = $"{first}\n하는 일: {item.Description}\n단계: {item.Stage()}단계";
            countLabel.text = count.ToString();
            minus.interactable = count > 1;
            plus.interactable = locked == null && count < left;
            priceLabel.text = $"가격: {item.PriceText ?? total.ToString("N0")}";
            var block = locked ?? (left <= 0 ? "더 살 수 없어요" : item.Run == null && wallet.Cash.CurrentValue < total ? "돈이 부족해요" : null);
            buy.interactable = block == null;
            buyLabel.text = block ?? (item.Run != null ? "그리기" : "구매하기");
        }

        void Buy()
        {
            if (item.Run != null)
            {
                gameObject.SetActive(false);
                item.Run();
                return;
            }
            var bought = 0;
            for (var left = count; left > 0 && item.Buy(); left--) bought++; // 사는 동안 Refresh가 count를 줄일 수 있어 따로 센다
            if (bought == 0) return;
            gameObject.SetActive(false);
            toasts.Show(ToastKind.Info, $"{item.Name} {bought}{(item.Size == null ? "대" : "개")}를 샀어요 — {item.BoughtText}");
        }
    }
}
