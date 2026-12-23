using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.Logistics
{
    /// <summary>
    /// 상차 트럭 위 주문 말풍선 (2026-12-11 사용자 — 시안 A `말풍선 칩`, 옛 글자 `빨강 5/8 ■■□`):
    /// 흰 말풍선(갈색 테두리 · 아래 꼬리) 안에 색 상자 아이콘 + 큰 숫자 `실은 / 필요` + 둥근 막대. 다 차면 초록.
    /// 월드 캔버스(1 단위 = 2cm)를 코드로 만든다 — 둥근 그림도 코드(9-slice). 카메라를 향하게 `Billboard`.
    /// </summary>
    public sealed class OrderBubble : MonoBehaviour
    {
        static readonly Color Ink = new(0.239f, 0.165f, 0.098f);      // #3d2a19
        static readonly Color SubInk = new(0.42f, 0.33f, 0.25f);       // #6b5440
        static readonly Color BarBack = new(0.918f, 0.875f, 0.792f);   // #eadfca
        static readonly Color DoneGreen = new(0.247f, 0.604f, 0.290f); // #3f9a4a
        static readonly string CountFormat = CountFormatOf(Ink), DoneFormat = CountFormatOf(DoneGreen); // TMP SetText 형식: {0} = 실은 수, {1} = 필요 수
        static string CountFormatOf(Color loadedColor) => $"<color=#{ColorUtility.ToHtmlStringRGB(loadedColor)}>{{0}}</color><size=60%><color=#{ColorUtility.ToHtmlStringRGB(SubInk)}> / {{1}}</color></size>";
        const float BarWidth = 200f, BarHeight = 16f;
        const float SpriteRadius = 18f; // RoundedSprite 모서리 반지름 (px)

        static Sprite framed, plain, tail;

        Canvas canvas;
        RectTransform body, barFill;
        Image icon;
        TMP_Text count;

        public Canvas Canvas => canvas;

        /// <summary>parent 아래 localPosition 자리에 만든다 (옛 OrderLabel 자리). iconOnly = 글자 없이 아이콘 + 막대 (전체 맵).</summary>
        public static OrderBubble Create(Transform parent, Vector3 localPosition, TMP_FontAsset font, bool iconOnly = false)
        {
            var go = new GameObject("OrderBubble", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localPosition = localPosition;
            rt.localScale = Vector3.one * 0.02f; // 5.2m × 2.6m (`임시`)
            rt.sizeDelta = new Vector2(260f, 130f);
            var bubble = go.AddComponent<OrderBubble>();
            bubble.Build(font, iconOnly);
            Visuals.Billboard.AddTo(go).PullToCamera = 8f; // 상차 문 벽에 가리지 않게 카메라 쪽으로 당김 (정사영이라 크기 그대로, `임시`)
            return bubble;
        }

        void Build(TMP_FontAsset font, bool iconOnly)
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            framed ??= RoundedSprite(true, false);
            plain ??= RoundedSprite(false, false);
            tail ??= RoundedSprite(true, true);

            body = NewImage("Body", transform, framed, Color.white, new Vector2(250f, 104f), new Vector2(0f, 14f));
            body.GetComponent<Image>().type = Image.Type.Sliced;
            var t = NewImage("Tail", transform, tail, Color.white, new Vector2(28f, 28f), new Vector2(0f, -38f));
            t.localRotation = Quaternion.Euler(0f, 0f, -45f);

            var iconRt = NewImage("Icon", body, framed, Color.white, new Vector2(46f, 40f), new Vector2(-78f, 14f));
            icon = iconRt.GetComponent<Image>();
            icon.type = Image.Type.Sliced;

            var label = new GameObject("Count", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(body, false);
            label.rectTransform.sizeDelta = new Vector2(150f, 60f);
            label.rectTransform.anchoredPosition = new Vector2(30f, 16f);
            label.font = font;
            label.fontSize = 56f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true; // `20 / 20`처럼 자리가 늘면 줄인다
            label.fontSizeMin = 30f;
            label.fontSizeMax = 56f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Ink;
            label.raycastTarget = false;
            count = label;

            if (iconOnly) // 전체 맵은 글자 없이 상자 아이콘 + 막대 (2026-12-22 사용자)
            {
                label.enabled = false;
                body.sizeDelta = new Vector2(BarWidth + 40f, 104f);
                iconRt.anchoredPosition = new Vector2(0f, 14f);
                iconRt.sizeDelta = new Vector2(62f, 50f);
            }

            var back = NewImage("Bar", body, plain, BarBack, new Vector2(BarWidth, BarHeight), new Vector2(0f, -28f));
            Capsule(back);
            barFill = NewImage("Fill", back, plain, Color.white, new Vector2(BarWidth, BarHeight), Vector2.zero);
            Capsule(barFill);
            barFill.anchorMin = barFill.anchorMax = new Vector2(0f, 0.5f);
            barFill.pivot = new Vector2(0f, 0.5f);
        }

        /// <summary>실은 수 · 필요 수 · 색. 다 실었으면 초록.</summary>
        public void Set(int loaded, int total, Color color)
        {
            var done = loaded >= total;
            var tint = done ? DoneGreen : color;
            icon.color = tint;
            count.SetText(done ? DoneFormat : CountFormat, loaded, total); // R10-1: 색 문자열 · 보간을 실을 때마다 만들지 않음
            var w = total > 0 ? BarWidth * Mathf.Clamp01((float)loaded / total) : 0f;
            barFill.gameObject.SetActive(w > 0.5f);
            barFill.sizeDelta = new Vector2(Mathf.Max(w, BarHeight), barFill.sizeDelta.y); // 둥근 끝이 찌그러지지 않게 최소 높이만큼
            barFill.GetComponent<Image>().color = tint;
        }

        // 9-slice 모서리 = 높이 절반 — 가로 · 세로 반지름이 같아 양 끝이 높이를 지름으로 한 반원 (안 그러면 세로만 줄어 끝이 옆으로 늘어난 타원)
        static void Capsule(RectTransform rt)
        {
            var image = rt.GetComponent<Image>();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = SpriteRadius / (BarHeight * 0.5f);
        }

        public void Punch()
        {
            transform.DOKill(true);
            transform.DOPunchScale(Vector3.one * 0.004f, 0.2f, 6, 0.5f); // 크기 0.02의 20%
        }

        static RectTransform NewImage(string name, Transform parent, Sprite sprite, Color color, Vector2 size, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            rt.anchoredPosition = position;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return rt;
        }

        /// <summary>
        /// 흰 둥근 사각형 (9-slice). border = 갈색 테두리. tailEdges = 오른쪽 · 아래 변에만 테두리, 모서리 안 둥금 (45° 돌려 말풍선 꼬리).
        /// 색은 Image.color가 곱해진다 — 흰 칸만 물들고 테두리는 어두운 채.
        /// </summary>
        static Sprite RoundedSprite(bool border, bool tailEdges)
        {
            const int size = 64, radius = 18, line = 5;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            var ink = (Color32)Ink;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                float alpha, edge;
                if (tailEdges)
                {
                    alpha = 1f;
                    edge = Mathf.Min(size - 1 - x, y); // 오른쪽 · 아래 변까지 거리
                }
                else
                {
                    var cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    var cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    alpha = Mathf.Clamp01(radius - d + 0.5f);
                    edge = radius - d;
                }
                var c = border && edge < line ? ink : new Color32(255, 255, 255, 255);
                c.a = (byte)(alpha * 255);
                pixels[y * size + x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            var b = tailEdges ? 0f : radius;
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }
    }
}
