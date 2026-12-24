using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 정점 색 A에 AO(1 = 트임)를 굽는다 — `APC/SoftTone`의 `_AoStrength`가 읽는다 (2026-12-23). R · G(광택 · 털 마스크)는 그대로 둔다.
    /// 메시 하나 안의 가림만 잰다(옆 물건 · 바닥은 안 봄). 정점 수가 바뀌는 `CreaseEdges.Bake` 뒤에 부른다.
    /// 쓰는 곳: FlatMaterialImport(소품 fbx) · CastleBuilder(성).
    /// </summary>
    static class AoBake
    {
        const float AoReach = 0.6f; // 이 거리(m) 안의 면만 가린다 `임시`
        const int AoRays = 32;

        public static void Bake(Mesh mesh)
        {
            var backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true; // 안쪽 구석: 벽 속으로 들어간 광선은 벽 뒷면에 맞아야 가려진 것으로 센다
            var probe = new GameObject("AoProbe") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<MeshCollider>();
            try { Bake(mesh, probe); }
            finally
            {
                Physics.queriesHitBackfaces = backfaces;
                Object.DestroyImmediate(probe.gameObject);
            }
        }

        static void Bake(Mesh mesh, MeshCollider probe)
        {
            probe.sharedMesh = mesh;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            if (normals.Length != vertices.Length) return;
            var colors = mesh.colors32;
            if (colors.Length == 0) colors = Enumerable.Repeat(new Color32(255, 255, 255, 255), vertices.Length).ToArray();

            // 큰 면은 정점이 구석에만 있어 정점에서 재면 구석의 어둠이 면 전체로 번진다 → 삼각형 안쪽 여러 점에서 재고, 넓이 · 가까운 정도만큼 정점에 나눠 평균한다
            var sums = new Dictionary<(Vector3, Vector3), (float open, float weight)>(); // 모서리 굽기로 늘어난 같은 자리 정점은 같은 값
            var triangles = mesh.triangles;
            for (var i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                var cross = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                var area = cross.magnitude * 0.5f;
                if (area < 1e-8f) continue;
                var up = cross.normalized;
                var samples = Mathf.Clamp(Mathf.CeilToInt(area / 0.04f), 1, 24);
                for (var s = 0; s < samples; s++)
                {
                    // 삼각형 안에 고르게 (R2 수열)
                    float x = Mathf.Repeat(0.5f + s * 0.7548777f, 1f), y = Mathf.Repeat(0.5f + s * 0.5698403f, 1f);
                    if (samples == 1) x = y = 1f / 3f;
                    else if (x + y > 1f) { x = 1f - x; y = 1f - y; }
                    var open = Open(probe, vertices[a] * (1f - x - y) + vertices[b] * x + vertices[c] * y, up);
                    Add(a, 1f - x - y);
                    Add(b, x);
                    Add(c, y);

                    void Add(int v, float near)
                    {
                        var key = (vertices[v], normals[v]);
                        sums.TryGetValue(key, out var sum);
                        var weight = near * area / samples;
                        sums[key] = (sum.open + open * weight, sum.weight + weight);
                    }
                }
            }
            for (var v = 0; v < vertices.Length; v++)
                colors[v].a = sums.TryGetValue((vertices[v], normals[v]), out var sum) && sum.weight > 0f ? (byte)Mathf.RoundToInt(255f * sum.open / sum.weight) : (byte)255;
            mesh.colors32 = colors;
        }

        /// <summary>한 점이 얼마나 트였나 (1 = 다 트임). 코사인 가중 반구를 황금각으로 쏜다.</summary>
        static float Open(MeshCollider probe, Vector3 point, Vector3 up)
        {
            var origin = point + up * 0.005f;
            var toWorld = Quaternion.FromToRotation(Vector3.up, up);
            var blocked = 0f;
            for (var r = 0; r < AoRays; r++)
            {
                var radius = Mathf.Sqrt((r + 0.5f) / AoRays);
                var angle = r * 2.399963f;
                var direction = toWorld * new Vector3(Mathf.Cos(angle) * radius, Mathf.Sqrt(1f - radius * radius), Mathf.Sin(angle) * radius);
                if (probe.Raycast(new Ray(origin, direction), out var hit, AoReach)) blocked += 1f - hit.distance / AoReach;
            }
            return 1f - blocked / AoRays;
        }
    }
}
