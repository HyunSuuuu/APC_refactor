using System;
using System.Collections.Generic;
using APC.Visuals;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>아이디어 시연 화면(`IdeaHud`) 부품: 둥근 카드 · 글자 · 버튼을 코드로 만든다. 색은 기존 HUD(크림 · 남색 · 청록)에 맞춤.</summary>
    static class IdeaUi
    {
        public static readonly Color Ink = new Color32(74, 58, 66, 255);
        public static readonly Color Dim = new Color32(140, 124, 128, 255);
        public static readonly Color Paper = new Color32(255, 250, 238, 250);
        public static readonly Color Card = new Color32(255, 240, 216, 255);
        public static readonly Color Line = new Color32(226, 204, 172, 255);
        public static readonly Color Teal = new Color32(40, 140, 142, 255);
        public static readonly Color Navy = new Color32(52, 74, 122, 255);
        public static readonly Color Orange = new Color32(232, 112, 48, 255);
        public static readonly Color Red = new Color32(214, 70, 66, 255);
        public static readonly Color Grey = new Color32(196, 188, 184, 255);
        public static readonly Color Good = new Color32(46, 140, 84, 255);

        public static TMP_FontAsset Title, Body;

        public static RectTransform Rect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static UIShape Shape(RectTransform rect, Color fill, float radius = 18f, Color outline = default, float width = 0f, bool blocks = false)
        {
            var shape = rect.gameObject.AddComponent<UIShape>();
            shape.Setup(UIShape.Kind.RoundRect, fill, outline, width, radius);
            shape.raycastTarget = blocks;
            return shape;
        }

        public static TMP_Text Text(Transform parent, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left, bool bold = false)
        {
            var rect = Rect("Text", parent);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = bold && Title != null ? Title : Body;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }

        public static Image Picture(Transform parent, Sprite sprite, float size)
        {
            var image = Rect("Icon", parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.enabled = sprite != null;
            image.preserveAspect = true;
            image.raycastTarget = false;
            Size(image, size, size);
            return image;
        }

        public static Button Button(Transform parent, string text, Color fill, UnityAction action, float height = 62f, float width = -1f, float size = 26f, bool on = true)
        {
            var rect = Rect("Button", parent);
            var shape = Shape(rect, on ? fill : Grey, 16f, blocks: true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = shape;
            button.interactable = on;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() =>
            {
                rect.DOKill(true);
                rect.DOPunchScale(Vector3.one * -0.06f, 0.18f, 6, 0.6f).SetUpdate(true).SetLink(rect.gameObject);
                action();
            });
            var label = Text(rect, text, size, Color.white, TextAlignmentOptions.Center, true);
            Stretch(label.rectTransform, 8f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = size;
            Size(rect.gameObject.AddComponent<LayoutElement>(), width, height);
            return button;
        }

        public static void Stretch(RectTransform rect, float margin = 0f)
        {
            (rect.anchorMin, rect.anchorMax) = (Vector2.zero, Vector2.one);
            (rect.offsetMin, rect.offsetMax) = (Vector2.one * margin, Vector2.one * -margin);
        }

        public static void Size(Component target, float width, float height)
        {
            var element = target.TryGetComponent<LayoutElement>(out var found) ? found : target.gameObject.AddComponent<LayoutElement>();
            Size(element, width, height);
        }

        static void Size(LayoutElement element, float width, float height)
        {
            if (width > 0f) (element.minWidth, element.preferredWidth, element.flexibleWidth) = (width, width, 0f);
            else element.flexibleWidth = 1f;
            if (height > 0f) (element.minHeight, element.preferredHeight) = (height, height);
        }

        /// <summary>가로줄: 자식이 왼쪽부터.</summary>
        public static RectTransform Row(Transform parent, float gap = 10f, float height = -1f, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var rect = Rect("Row", parent);
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            Setup(layout, gap, align);
            if (height > 0f) Size(rect, -1f, height);
            return rect;
        }

        /// <summary>세로로 쌓이는 카드 (높이는 내용만큼).</summary>
        public static RectTransform Stack(Transform parent, Color? fill = null, float padding = 16f, float gap = 8f, float radius = 18f)
        {
            var rect = Rect("Stack", parent);
            if (fill is { } color) Shape(rect, color, radius);
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            Setup(layout, gap, TextAnchor.UpperLeft);
            var p = Mathf.RoundToInt(padding);
            layout.padding = new RectOffset(p, p, p, p);
            return rect;
        }

        static void Setup(HorizontalOrVerticalLayoutGroup layout, float gap, TextAnchor align)
        {
            layout.spacing = gap;
            layout.childAlignment = align;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout is VerticalLayoutGroup;
            layout.childForceExpandHeight = false;
        }

        /// <summary>둥근 표시 조각 (특성 · 등급).</summary>
        public static RectTransform Chip(Transform parent, string text, Color fill, Color ink, float size = 20f, Color? rim = null)
        {
            var rect = Rect("Chip", parent);
            Shape(rect, fill, 14f, rim ?? fill, rim != null ? 3f : 0f);
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            Setup(layout, 0f, TextAnchor.MiddleCenter);
            layout.padding = new RectOffset(12, 12, 5, 5);
            var label = Text(rect, text, size, ink, TextAlignmentOptions.Center, true);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return rect;
        }

        public static void Clear(Transform parent)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }
    }

    /// <summary>자주 바뀌는 글자(남은 시간 · 진행)를 화면을 다시 짓지 않고 갱신한다.</summary>
    sealed class LiveTexts
    {
        readonly List<(TMP_Text label, Func<string> text)> items = new();

        public void Clear() => items.Clear();
        public void Add(TMP_Text label, Func<string> text)
        {
            label.text = text();
            items.Add((label, text));
        }

        public void Refresh()
        {
            foreach (var (label, text) in items)
            {
                if (label == null) continue;
                var value = text();
                if (label.text != value) label.text = value;
            }
        }
    }
}
