using System.Collections.Generic;
using UnityEngine;

namespace APC.Interaction
{
    /// <summary>
    /// 바닥 사각 표시 (옅은 칠 + 진한 테두리, 2026-12-14 사용자) — 선반 상호작용 자리(ShelfZone) · 알바를 끄는 동안 놓을 수 있는 자리(StaffDragger).
    /// 재질은 배치 격자와 같은 `BeltOverlayMaterial`(정점 색 · 반투명). 사각형은 부모 로컬 XZ.
    /// </summary>
    public sealed class FloorMarks : MonoBehaviour
    {
        const float Height = 0.06f;
        const float Border = 0.14f;    // 테두리 두께 (m) `임시`

        readonly List<Vector3> verts = new();
        readonly List<Color> colors = new();
        readonly List<int> tris = new();
        Mesh mesh;
        Renderer view;
        Transform near; // 성 맵: 자리 표시는 플레이어가 가까울 때만 — 선반 36개에 늘 떠 있으면 바닥이 어지럽다 (원본 2026-12-23 · 이 사본은 정적 찾기 대신 부르는 쪽이 플레이어를 넘긴다)
        const float NearDistance = 6f; // `임시`
        static readonly Color NearColor = new Color32(40, 128, 130, 255); // 흰 바닥에서 보이게

        void Update()
        {
            if (near == null) return;
            view.enabled = (near.position - transform.position).sqrMagnitude < NearDistance * NearDistance;
        }

        public static FloorMarks Create(Transform parent, Material overlay, bool bottom = false, Transform nearTo = null) // R2-5: 재질(LogisticsConfig.BeltOverlayMaterial)을 인자로 · R14: bottom = 전체 맵 (옛 FullMap.Instance) · nearTo = 성 맵에서 가까울 때만 보일 기준(플레이어)
        {
            var go = new GameObject(nameof(FloorMarks));
            go.transform.SetParent(parent, false);
            var marks = go.AddComponent<FloorMarks>();
            marks.mesh = new Mesh { name = nameof(FloorMarks) };
            marks.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = marks.mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = overlay;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (bottom) renderer.sortingOrder = -1; // 바닥에 붙어 늘 맨 아래 — 알바 먼지와 거리순으로 번갈아 그려져 SetPass가 두 배가 되던 것
            marks.view = renderer;
            if (nearTo != null && parent.GetComponent<InteractionZone>() != null) marks.near = nearTo;
            return marks;
        }

        void OnDestroy() => Destroy(mesh);

        public void Clear()
        {
            verts.Clear();
            colors.Clear();
            tris.Clear();
        }

        /// <param name="fillAlpha">안쪽 칠 진하기 (0~1).</param>
        public void Add(Rect rect, Color color, float fillAlpha)
        {
            const float b = Border;
            if (near != null) (color, fillAlpha) = (NearColor, 0.12f);
            var fill = new Color(color.r, color.g, color.b, fillAlpha);
            Quad(rect.xMin + b, rect.yMin + b, rect.xMax - b, rect.yMax - b, fill);
            Quad(rect.xMin, rect.yMin, rect.xMax, rect.yMin + b, color);
            Quad(rect.xMin, rect.yMax - b, rect.xMax, rect.yMax, color);
            Quad(rect.xMin, rect.yMin + b, rect.xMin + b, rect.yMax - b, color);
            Quad(rect.xMax - b, rect.yMin + b, rect.xMax, rect.yMax - b, color);
        }

        /// <summary>지금까지 Add한 것을 그린다.</summary>
        public void Apply()
        {
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
        }

        void Quad(float x0, float z0, float x1, float z1, Color color)
        {
            var i = verts.Count;
            verts.Add(new Vector3(x0, Height, z0));
            verts.Add(new Vector3(x0, Height, z1));
            verts.Add(new Vector3(x1, Height, z1));
            verts.Add(new Vector3(x1, Height, z0));
            for (var n = 0; n < 4; n++) colors.Add(color);
            tris.Add(i);
            tris.Add(i + 1);
            tris.Add(i + 2);
            tris.Add(i);
            tris.Add(i + 2);
            tris.Add(i + 3);
        }
    }
}
