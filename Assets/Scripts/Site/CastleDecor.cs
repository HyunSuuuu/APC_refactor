using System.Collections.Generic;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 성 맵의 모습만 있는 것 (2026-12-23, 최종 형태 그림): 구역 테두리 띠 + 큰 냉장고 · 온장고의 작업장 땅. 교육장은 제 바닥이 있어 뺀다.
    /// R15: 메시만 만든다 — 오브젝트는 <see cref="CastleArranger"/>가 들고 바꾼다 (원본 정적 오브젝트 · SiteGrid · FullMap.Instance).
    /// </summary>
    public static class CastleDecor
    {
        // ── 구역 테두리: 건물 · 보관 묶음마다 바닥에 색 띠 하나 (메시 하나 · 재질 하나) ──

        /// <summary>구역 (가운데 x · z, 크기, 성 팔레트 색 번호).</summary>
        static IEnumerable<(Rect rect, int color)> Zones(int stage)
        {
            Rect? shelves = null;
            var spotSize = CastleStages.ShelfSpot(stage);
            foreach (var spot in CastleStages.Spots(stage))
            {
                if (spot.Id.StartsWith("Shelf")) // 붙어 있는 적재함은 한 구역
                {
                    var one = new Rect(new Vector2(spot.X, spot.Z) - spotSize * 0.5f, spotSize);
                    if (shelves is { } s && Mathf.Abs(s.center.x - spot.X) <= s.width && spot.Z > s.yMin - 6f) shelves = Rect.MinMaxRect(Mathf.Min(s.xMin, one.xMin), Mathf.Min(s.yMin, one.yMin), Mathf.Max(s.xMax, one.xMax), Mathf.Max(s.yMax, one.yMax));
                    else
                    {
                        if (shelves is { } done) yield return (done, 8);
                        shelves = one;
                    }
                    continue;
                }
                var color = spot.Id switch
                {
                    CastleStages.Sorter => 6, CastleStages.Rest => 13, CastleStages.Workshop => 3, _ => -1,
                };
                if (spot.Id == CastleStages.Train) yield return (new Rect(spot.X - 7f, spot.Z - 5.5f, 12f, 8.5f), 10); // 건물(4m) + 앞 발판 셋
                if (color >= 0) yield return (new Rect(spot.X - 6f, spot.Z - 6f, 12f, 12f), color);
            }
            if (shelves is { } last) yield return (last, 8);
        }

        /// <summary>그 단계 구역 테두리 띠 메시 하나 (성 팔레트 UV).</summary>
        public static Mesh FrameMesh(int stage)
        {
            var strips = new Strips();
            foreach (var (rect, color) in Zones(stage)) strips.Frame(rect, new Vector2((color % 4 + 0.5f) / 4f, (color / 4 + 0.5f) / 4f));
            return strips.Bake("ZoneFrames");
        }

        /// <summary>큰 냉장고 · 온장고의 작업장 땅 테두리 (건물 기준). 바닥은 안 칠한다 — 안쪽 선은 `StationWeb.DrawLines`.</summary>
        public static Mesh LandMesh(Rect land, Vector2 color)
        {
            var strips = new Strips();
            strips.Frame(land, color);
            return strips.Bake("WorkLand");
        }

        /// <summary>바닥에 까는 납작한 사각형 모음.</summary>
        sealed class Strips
        {
            readonly List<Vector3> v = new();
            readonly List<Vector2> uv = new();
            readonly List<int> t = new();

            void Add(float x0, float z0, float x1, float z1, Vector2 color)
            {
                var i = v.Count;
                v.Add(new Vector3(x0, 0f, z0)); v.Add(new Vector3(x0, 0f, z1)); v.Add(new Vector3(x1, 0f, z1)); v.Add(new Vector3(x1, 0f, z0));
                for (var k = 0; k < 4; k++) uv.Add(color);
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            /// <summary>변은 가는 띠, 모서리는 굵게.</summary>
            public void Frame(Rect r, Vector2 color)
            {
                const float w = 0.25f, corner = 2f;
                Add(r.xMin, r.yMin, r.xMax, r.yMin + w, color);
                Add(r.xMin, r.yMax - w, r.xMax, r.yMax, color);
                Add(r.xMin, r.yMin, r.xMin + w, r.yMax, color);
                Add(r.xMax - w, r.yMin, r.xMax, r.yMax, color);
                foreach (var x in new[] { r.xMin, r.xMax - corner })
                {
                    Add(x, r.yMin, x + corner, r.yMin + w * 2f, color);
                    Add(x, r.yMax - w * 2f, x + corner, r.yMax, color);
                }
                foreach (var z in new[] { r.yMin, r.yMax - corner })
                {
                    Add(r.xMin, z, r.xMin + w * 2f, z + corner, color);
                    Add(r.xMax - w * 2f, z, r.xMax, z + corner, color);
                }
            }

            public Mesh Bake(string name)
            {
                var mesh = new Mesh { name = name };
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
}
