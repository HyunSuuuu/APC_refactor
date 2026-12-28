using System.Collections.Generic;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 구역 선 테두리 메시 (옛 `CastleDecor`, 2026-12-28 새 배치): 주요 건물의 본체 + 범위 둘레에 바닥 색 띠 하나 — 색 판은 깔지 않는다.
    /// 메시만 만든다 — 오브젝트는 <see cref="CenterArranger"/>가 들고 바꾼다.
    /// </summary>
    public static class ZoneFrames
    {
        /// <summary>건물 → 성 팔레트 색 번호 (`CastleBuilder.C`).</summary>
        public static int ColorOf(string id) => id switch
        {
            CenterMap.Sorter => 6, CenterMap.Rest => 13, CenterMap.Training => 7, CenterMap.Workshop => 3, CenterMap.Wrap => 11, CenterMap.Train => 4, _ => 8,
        };

        /// <summary>구역마다 띠 (x = 월드 x, y = 월드 z), 성 팔레트 UV.</summary>
        public static Mesh Build(IEnumerable<(Rect rect, int color)> zones)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            void Strip(float x0, float z0, float x1, float z1, int color)
            {
                var i = v.Count;
                v.Add(new Vector3(x0, 0f, z0)); v.Add(new Vector3(x0, 0f, z1)); v.Add(new Vector3(x1, 0f, z1)); v.Add(new Vector3(x1, 0f, z0));
                for (var k = 0; k < 4; k++) uv.Add(new Vector2((color % 4 + 0.5f) / 4f, (color / 4 + 0.5f) / 4f));
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            foreach (var (r, color) in zones)
            {
                const float w = 0.25f, corner = 2f; // 변은 가는 띠, 모서리는 굵게
                Strip(r.xMin, r.yMin, r.xMax, r.yMin + w, color);
                Strip(r.xMin, r.yMax - w, r.xMax, r.yMax, color);
                Strip(r.xMin, r.yMin, r.xMin + w, r.yMax, color);
                Strip(r.xMax - w, r.yMin, r.xMax, r.yMax, color);
                foreach (var x in new[] { r.xMin, r.xMax - corner })
                {
                    Strip(x, r.yMin, x + corner, r.yMin + w * 2f, color);
                    Strip(x, r.yMax - w * 2f, x + corner, r.yMax, color);
                }
                foreach (var z in new[] { r.yMin, r.yMax - corner })
                {
                    Strip(r.xMin, z, r.xMin + w * 2f, z + corner, color);
                    Strip(r.xMax - w * 2f, z, r.xMax, z + corner, color);
                }
            }
            var mesh = new Mesh { name = "ZoneFrames" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            var up = new Vector3[v.Count];
            System.Array.Fill(up, Vector3.up);
            mesh.SetNormals(up);
            mesh.SetTriangles(t, 0);
            return mesh;
        }
    }
}
