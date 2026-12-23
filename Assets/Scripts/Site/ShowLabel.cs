using TMPro;
using UnityEngine;
using UnityEngine.UI;
using APC.Visuals;

namespace APC.Site
{
    /// <summary>발표용 화면(`CannonShow` · `TeamShow`)의 둥근 이름표 · 말풍선 · 버튼을 코드로 만든다.</summary>
    static class ShowLabel
    {
        static readonly Color Line = new(0.24f, 0.16f, 0.1f);
        static TMP_FontAsset font;

        /// <summary>화면 크기 배율 — 세로 · 가로 화면 모두 짧은 쪽 900 기준.</summary>
        public static float Unit => Mathf.Min(Screen.width, Screen.height) / 900f;

        public static Canvas NewCanvas(Transform parent)
        {
            var go = new GameObject("Labels", typeof(Canvas), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            return canvas;
        }

        /// <summary>onClick이 있으면 버튼.</summary>
        public static RectTransform Create(Transform parent, string text, Color fill, Color ink, Vector2 size, float fontSize, UnityEngine.Events.UnityAction onClick = null)
        {
            var go = new GameObject(text, typeof(RectTransform), typeof(UIShape));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            var shape = go.GetComponent<UIShape>();
            shape.Setup(UIShape.Kind.RoundRect, fill, Line, 5f, 20f);
            if (onClick != null)
            {
                shape.raycastTarget = true;
                var button = go.AddComponent<Button>();
                button.targetGraphic = shape;
                button.onClick.AddListener(onClick);
            }
            if (font == null) font = System.Array.Find(Resources.FindObjectsOfTypeAll<TMP_FontAsset>(), f => f.name == "TmoneyRoundWindExtraBold SDF"); // 씬 UI가 이미 불러 둔 한글 폰트
            var label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(rect, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.sizeDelta = Vector2.zero;
            if (font != null) label.font = font;
            label.text = text;
            label.color = ink;
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return rect;
        }
    }
}
