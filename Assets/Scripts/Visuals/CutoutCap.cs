using System.Collections.Generic;
using APC.Site;
using TMPro;
using UnityEngine;

namespace APC.Visuals
{
    /// <summary>
    /// 컷아웃으로 잘린 면을 채우는 판 (GDD 3.3 "속이 찬 모습", 2026-12-30): 건물을 남기는 밑동 높이에서 수평으로 자른 단면을 그 건물 색으로 칠한다.
    /// 한 건물의 조각(몸체 · 문)을 같이 잘라야 둘레가 닫힌다. 건물마다 처음 뚫릴 때 한 번 만들고 뚫린 동안만 켠다 (`WallCutout.UpdateCaps`).
    /// 모델에 Read/Write가 꺼져 있으면 그 조각은 빠진다.
    /// </summary>
    // shortcut: 만든 뒤 밑동 모양이 바뀌어도 처음 단면 그대로, 단계마다 밑동이 달라지는 건물이 생기면 다시 만든다
    public sealed class CutoutCap : MonoBehaviour
    {
        const float Row = 0.05f;  // 단면을 채우는 줄 폭 (m)
        const float Below = 0.005f; // 밑동 높이보다 이만큼 아래 — 같은 높이면 구멍에 같이 잘린다

        Mesh mesh;

        void OnDestroy() => Destroy(mesh);

        /// <summary>그 건물의 단면 판. 채울 것이 없으면 null.</summary>
        internal static MeshRenderer Create(PlacedObject building, float height)
        {
            var parts = new List<(Mesh mesh, Matrix4x4 at)>();
            var renderers = new List<MeshRenderer>();
            var toLocal = building.transform.worldToLocalMatrix;
            foreach (var r in building.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.bounds.min.y >= height || r.bounds.max.y <= height || r.TryGetComponent<TMP_Text>(out _)) continue;
                if (!r.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
                parts.Add((filter.sharedMesh, toLocal * r.transform.localToWorldMatrix));
                renderers.Add(r);
            }
            var mesh = Slice(parts, height - Below - building.transform.position.y, out var part, out var submesh);
            if (mesh == null) return null;

            var go = new GameObject(nameof(CutoutCap), typeof(MeshFilter), typeof(MeshRenderer), typeof(CutoutCap));
            go.transform.SetParent(building.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = go.GetComponent<CutoutCap>().mesh = mesh;
            var cap = go.GetComponent<MeshRenderer>();
            cap.sharedMaterial = WallCutout.OriginalOf(renderers[part], submesh);
            cap.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return cap;
        }

        /// <summary>메시들을 y = height에서 자른 단면 (윗면 판). part · submesh = 색을 가져온 가장 긴 벽.</summary>
        public static Mesh Slice(IReadOnlyList<(Mesh mesh, Matrix4x4 at)> parts, float height, out int part, out int submesh)
        {
            (part, submesh) = (0, 0);
            var walls = new List<(Vector2 a, Vector2 b, Vector2 outward)>(); // 자른 선 (x, z)
            var color = Vector2.zero;
            var longest = 0f;
            for (var p = 0; p < parts.Count; p++)
            {
                var (mesh, at) = parts[p];
                var vertices = mesh.vertices;
                var uvs = mesh.uv;
                for (var i = 0; i < vertices.Length; i++) vertices[i] = at.MultiplyPoint3x4(vertices[i]);
                var flip = at.determinant < 0f ? -1f : 1f; // 뒤집힌 크기면 면 방향도 반대
                for (var s = 0; s < mesh.subMeshCount; s++)
                {
                    var triangles = mesh.GetTriangles(s);
                    for (var i = 0; i < triangles.Length; i += 3)
                    {
                        var found = 0;
                        Vector2 a = default, b = default, uv = default;
                        for (var e = 0; e < 3; e++)
                        {
                            int from = triangles[i + e], to = triangles[i + (e + 1) % 3];
                            Vector3 v = vertices[from], w = vertices[to];
                            if (v.y > height == w.y > height) continue;
                            var t = (height - v.y) / (w.y - v.y);
                            var point = Vector3.Lerp(v, w, t);
                            if (found++ == 0)
                            {
                                a = new Vector2(point.x, point.z);
                                if (uvs.Length > 0) uv = Vector2.Lerp(uvs[from], uvs[to], t);
                            }
                            else b = new Vector2(point.x, point.z);
                        }
                        if (found < 2) continue;
                        var normal = Vector3.Cross(vertices[triangles[i + 1]] - vertices[triangles[i]], vertices[triangles[i + 2]] - vertices[triangles[i]]) * flip;
                        walls.Add((a, b, new Vector2(normal.x, normal.z)));
                        var length = (b - a).sqrMagnitude;
                        if (length <= longest) continue;
                        longest = length;
                        (part, submesh, color) = (p, s, uv);
                    }
                }
            }
            if (walls.Count == 0) return null;

            // 문이 열린 쪽으로 훑으면 둘레가 안 닫힌다 → 두 방향 중 안 닫힌 줄이 적은 쪽
            var across = Fill(walls, 0, out var brokenAcross);
            var along = Fill(walls, 1, out var brokenAlong);
            var axis = brokenAlong < brokenAcross ? 1 : 0;
            var spans = axis == 1 ? along : across;
            if (spans.Count == 0) return null;

            var corners = new List<Vector3>();
            var indices = new List<int>();
            foreach (var (from, to, side) in spans)
            {
                var n = corners.Count;
                foreach (var (at, off) in new[] { (from, side), (from, side + Row), (to, side + Row), (to, side) })
                    corners.Add(axis == 0 ? new Vector3(at, height, off) : new Vector3(off, height, at));
                if (axis == 0) indices.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                else indices.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            }
            var cap = new Mesh { name = nameof(CutoutCap), indexFormat = corners.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            cap.SetVertices(corners);
            cap.SetTriangles(indices, 0);
            cap.SetNormals(corners.ConvertAll(_ => Vector3.up));
            cap.SetUVs(0, corners.ConvertAll(_ => color));
            cap.SetColors(corners.ConvertAll(_ => Color.white)); // A = AO 없음 (`APC/SoftTone`)
            cap.UploadMeshData(true);
            return cap;
        }

        /// <summary>
        /// axis 방향으로 줄마다 훑어 벽 안쪽인 구간을 모은다. broken = 둘레가 안 닫힌 줄 수.
        /// 안 닫힌 줄(한 겹짜리 문틀)은 앞뒤의 닫힌 줄 중 좁은 쪽과 같게 채운다 — 비우면 단면에 줄이 간다.
        /// </summary>
        static List<(float from, float to, float side)> Fill(List<(Vector2 a, Vector2 b, Vector2 outward)> walls, int axis, out int broken)
        {
            var other = 1 - axis;
            var rows = new SortedDictionary<int, List<(float at, int step)>>();
            foreach (var (a, b, outward) in walls)
            {
                float low = Mathf.Min(a[other], b[other]), high = Mathf.Max(a[other], b[other]);
                for (var row = Mathf.CeilToInt(low / Row - 0.5f); (row + 0.5f) * Row < high; row++) // 줄 가운데를 지나는 벽만
                {
                    if (!rows.TryGetValue(row, out var hits)) rows[row] = hits = new();
                    hits.Add((Mathf.Lerp(a[axis], b[axis], ((row + 0.5f) * Row - a[other]) / (b[other] - a[other])), outward[axis] < 0f ? 1 : -1));
                }
            }
            broken = 0;
            var spans = new List<(float, float, float)>();
            var last = new List<(float from, float to)>(); // 앞의 닫힌 줄
            var open = new List<int>();
            foreach (var (row, hits) in rows)
            {
                var sum = 0;
                foreach (var hit in hits) sum += hit.step;
                if (sum != 0)
                {
                    broken++;
                    if (last.Count > 0) open.Add(row);
                    continue;
                }
                hits.Sort((x, y) => x.at.CompareTo(y.at));
                var depth = 0;
                var from = 0f;
                var now = new List<(float from, float to)>();
                foreach (var (at, step) in hits)
                {
                    if (depth == 0 && step > 0) from = at;
                    depth += step;
                    if (depth == 0 && step < 0 && at - from > 0.001f) now.Add((from, at));
                }
                foreach (var missing in open)
                    foreach (var one in Width(now) < Width(last) ? now : last) spans.Add((one.from, one.to, missing * Row));
                open.Clear();
                foreach (var one in now) spans.Add((one.from, one.to, row * Row));
                last = now;
            }
            return spans;
        }

        static float Width(List<(float from, float to)> spans)
        {
            var width = 0f;
            foreach (var (from, to) in spans) width += to - from;
            return width;
        }
    }
}
