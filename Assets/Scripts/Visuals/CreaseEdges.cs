using System.Collections.Generic;
using UnityEngine;

namespace APC.Visuals
{
    /// <summary>
    /// 내부 구분선용 모서리 거리를 uv2에 굽는다 (Shaders/CreaseLine.hlsl). 두 삼각형이 나눠 쓰는 변에서 정점 노멀이 크게 꺾이면(각진 모서리) 선,
    /// 부드럽게 이어진 면(원기둥 옆면)과 한쪽만 있는 변은 선이 없다. 삼각형마다 값이 달라야 하는 정점만 늘린다.
    /// 쓰는 곳: FlatMaterialImport(소품 fbx). 노멀 · 정점 색을 다 정한 뒤, SmoothNormals보다 먼저 부른다(정점 수가 바뀐다).
    /// </summary>
    public static class CreaseEdges
    {
        const float CreaseCos = 0.8f; // 약 37도보다 크게 꺾이면 선 `임시`

        public static void Bake(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            if (normals.Length != vertices.Length || mesh.blendShapeCount > 0 || mesh.bindposeCount > 0) return; // 스킨 메시는 정점을 늘리지 않는다

            var ids = new Dictionary<Vector3Int, int>(vertices.Length);
            var position = new int[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var v = vertices[i] * 10000f;
                var key = new Vector3Int(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y), Mathf.RoundToInt(v.z));
                if (!ids.TryGetValue(key, out position[i])) ids[key] = position[i] = ids.Count;
            }

            // 변(위치 짝) → 처음 본 면의 양 끝 노멀, 다른 면과 꺾였는지
            var edges = new Dictionary<(int, int), (Vector3 low, Vector3 high, bool crease)>();
            var triangles = new int[mesh.subMeshCount][];
            for (var s = 0; s < triangles.Length; s++)
            {
                if (mesh.GetTopology(s) != MeshTopology.Triangles) return;
                triangles[s] = mesh.GetTriangles(s);
                for (var i = 0; i < triangles[s].Length; i++)
                {
                    var (a, b) = Edge(triangles[s], i, position);
                    var key = (position[a], position[b]);
                    if (!edges.TryGetValue(key, out var e)) edges[key] = (normals[a], normals[b], false);
                    else if (Vector3.Dot(e.low, normals[a]) < CreaseCos && Vector3.Dot(e.high, normals[b]) < CreaseCos) edges[key] = (e.low, e.high, true);
                }
            }

            // 정점 → 원래 정점. 원래 정점은 제자리에 두고 값이 다른 것만 뒤에 붙인다 (가져오기 중 Mesh.Clear를 부르면 읽기가 막혀 메시가 빈다)
            var source = new List<int>(vertices.Length);
            for (var i = 0; i < vertices.Length; i++) source.Add(i);
            var values = new List<Vector3>(new Vector3[vertices.Length]);
            var used = new bool[vertices.Length];
            var made = new Dictionary<(int, Vector3), int>();
            foreach (var t in triangles)
                for (var f = 0; f < t.Length; f += 3)
                {
                    var corner = (t[f], t[f + 1], t[f + 2]);
                    Vector3 on = Vector3.zero, height = Vector3.zero;
                    var area = Vector3.Cross(vertices[corner.Item2] - vertices[corner.Item1], vertices[corner.Item3] - vertices[corner.Item1]).magnitude;
                    for (var k = 0; k < 3; k++) // k번 변 = k → k + 1, 마주 보는 꼭짓점 = k + 2
                    {
                        var (a, b) = Edge(t, f + k, position);
                        var length = Vector3.Distance(vertices[a], vertices[b]);
                        if (length < 1e-6f || !edges[(position[a], position[b])].crease) continue;
                        on[k] = 1f;
                        height[k] = area / length;
                    }
                    for (var k = 0; k < 3; k++)
                    {
                        var value = on;
                        value[(k + 1) % 3] -= height[(k + 1) % 3]; // 이 꼭짓점과 마주 보는 변
                        var key = (t[f + k], value);
                        if (!made.TryGetValue(key, out var index))
                        {
                            index = t[f + k];
                            if (used[index])
                            {
                                index = source.Count;
                                source.Add(t[f + k]);
                                values.Add(value);
                            }
                            else
                            {
                                used[index] = true;
                                values[index] = value;
                            }
                            made[key] = index;
                        }
                        t[f + k] = index;
                    }
                }

            var tangents = Pick(mesh.tangents, source);
            var colors = Pick(mesh.colors32, source);
            var uvs = new List<Vector4>[8];
            for (var c = 0; c < uvs.Length; c++)
            {
                var uv = new List<Vector4>();
                mesh.GetUVs(c, uv);
                if (uv.Count > 0) uvs[c] = new List<Vector4>(Pick(uv.ToArray(), source));
            }
            var dimensions = new int[8];
            for (var c = 0; c < 8; c++) dimensions[c] = mesh.GetVertexAttributeDimension((UnityEngine.Rendering.VertexAttribute)((int)UnityEngine.Rendering.VertexAttribute.TexCoord0 + c));

            if (source.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = Pick(vertices, source);
            mesh.normals = Pick(normals, source);
            if (tangents.Length > 0) mesh.tangents = tangents;
            if (colors.Length > 0) mesh.colors32 = colors;
            for (var c = 0; c < uvs.Length; c++)
            {
                if (uvs[c] == null) continue;
                if (dimensions[c] == 2) mesh.SetUVs(c, uvs[c].ConvertAll(v => (Vector2)v));
                else mesh.SetUVs(c, uvs[c]);
            }
            mesh.SetUVs(2, values);
            for (var s = 0; s < triangles.Length; s++) mesh.SetTriangles(triangles[s], s);
        }

        /// <summary>i번 모서리에서 시작하는 변의 두 정점 (위치 번호가 작은 쪽 먼저).</summary>
        static (int, int) Edge(int[] t, int i, int[] position)
        {
            int a = t[i], b = t[i % 3 == 2 ? i - 2 : i + 1];
            return position[a] <= position[b] ? (a, b) : (b, a);
        }

        static T[] Pick<T>(T[] from, List<int> source)
        {
            if (from.Length == 0) return from;
            var to = new T[source.Count];
            for (var i = 0; i < to.Length; i++) to[i] = from[source[i]];
            return to;
        }
    }
}
