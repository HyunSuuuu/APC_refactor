using System.Collections.Generic;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 바닥 타일 메시에서 위를 보는 삼각형만 남긴 사본 (최적화 3차 V1, 2026-12-12) — 줌아웃 바닥용.
    /// 타일이 두께 있는 상자라 이어 깔면 옆면 · 밑면은 안 보이는데 정점의 약 80%다 (`Floor_store` 20 중 윗면 4, `floor_road1` 82 중 4).
    /// 윗면은 칸을 빈틈 없이 덮어(모서리 경사 없음) 틈이 안 생긴다. 높이가 다른 윗면(연석 등)도 남긴다. UV · 정점 색은 그대로, 노멀은 위.
    /// 쓰는 곳: SiteBackground(배경 묶음, 차선 타일) · ModuleFloor(사이트 모듈).
    /// </summary>
    public static class FloorTops
    {
        static readonly Dictionary<(Mesh, int), Mesh> Cache = new(); // (원본, 위 축) → 사본 (없으면 null)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear(); // Play를 나가면 런타임 메시가 지워진다 (도메인 리로드를 끈 Play)

        /// <summary>up = 메시 좌표의 위 방향. 못 읽거나 위를 보는 삼각형이 없으면 null. 사본은 메시마다 한 번 만들어 같이 쓴다 (지우지 말 것).</summary>
        public static Mesh Of(Mesh mesh, Vector3 up)
        {
            if (mesh == null || !mesh.isReadable) return null;
            var axis = Mathf.Abs(up.x) > 0.99f ? 0 : Mathf.Abs(up.y) > 0.99f ? 1 : Mathf.Abs(up.z) > 0.99f ? 2 : -1;
            if (axis < 0) return null; // 기운 타일
            var sign = up[axis] > 0f ? 1f : -1f;
            var key = (mesh, axis * 2 + (sign > 0f ? 1 : 0));
            if (Cache.TryGetValue(key, out var cached)) return cached;

            var vertices = mesh.vertices;
            var uvs = mesh.uv;
            var colors = mesh.colors32;
            var triangles = mesh.triangles;
            var map = new Dictionary<int, int>();
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var color = new List<Color32>();
            var tri = new List<int>();
            for (var t = 0; t < triangles.Length; t += 3)
            {
                var a = vertices[triangles[t]];
                var normal = Vector3.Cross(vertices[triangles[t + 1]] - a, vertices[triangles[t + 2]] - a);
                if (normal.sqrMagnitude < 1e-12f || normal.normalized[axis] * sign < 0.99f) continue; // 옆면 · 밑면 · 경사
                for (var k = 0; k < 3; k++)
                {
                    var i = triangles[t + k];
                    if (!map.TryGetValue(i, out var j))
                    {
                        map[i] = j = v.Count;
                        v.Add(vertices[i]);
                        if (uvs.Length == vertices.Length) uv.Add(uvs[i]);
                        if (colors.Length == vertices.Length) color.Add(colors[i]);
                    }
                    tri.Add(j);
                }
            }
            Mesh top = null;
            if (tri.Count > 0)
            {
                var n = Vector3.zero;
                n[axis] = sign;
                var normals = new Vector3[v.Count];
                for (var i = 0; i < normals.Length; i++) normals[i] = n;
                top = new Mesh { name = mesh.name + "_Top" };
                top.SetVertices(v);
                top.SetNormals(normals);
                if (uv.Count == v.Count) top.SetUVs(0, uv);
                if (color.Count == v.Count) top.SetColors(color);
                top.SetTriangles(tri, 0);
                top.RecalculateBounds(); // 읽기 가능으로 둔다 — SiteBackground가 정점을 읽어 묶음을 만든다
            }
            Cache[key] = top;
            return top;
        }

        /// <summary>
        /// 타일을 합친 바닥(`CombineMeshes` 바로 뒤, 읽기 가능일 때)에서 안 보이는 면을 빼고 바닥에 안 쓰는 정점 데이터(탄젠트 · uv3)를 버린다 (최적화 3차 M6, 2026-12-12).
        /// 빼는 면: 밑면(아래를 봄), 같은 합치기 안 다른 타일의 몸통(바닥 ~ 가장 낮은 윗면)에 묻힌 옆면. 높이가 다른 이웃(연석 · 계단) 쪽 옆면과 모듈 가장자리 옆면은 남아 가까이 모습 그대로.
        /// parts = 합친 순서 그대로의 타일들(서브메시 하나씩). 바닥 재질은 노멀맵 · 외곽선이 없어(M_PropFloor · M_P4) 탄젠트 · uv3를 안 쓴다 — 셰이더가 탄젠트를 쓰게 되면 여기도.
        /// </summary>
        public static void CullHidden(Mesh mesh, CombineInstance[] parts)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var colors = mesh.colors32;
            var uvs = mesh.uv;
            var triangles = mesh.triangles;
            if (normals.Length != vertices.Length) return;

            // 타일마다 삼각형 구간 · 발밑 네모(xz) · 바닥 높이 · 몸통 윗면(위를 보는 면 중 가장 낮은 높이)
            var count = parts.Length;
            var start = new int[count + 1];
            for (var i = 0; i < count; i++) start[i + 1] = start[i] + (int)parts[i].mesh.GetIndexCount(0);
            if (start[count] != triangles.Length) return; // 서브메시가 여럿인 타일 — 구간을 모름
            var min = new Vector3[count];
            var max = new Vector3[count];
            var solidTop = new float[count];
            for (var i = 0; i < count; i++)
            {
                min[i] = Vector3.positiveInfinity;
                max[i] = Vector3.negativeInfinity;
                solidTop[i] = float.PositiveInfinity;
                for (var t = start[i]; t < start[i + 1]; t += 3)
                {
                    var a = vertices[triangles[t]];
                    var b = vertices[triangles[t + 1]];
                    var c = vertices[triangles[t + 2]];
                    min[i] = Vector3.Min(min[i], Vector3.Min(a, Vector3.Min(b, c)));
                    max[i] = Vector3.Max(max[i], Vector3.Max(a, Vector3.Max(b, c)));
                    if (Vector3.Cross(b - a, c - a).normalized.y > 0.99f) solidTop[i] = Mathf.Min(solidTop[i], Mathf.Min(a.y, Mathf.Min(b.y, c.y)));
                }
            }
            // 1m 칸 → 그 칸에 걸친 타일 (점 하나에 몇 개만 보게)
            var cells = new Dictionary<Vector2Int, List<int>>();
            for (var i = 0; i < count; i++)
                for (var x = Mathf.FloorToInt(min[i].x); x <= Mathf.FloorToInt(max[i].x); x++)
                for (var z = Mathf.FloorToInt(min[i].z); z <= Mathf.FloorToInt(max[i].z); z++)
                {
                    var key = new Vector2Int(x, z);
                    if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<int>();
                    list.Add(i);
                }

            const float Eps = 1e-3f;
            var kept = new List<int>(triangles.Length);
            for (var i = 0; i < count; i++)
                for (var t = start[i]; t < start[i + 1]; t += 3)
                {
                    var a = vertices[triangles[t]];
                    var b = vertices[triangles[t + 1]];
                    var c = vertices[triangles[t + 2]];
                    var n = Vector3.Cross(b - a, c - a).normalized;
                    if (n.y < -0.5f) continue; // 밑면 — 바닥 아래에서 볼 일 없음
                    if (Mathf.Abs(n.y) < 0.1f && Buried(i, (a + b + c) / 3f + n * 0.02f, Mathf.Min(a.y, Mathf.Min(b.y, c.y)), Mathf.Max(a.y, Mathf.Max(b.y, c.y)))) continue;
                    kept.Add(triangles[t]);
                    kept.Add(triangles[t + 1]);
                    kept.Add(triangles[t + 2]);
                }

            // 옆면 바깥 바로 앞 점이 다른 타일 발밑 안이고, 이 면 높이 전체가 그 타일 몸통(바닥 ~ 몸통 윗면) 안이면 가려짐
            bool Buried(int self, Vector3 p, float low, float high)
            {
                if (!cells.TryGetValue(new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z)), out var list)) return false;
                foreach (var j in list)
                {
                    if (j == self || p.x <= min[j].x + Eps || p.x >= max[j].x - Eps || p.z <= min[j].z + Eps || p.z >= max[j].z - Eps) continue;
                    if (low >= min[j].y - Eps && high <= solidTop[j] + Eps) return true;
                }
                return false;
            }

            // 쓰는 정점만 남겨 다시 채운다 (위치 · 노멀 · 색 · uv0)
            var map = new int[vertices.Length]; // 옛 정점 → 새 정점 (−1 = 아직)
            System.Array.Fill(map, -1);
            var v = new List<Vector3>();
            var nrm = new List<Vector3>();
            var col = new List<Color32>();
            var uv = new List<Vector2>();
            for (var k = 0; k < kept.Count; k++)
            {
                var old = kept[k];
                var index = map[old];
                if (index < 0)
                {
                    map[old] = index = v.Count;
                    v.Add(vertices[old]);
                    nrm.Add(normals[old]);
                    if (colors.Length == vertices.Length) col.Add(colors[old]);
                    if (uvs.Length == vertices.Length) uv.Add(uvs[old]);
                }
                kept[k] = index;
            }
            var name = mesh.name;
            mesh.Clear(false); // 정점 레이아웃까지 비움 — 기본(true)이면 탄젠트 · uv3 자리가 남아 정점당 64바이트 그대로
            mesh.name = name;
            mesh.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(v);
            mesh.SetNormals(nrm);
            if (col.Count == v.Count) mesh.SetColors(col);
            if (uv.Count == v.Count) mesh.SetUVs(0, uv);
            mesh.SetTriangles(kept, 0);
            mesh.RecalculateBounds();
        }
    }
}
