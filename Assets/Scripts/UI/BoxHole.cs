using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>화면을 덮는 판에 택배 상자 윤곽(육각형) 구멍을 낸다. 스프라이트 없이 정점으로 그린다 (<see cref="BoxWipe"/>).</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BoxHole : Graphic
    {
        [SerializeField, Tooltip("구멍 테두리 색")] Color lineColor = Color.black;

        const float Outside = 6000f; // 화면 밖까지
        static readonly Vector2[] Corners = { new(0f, 1f), new(0.935f, 0.548f), new(0.935f, -0.548f), new(0f, -1f), new(-0.935f, -0.548f), new(-0.935f, 0.548f) }; // Box.png의 윤곽과 같은 비율

        float radius, line;

        public void Set(float holeRadius, float lineWidth)
        {
            radius = holeRadius;
            line = lineWidth;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Ring(vh, radius, Outside, color);
            Ring(vh, Mathf.Max(0f, radius - line * 0.5f), radius + line * 0.5f, lineColor);
        }

        static void Ring(VertexHelper vh, float inner, float outer, Color32 tint)
        {
            var start = vh.currentVertCount;
            foreach (var corner in Corners)
            {
                vh.AddVert(corner * inner, tint, Vector2.zero);
                vh.AddVert(corner * outer, tint, Vector2.zero);
            }
            for (var i = 0; i < Corners.Length; i++)
            {
                int a = start + i * 2, b = start + (i + 1) % Corners.Length * 2;
                vh.AddTriangle(a, a + 1, b + 1);
                vh.AddTriangle(a, b + 1, b);
            }
        }
    }
}
