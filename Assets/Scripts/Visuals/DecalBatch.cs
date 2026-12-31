using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace APC.Visuals
{
    /// <summary>
    /// 움직이는 바닥 판 — 블롭 그림자(BlobShadow) · 알바 역할 원판(StaffWorker) — 을 종류마다 메시 하나로 그린다 (최적화 2차 D3, 2026-12-05).
    /// 예전엔 판마다 렌더러 = 드로 하나였다 (원판은 역할 색 MaterialPropertyBlock이라 SRP Batcher로도 안 묶임) → 알바 40명이면 드로 80.
    /// 판 자리는 예전처럼 대상 자식 Transform(표시, 렌더러 없음)이 정하고, 여기선 매 프레임 꼭짓점만 다시 쓴다.
    /// 표시가 꺼져 있으면(퇴근 · 쉬는 트럭 · 도구 그림자) 안 그리고, 지워지면 목록에서 뺀다.
    /// </summary>
    [DefaultExecutionOrder(1000)] // 이동 · 연출이 끝난 뒤
    public sealed class DecalBatch : MonoBehaviour
    {
        /// <summary>판 하나. 색(감마)은 원판만 쓰며 매 프레임 읽는다 (탈주 깜빡임).</summary>
        public sealed class Decal
        {
            public Transform Marker;
            public Color Color = Color.white;
        }

        sealed class Layer
        {
            public Vector3[] shape;  // 표시 로컬 꼭짓점 (판 하나)
            public Vector2[] uv;
            public int[] triangles;  // 판 하나
            public bool colored;
            public readonly List<Decal> decals = new();
            public Mesh mesh;
            public MeshRenderer renderer;
            public int drawn = -1;   // 지금 메시에 든 판 수 (바뀔 때만 삼각형 · UV를 다시 씀)
        }

        const int RingSides = 20; // 옛 원판(Unity 원기둥)과 같은 둘레 조각 수

        static readonly ProfilerMarker Marker = new("DecalBatch.Fill");
        static DecalBatch instance;
        Layer blobs, rings;
        readonly List<Vector3> positions = new();
        readonly List<Color> colors = new();
        readonly List<Vector2> uvs = new();
        readonly List<Vector3> normals = new();
        readonly List<int> indices = new();

        /// <summary>블롭 그림자 표시를 붙인다 (눕힌 1 × 1 쿼드 자리, 재질 M_BlobShadow). 실행 중이 아니거나 재질이 없으면 null.</summary>
        public static Decal AddBlob(Transform marker) => Add(marker, false);

        /// <summary>역할 원판 표시를 붙인다 (Unity 원기둥 윗면 자리 — 로컬 y 1, 반지름 0.5, 재질 M_RoleRing). 실행 중이 아니거나 재질이 없으면 null.</summary>
        public static Decal AddRing(Transform marker) => Add(marker, true);

        static Decal Add(Transform marker, bool ring)
        {
            if (!Application.isPlaying || marker == null) return null;
            if (instance == null) instance = new GameObject(nameof(DecalBatch)).AddComponent<DecalBatch>();
            var layer = ring ? instance.rings ??= instance.CreateRings(marker.gameObject.layer) : instance.blobs ??= instance.CreateBlobs(marker.gameObject.layer);
            if (layer == null) return null;
            var decal = new Decal { Marker = marker };
            layer.decals.Add(decal);
            return decal;
        }

        Layer CreateBlobs(int objectLayer)
        {
            var layer = CreateLayer("Blobs", "M_BlobShadow", objectLayer);
            if (layer == null) return null;
            layer.shape = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) }; // Quad.fbx
            layer.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            layer.triangles = new[] { 0, 3, 1, 3, 0, 2 };
            return layer;
        }

        Layer CreateRings(int objectLayer)
        {
            var layer = CreateLayer("RoleRings", "M_RoleRing", objectLayer);
            if (layer == null) return null;
            layer.colored = true;
            layer.shape = new Vector3[RingSides + 1];
            layer.uv = new Vector2[RingSides + 1];
            layer.triangles = new int[RingSides * 3];
            layer.shape[0] = new Vector3(0f, 1f, 0f);
            layer.uv[0] = new Vector2(0.5f, 0.5f);
            for (var i = 0; i < RingSides; i++)
            {
                var angle = i * Mathf.PI * 2f / RingSides;
                layer.shape[i + 1] = new Vector3(Mathf.Cos(angle) * 0.5f, 1f, Mathf.Sin(angle) * 0.5f);
                layer.uv[i + 1] = new Vector2(0.5f + Mathf.Cos(angle) * 0.5f, 0.5f + Mathf.Sin(angle) * 0.5f);
                // 위에서 보면 각도가 반시계 → (가운데, 다음, 이번)이 시계 방향 = 앞면
                layer.triangles[i * 3] = 0;
                layer.triangles[i * 3 + 1] = (i + 1) % RingSides + 1;
                layer.triangles[i * 3 + 2] = i + 1;
            }
            return layer;
        }

        Layer CreateLayer(string objectName, string materialName, int objectLayer)
        {
            var material = Resources.Load<Material>(materialName);
            if (material == null) return null;
            var go = new GameObject(objectName) { layer = objectLayer };
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = objectName };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return new Layer { mesh = mesh, renderer = renderer };
        }

        void LateUpdate()
        {
            using var _ = Marker.Auto();
            Fill(blobs, !BlobShadow.Hidden && GraphicsTier.Low); // 보통 등급은 실시간 그림자 (SunShadows)
            Fill(rings, true);
        }

        void Fill(Layer layer, bool visible)
        {
            if (layer == null) return;
            var decals = layer.decals;
            for (var i = decals.Count - 1; i >= 0; i--)
            {
                if (decals[i].Marker != null) continue;
                decals[i] = decals[^1];
                decals.RemoveAt(decals.Count - 1);
            }

            positions.Clear();
            colors.Clear();
            var linear = QualitySettings.activeColorSpace == ColorSpace.Linear; // 정점 색은 자동 변환이 없다 (옛 MaterialPropertyBlock.SetColor는 해 줬음)
            if (visible)
                foreach (var decal in decals)
                {
                    if (!decal.Marker.gameObject.activeInHierarchy) continue;
                    var toWorld = decal.Marker.localToWorldMatrix;
                    foreach (var p in layer.shape) positions.Add(toWorld.MultiplyPoint3x4(p));
                    if (!layer.colored) continue;
                    var color = linear ? decal.Color.linear : decal.Color;
                    for (var i = 0; i < layer.shape.Length; i++) colors.Add(color);
                }

            var count = positions.Count / layer.shape.Length;
            layer.renderer.enabled = count > 0;
            var mesh = layer.mesh;
            if (count == layer.drawn)
            {
                mesh.SetVertices(positions); // 경계 상자도 다시 잰다
                if (layer.colored) mesh.SetColors(colors);
                return;
            }
            layer.drawn = count;
            uvs.Clear();
            normals.Clear();
            indices.Clear();
            for (var n = 0; n < count; n++)
            {
                uvs.AddRange(layer.uv);
                for (var i = 0; i < layer.shape.Length; i++) normals.Add(Vector3.up);
                foreach (var index in layer.triangles) indices.Add(index + n * layer.shape.Length);
            }
            mesh.Clear();
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            if (layer.colored) mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }

        void OnDestroy()
        {
            if (blobs != null) Destroy(blobs.mesh);
            if (rings != null) Destroy(rings.mesh);
        }
    }
}
