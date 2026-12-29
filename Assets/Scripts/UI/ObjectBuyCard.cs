using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>오브젝트 구매 페이지의 카드 한 장 (UI 문서 33): 그림 · 이름 · 가격 캡슐. 카드 전체가 버튼.</summary>
    public sealed class ObjectBuyCard : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] Image icon;
        [SerializeField] TMP_Text nameLabel;
        [SerializeField] TMP_Text price;
        [SerializeField, Tooltip("잠겼을 때는 숨기고 까닭을 캡슐 가득 쓴다")] GameObject coin;

        ShopItem item;

        public void Show(ShopItem shown, Action<ShopItem> open)
        {
            item = shown;
            icon.sprite = item.Icon;
            icon.enabled = item.Icon != null;
            nameLabel.text = item.Name;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => open(item));
        }

        public void Refresh(int level)
        {
            var locked = item.Lock?.Invoke(level);
            coin.SetActive(locked == null);
            price.margin = locked == null ? Vector4.zero : new Vector4(-64f, 0f, -8f, 0f);
            price.text = locked ?? (item.Owned() >= item.Max() ? "최대" : item.PriceText ?? item.Price(0).ToString("N0"));
        }
    }
}
