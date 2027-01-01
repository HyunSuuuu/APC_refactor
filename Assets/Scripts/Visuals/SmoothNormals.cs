using System.Collections.Generic;
using UnityEngine;

namespace APC.Visuals
{
    /// <summary>
    /// 외곽선 헐용 부드러운 노멀을 uv3에 굽는다 (Shaders/Outline/APC_Outline.hlsl). 각진 메시는 모서리 정점 노멀이 면 노멀이라
    /// 보는 각도에 따라 헐이 모서리와 나란히 밀려 선이 1px보다 얇아지고 띄엄띄엄 끊긴다 (2026-12-11 사용자).
    /// 같은 위치(0.1mm로 반올림) 정점들이 가진 서로 다른 노멀의 평균 — 한 면이 UV 이음매로 정점이 여럿이어도 한 번만 센다. 맞선 노멀(얇은 판 앞뒤)처럼 합이 거의 0이면 원래 노멀.
    /// `CombineMeshes`는 uv3를 조각 회전에 맞춰 돌리지 않으므로, 합친 메시는 합친 뒤 이것을 다시 부른다 (SiteWalls).
    /// 쓰는 곳: FlatMaterialImport(소품 · P4 벽 fbx), SiteWalls(외벽 런타임 합치기).
    /// </summary>
    // shortcut: uv3를 float3(12바이트/정점)로 둔다, 정점이 많아 메모리가 걸리면 SetVertexBufferParams로 Float16 x4로 줄인다
    public static class SmoothNormals
    {
        public static void Bake(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            if (normals.Length != vertices.Length) return;
            var unique = new Dictionary<Vector3Int, List<Vector3>>(vertices.Length);
            var keys = new Vector3Int[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var v = vertices[i] * 10000f;
                keys[i] = new Vector3Int(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y), Mathf.RoundToInt(v.z));
                if (!unique.TryGetValue(keys[i], out var list)) unique[keys[i]] = list = new List<Vector3>();
                var n = normals[i];
                var seen = false;
                for (var k = 0; k < list.Count && !seen; k++) seen = Vector3.Dot(list[k], n) > 0.999f; // 람다 캡처 없이 (최적화 3차 C6)
                if (!seen) list.Add(n);
            }
            var smooth = new Vector3[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var sum = Vector3.zero;
                foreach (var n in unique[keys[i]]) sum += n;
                smooth[i] = sum.sqrMagnitude > 0.01f ? sum.normalized : normals[i];
            }
            mesh.SetUVs(3, smooth);
        }
    }
}
