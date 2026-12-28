using APC.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>코드로 짓는 새 물류센터 창(`CenterDialogs` · `BuildingMenu`)이 함께 쓰는 조각 — 명찰 시트(`StaffInfoSheet`)와 같은 색 · 글꼴.</summary>
    static class UiKit
    {
        public static readonly Color Brown = new Color32(0x4A, 0x37, 0x28, 255), Cream = new Color32(0xFA, 0xF5, 0xEC, 255), SubText = new Color32(0x8A, 0x70, 0x58, 255),
            Green = new Color32(0x5F, 0x9E, 0x4A, 255), Grey = new Color32(0xB9, 0xAD, 0x9E, 255), Red = new Color32(0xC8, 0x37, 0x2D, 255), Orange = new Color32(0xE8, 0x8A, 0x2E, 255);

        static TMP_FontAsset font;

        /// <summary>씬 UI가 이미 불러 둔 굵은 한글 글꼴 (토스트 · 명찰 시트와 같음).</summary>
        static TMP_FontAsset Font => font != null ? font : font = System.Array.Find(Resources.FindObjectsOfTypeAll<TMP_FontAsset>(), f => f.name == "TmoneyRoundWindExtraBold SDF");

        /// <summary>화면 위 캔버스 + T. 가로 · 세로 기준 해상도는 HUD와 같이 바뀐다.</summary>
        public static T Screen<T>(int order) where T : Component
        {
            var root = new GameObject(typeof(T).Name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            root.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            root.AddComponent<OrientationCanvasScaler>();
            return root.AddComponent<T>();
        }

        public static RectTransform Node(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static UIShape Shape(string name, Transform parent, Color fill, float radius, Color outline = default, float outlineWidth = 0f, UIShape.Kind kind = UIShape.Kind.RoundRect)
        {
            var shape = Node(name, parent).gameObject.AddComponent<UIShape>();
            shape.Setup(kind, fill, outline, outlineWidth, radius);
            return shape;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center, bool wrap = false)
        {
            var text = Node(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            if (Font != null) text.font = Font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>글자 바깥으로만 두르는 갈색 외곽선 — `outlineWidth`만 키우면 절반이 글자 안쪽을 먹어 뭉개진다.</summary>
        public static void Outline(TMP_Text text, float width)
        {
            text.outlineColor = Brown;
            text.outlineWidth = width;
            text.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, width);
            text.UpdateMeshPadding();
        }

        /// <summary>둥근 단추 + 가운데 글.</summary>
        public static Button Button(string name, Transform parent, Color fill, float textSize, out TextMeshProUGUI label)
        {
            var shape = Shape(name, parent, fill, 26f, Brown, 5f);
            shape.raycastTarget = true;
            var button = shape.gameObject.AddComponent<Button>();
            button.targetGraphic = shape;
            label = Text("Label", shape.transform, textSize, Cream);
            Fill(label.rectTransform);
            return button;
        }

        public static void Fill(RectTransform rect, float inset = 0f)
        {
            (rect.anchorMin, rect.anchorMax) = (Vector2.zero, Vector2.one);
            (rect.offsetMin, rect.offsetMax) = (Vector2.one * inset, Vector2.one * -inset);
        }

        /// <summary>부모의 anchor 점(0 ~ 1)에서 (x, y)만큼 떨어진 자리에 가운데를 둔다.</summary>
        public static void Put(RectTransform rect, Vector2 anchor, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
