using UnityEngine;
using UnityEngine.UI;
using APC.Visuals;

namespace APC.UI
{
    /// <summary>
    /// 선 두 개로 그리는 X ↔ 체크 아이콘 (설정 창 그림자 토글 · 닫기 버튼).
    /// <see cref="Morph"/> 0 = X, 1 = 체크. 좌표는 24×24 칸 기준(SVG와 같음)이고 RectTransform 크기에 맞춰 늘어난다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MorphIcon : MaskableGraphic
    {
        // SVG 좌표 (x1, y1, x2, y2), y는 아래로 증가
        static readonly Vector4 XLine1 = new(6.5f, 6.5f, 17.5f, 17.5f);
        static readonly Vector4 XLine2 = new(17.5f, 6.5f, 6.5f, 17.5f);
        static readonly Vector4 CheckLine1 = new(5f, 12.5f, 10f, 17.5f);
        static readonly Vector4 CheckLine2 = new(10f, 17.5f, 19f, 7.5f);
        static readonly Vector2[] points = new Vector2[2];

        [SerializeField, Range(0f, 1f), Tooltip("0 = X, 1 = 체크")] float morph = 1f;
        [SerializeField, Min(0f), Tooltip("선 두께 (24칸 기준)")] float strokeWidth = 3.2f;

        public float Morph
        {
            get => morph;
            set
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Approximately(morph, value)) return;
                morph = value;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float unit = Mathf.Min(r.width, r.height) / 24f;
            if (unit <= 0f) return;
            Vector2 origin = r.center + new Vector2(-12f, 12f) * unit; // SVG (0,0) = 왼쪽 위
            Color32 c = color;
            Line(vh, Vector4.Lerp(XLine1, CheckLine1, morph), origin, unit, c);
            Line(vh, Vector4.Lerp(XLine2, CheckLine2, morph), origin, unit, c);
        }

        void Line(VertexHelper vh, Vector4 l, Vector2 origin, float unit, Color32 c)
        {
            points[0] = origin + new Vector2(l.x, -l.y) * unit;
            points[1] = origin + new Vector2(l.z, -l.w) * unit;
            UIMesh.Stroke(vh, points, 2, strokeWidth * unit, c);
        }
    }
}
