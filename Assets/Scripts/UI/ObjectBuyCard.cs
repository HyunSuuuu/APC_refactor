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
            => price.text = level < item.UnlockLevel ? $"Lv.{item.UnlockLevel}에 열림" : item.Owned() >= item.Max() ? "최대" : item.Price(0).ToString("N0");
    }
}
