using APC.Data;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.Staff
{
    /// <summary>조건 특성이 켜졌을 때 알바 머리 위 동그란 표시 (IdeaProposal 4.4 — 보이지 않으면 없는 것과 같다). 테두리 = 등급 색.</summary>
    public sealed class TraitBadge : MonoBehaviour
    {
        const float Lift = 2.75f; // 스트레스 게이지 위 `임시`

        Image rim;
        TMP_Text text;
        TraitDefinition shown;

        internal static TraitBadge Attach(StaffWorker worker)
        {
            var config = worker.database.Logistics;
            var go = new GameObject("TraitBadge", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(worker.transform, false);
            go.transform.localPosition = Vector3.up * Lift;
            go.transform.localScale = Vector3.one * 0.011f;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 11;
            var badge = go.AddComponent<TraitBadge>();
            badge.rim = Disc(go.transform, config.ScanRingSprite, 70f, Color.white);
            Disc(go.transform, config.ScanRingSprite, 56f, new Color(0.16f, 0.18f, 0.24f));
            badge.text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            badge.text.transform.SetParent(go.transform, false);
            if (config.ScanFont != null) badge.text.font = config.ScanFont;
            badge.text.fontSize = 34f;
            badge.text.color = Color.white;
            badge.text.alignment = TextAlignmentOptions.Center;
            badge.text.raycastTarget = false;
            badge.text.rectTransform.sizeDelta = new Vector2(70f, 70f);
            Visuals.Billboard.AddTo(go);
            go.SetActive(false);
            return badge;
        }

        static Image Disc(Transform parent, Sprite sprite, float size, Color color)
        {
            var image = new GameObject("Disc", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.sizeDelta = new Vector2(size, size);
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal void Show(TraitDefinition trait, Color grade)
        {
            if (trait == shown) return;
            shown = trait;
            gameObject.SetActive(trait != null);
            if (trait == null) return;
            rim.color = grade;
            text.text = trait.badge;
            transform.DOKill(true);
            transform.localScale = Vector3.one * 0.011f;
            transform.DOPunchScale(Vector3.one * 0.006f, 0.3f, 5, 0.5f).SetLink(gameObject);
        }
    }
}
