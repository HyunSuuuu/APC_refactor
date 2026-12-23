using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace APC.Visuals
{
    /// <summary>
    /// 전체 맵의 월드 표시 (2026-12-22 사용자: 맵 안 글자는 전부 아이콘으로): 작은 아이콘 + 게이지 바. 옛 글자(`CountLabel` 등) 자리에 붙고 그 글자는 끈다.
    /// R14: 게임 층(창고 · 상차 · 레일 자리)이 쓰므로 UI 어셈블리에서 Visuals로 옮겼다. 줌아웃 여부는 부르는 쪽이 넘긴다 (옛 CameraRig.Instance).
    /// 비면 안 보이고, 거의 찼으면(`warn`) 빨강 + 느낌표로 커진다. 줌아웃하면 경고만 남는다. 그림은 코드로 그린 한 장이라 모두 같은 재질을 쓴다.
    /// </summary>
    public sealed class StorageGauge : MonoBehaviour
    {
        public enum Icon { Box, Up, Down, Cold, Green, Truck, Rail, Warn }

        static readonly Color Ink = new(0.239f, 0.165f, 0.098f);
        static readonly Color Paper = new(1f, 0.98f, 0.93f);
        static readonly Color Fill = new(0.33f, 0.66f, 0.36f);
        static readonly Color Alert = new(0.93f, 0.26f, 0.2f);
        const float BarWidth = 1.5f, BarHeight = 0.3f, Edge = 0.07f; // m `임시`
        const int Order = 20;

        static Dictionary<Icon, UnityEngine.Sprite> icons;
        static UnityEngine.Sprite round;

        SpriteRenderer icon, back, fill, warnMark;
        Icon shown;
        Color tint = Color.white;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => (icons, round) = (null, null);

        /// <summary>label 자리에 만들고 글자는 끈다. label의 Billboard가 카메라를 보게 돌려 준다.</summary>
        public static StorageGauge Replace(TMP_Text label, Icon icon, Color tint)
        {
            label.enabled = false;
            var gauge = new GameObject("Gauge").AddComponent<StorageGauge>();
            gauge.transform.SetParent(label.transform, false);
            gauge.Build(icon, tint);
            return gauge;
        }

        void Build(Icon kind, Color color)
        {
            if (icons == null) Draw();
            shown = kind;
            tint = color;
            back = Part("Back", round, Ink, new Vector2(0.3f, 0f), 0);
            back.drawMode = SpriteDrawMode.Sliced;
            back.size = new Vector2(BarWidth + Edge * 2f, BarHeight + Edge * 2f);
            fill = Part("Fill", round, Fill, Vector2.zero, 1);
            fill.drawMode = SpriteDrawMode.Sliced;
            icon = Part("Icon", icons[kind], color, new Vector2(-BarWidth * 0.5f - 0.05f, 0.02f), 2);
            warnMark = Part("Warn", icons[Icon.Warn], Color.white, new Vector2(0.3f, 0.75f), 2);
            gameObject.SetActive(false);
        }

        SpriteRenderer Part(string partName, UnityEngine.Sprite sprite, Color color, Vector2 at, int order)
        {
            var part = new GameObject(partName).AddComponent<SpriteRenderer>();
            part.transform.SetParent(transform, false);
            part.transform.localPosition = at;
            part.sprite = sprite;
            part.color = color;
            part.sortingOrder = Order + order;
            return part;
        }

        /// <summary>찬 비율로 보인다. far = 줌아웃 중 (경고만 크게). alert = 막힌 색을 아이콘에 (분류기 입구, 없으면 null).</summary>
        public void Show(float ratio, bool warn, bool far, Color? alert = null)
        {
            gameObject.SetActive(warn || ratio > 0f && !far);
            if (!gameObject.activeSelf) return;
            var width = Mathf.Max(BarHeight, BarWidth * Mathf.Clamp01(ratio)); // 둥근 끝이 찌그러지지 않게
            fill.size = new Vector2(width, BarHeight);
            fill.transform.localPosition = new Vector3(0.3f - (BarWidth - width) * 0.5f, 0f, 0f);
            fill.color = warn ? Alert : Fill;
            icon.color = alert ?? tint;
            warnMark.gameObject.SetActive(warn);
            transform.localScale = Vector3.one * (far ? 2.2f : warn ? 1.25f : 1f);
        }

        public static Sprite Sprite(Icon kind)
        {
            if (icons == null) Draw();
            return icons[kind];
        }

        /// <summary>글자 하나를 같은 자리의 아이콘으로 바꾼다.</summary>
        public static void Swap(TMP_Text label, Icon kind, float size)
        {
            label.enabled = false;
            var one = new GameObject("Icon").AddComponent<SpriteRenderer>();
            one.transform.SetParent(label.transform, false);
            one.transform.localScale = Vector3.one * size;
            one.sprite = Sprite(kind);
            one.sortingOrder = Order;
        }

        /// <summary>같은 아이콘을 n개 늘어놓는다 (대기 트럭). 막대는 없다.</summary>
        public static GameObject Row(Transform parent, Vector3 localPosition, Icon kind, int max)
        {
            if (icons == null) Draw();
            var row = new GameObject("IconRow");
            row.transform.SetParent(parent, false);
            row.transform.localPosition = localPosition;
            for (var i = 0; i < max; i++)
            {
                var one = new GameObject("Icon").AddComponent<SpriteRenderer>();
                one.transform.SetParent(row.transform, false);
                one.sprite = icons[kind];
                one.sortingOrder = Order;
            }
            row.AddComponent<Billboard>();
            return row;
        }

        public static void SetRow(GameObject row, int count)
        {
            var n = Mathf.Min(count, row.transform.childCount);
            row.SetActive(n > 0);
            for (var i = 0; i < row.transform.childCount; i++)
            {
                var one = row.transform.GetChild(i);
                one.gameObject.SetActive(i < n);
                one.localPosition = new Vector3((i - (n - 1) * 0.5f) * 0.95f, 0f, 0f);
            }
        }

        // ── 그림 (한 장에 모두) ───────────────────────────────

        const int Size = 64;

        static void Draw()
        {
            var kinds = (Icon[])System.Enum.GetValues(typeof(Icon));
            var texture = new Texture2D(Size * (kinds.Length + 1), Size, TextureFormat.RGBA32, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "GaugeIcons" };
            var pixels = new Color[texture.width * Size];
            const int sub = 3; // 3 × 3 표본으로 가장자리를 부드럽게
            for (var k = 0; k <= kinds.Length; k++)
            for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
            {
                var sum = Color.clear;
                for (var s = 0; s < sub * sub; s++)
                {
                    var p = new Vector2((x + (s % sub + 0.5f) / sub) / Size * 2f - 1f, (y + (s / sub + 0.5f) / sub) / Size * 2f - 1f);
                    var c = k < kinds.Length ? Pixel(kinds[k], p) : p.sqrMagnitude < 0.9f ? Color.white : Color.clear;
                    sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                }
                pixels[y * texture.width + k * Size + x] = sum.a > 0f ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a / (sub * sub)) : Color.clear;
            }
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            icons = new Dictionary<Icon, UnityEngine.Sprite>();
            for (var k = 0; k < kinds.Length; k++) icons[kinds[k]] = UnityEngine.Sprite.Create(texture, new Rect(k * Size, 0, Size, Size), Vector2.one * 0.5f, Size / 0.85f);
            round = UnityEngine.Sprite.Create(texture, new Rect(kinds.Length * Size, 0, Size, Size), Vector2.one * 0.5f, Size / BarHeight, 0, SpriteMeshType.FullRect, Vector4.one * (Size / 2 - 1));
        }

        static bool In(Vector2 p, float x0, float y0, float x1, float y1) => p.x > x0 && p.x < x1 && p.y > y0 && p.y < y1;

        /// <summary>p = 칸 안 자리 (−1 ~ 1). 흰 곳만 `tint`로 물든다.</summary>
        static Color Pixel(Icon kind, Vector2 p)
        {
            switch (kind)
            {
                case Icon.Box: // 테이프 두른 상자 — 색 = 품목
                    if (!In(p, -0.85f, -0.75f, 0.85f, 0.75f)) return Color.clear;
                    if (!In(p, -0.7f, -0.6f, 0.7f, 0.6f) || Mathf.Abs(p.x) > 0.18f && Mathf.Abs(p.y - 0.2f) < 0.06f) return Ink;
                    return Mathf.Abs(p.x) < 0.18f && p.y > -0.1f ? Paper : Color.white;
                case Icon.Truck:
                    if (((p - new Vector2(-0.45f, -0.5f)).sqrMagnitude < 0.05f) || (p - new Vector2(0.5f, -0.5f)).sqrMagnitude < 0.05f) return Ink;
                    if (!In(p, -0.95f, -0.5f, 0.35f, 0.6f) && !In(p, 0.25f, -0.5f, 0.95f, 0.25f)) return Color.clear;
                    if (In(p, -0.83f, -0.38f, 0.23f, 0.48f)) return new Color(1f, 0.78f, 0.25f);
                    return In(p, 0.47f, -0.1f, 0.83f, 0.13f) ? new Color(0.6f, 0.85f, 1f) : In(p, 0.37f, -0.38f, 0.83f, 0.13f) ? Paper : Ink;
                case Icon.Warn:
                    if (p.sqrMagnitude > 0.9f) return Color.clear;
                    if (p.sqrMagnitude > 0.68f) return Paper;
                    return Mathf.Abs(p.x) < 0.14f && (p.y > -0.12f && p.y < 0.55f || p.y > -0.5f && p.y < -0.26f) ? Paper : Alert;
            }
            // 둥근 배지 + 흰 그림
            if (p.sqrMagnitude > 0.9f) return Color.clear;
            if (p.sqrMagnitude > 0.68f) return Ink;
            var a = Mathf.Abs(p.x);
            switch (kind)
            {
                case Icon.Up:
                case Icon.Down:
                    var y = kind == Icon.Up ? p.y : -p.y;
                    var arrow = a < 0.15f && y > -0.5f && y < 0.2f || y > 0f && y < 0.55f && a < (0.55f - y) * 0.85f;
                    return arrow ? Paper : kind == Icon.Up ? new Color(0.95f, 0.55f, 0.15f) : new Color(0.25f, 0.5f, 0.85f);
                case Icon.Rail: // 레일 두 줄 + 침목
                    var rail = Mathf.Abs(a - 0.27f) < 0.07f && Mathf.Abs(p.y) < 0.6f;
                    var tie = a < 0.45f && Mathf.Abs(p.y) < 0.55f && Mathf.Abs(Mathf.Repeat(p.y + 0.15f, 0.3f) - 0.15f) < 0.06f;
                    return rail || tie ? Paper : new Color(0.85f, 0.4f, 0.25f);
                case Icon.Cold: // 눈송이
                    for (var i = 0; i < 3; i++)
                    {
                        var angle = i * Mathf.PI / 3f + Mathf.PI / 2f;
                        if (Mathf.Abs(p.x * Mathf.Sin(angle) - p.y * Mathf.Cos(angle)) < 0.09f && p.sqrMagnitude < 0.38f) return Paper;
                    }
                    return new Color(0.3f, 0.65f, 0.9f);
                default: // 잎
                    var leaf = (p - new Vector2(0.32f, -0.32f)).sqrMagnitude < 0.55f && (p - new Vector2(-0.32f, 0.32f)).sqrMagnitude < 0.55f;
                    return leaf && Mathf.Abs(p.x - p.y) > 0.07f ? Paper : new Color(0.3f, 0.65f, 0.3f);
            }
        }
    }
}
