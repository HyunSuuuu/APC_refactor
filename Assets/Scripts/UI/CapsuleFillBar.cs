using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 부모 Filled Image의 fillAmount를 폭으로 바꿔 보여 주는 캡슐 막대 (2026-12-02).
    /// Filled는 스프라이트를 늘린 뒤 잘라서 양 끝 반원이 찌그러지므로, 부모는 투명하게 두고 이 Sliced 캡슐의 폭을 바꾼다.
    /// 0보다 크면 폭은 최소 높이만큼 (반원 두 개가 겹친 원).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class CapsuleFillBar : MonoBehaviour
    {
        [SerializeField, Tooltip("fillAmount를 읽을 Image (보통 부모)")] Image source;
        [SerializeField] Image bar;

        RectTransform rect;
        RectTransform area;

        void Awake()
        {
            rect = (RectTransform)transform;
            area = source != null ? source.rectTransform : (RectTransform)transform.parent;
        }

        void LateUpdate()
        {
            if (source == null || area == null) return;
            var fill = Mathf.Clamp01(source.fillAmount);
            var height = area.rect.height;
            var width = fill <= 0f ? 0f : Mathf.Max(height, fill * area.rect.width);
            if (bar != null) bar.enabled = fill > 0f;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, 0f);
        }
    }
}
