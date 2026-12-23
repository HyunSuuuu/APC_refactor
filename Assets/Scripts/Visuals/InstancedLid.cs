using System;
using System.Collections.Generic;
using UnityEngine;

namespace APC.Visuals
{
    /// <summary>
    /// 캡슐 투명 뚜껑을 모아 드로 하나로 그린다 (2026-12-18). 투명 렌더러는 GPU Resident Drawer가 하나씩 정렬해 그려 뚜껑 120개 = 드로 약 120이었다.
    /// 제 MeshRenderer는 끄고, 켜져 있는 뚜껑을 먼 것부터 늘어놓아 `RenderMeshInstanced`로 그린다 (뚜껑끼리 겹치는 순서 유지).
    /// 재질은 Enable GPU Instancing이 켜져 있어야 한다. 편집 화면에서는 원래 렌더러가 그대로 보인다.
    /// </summary>
    // shortcut: 첫 뚜껑의 메시 · 재질 · 레이어로 전부 그림, 뚜껑 모양이 둘 이상이 되면 (메시, 재질)별로 나눈다
    [DefaultExecutionOrder(1000), RequireComponent(typeof(MeshRenderer))] // 이동 · 연출이 끝난 뒤
    public sealed class InstancedLid : MonoBehaviour
    {
        const int MaxPerDraw = 1023; // RenderMeshInstanced 한 번의 한도

        static readonly List<InstancedLid> all = new();
        static readonly Plane[] planes = new Plane[6];
        static Matrix4x4[] matrices = new Matrix4x4[128];
        static float[] depths = new float[128];

        MeshRenderer lid;
        Mesh mesh;

        void Awake()
        {
            lid = GetComponent<MeshRenderer>();
            mesh = GetComponent<MeshFilter>().sharedMesh;
        }

        void OnEnable()
        {
            lid.enabled = false;
            all.Add(this);
        }

        void OnDisable() => all.Remove(this);

        void LateUpdate()
        {
            if (all[0] == this) DrawAll();
        }

        static void DrawAll()
        {
            var camera = Camera.main;
            if (camera == null) return;
            if (matrices.Length < all.Count)
            {
                Array.Resize(ref matrices, all.Count * 2);
                Array.Resize(ref depths, all.Count * 2);
            }
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            var eye = camera.transform.position;
            var forward = camera.transform.forward;
            var count = 0;
            var total = new Bounds();
            foreach (var l in all)
            {
                var bounds = l.lid.bounds;
                if (!GeometryUtility.TestPlanesAABB(planes, bounds)) continue;
                if (count == 0) total = bounds;
                else total.Encapsulate(bounds);
                depths[count] = -Vector3.Dot(bounds.center - eye, forward);
                matrices[count++] = l.transform.localToWorldMatrix;
            }
            if (count == 0) return;
            Array.Sort(depths, matrices, 0, count); // 먼 것부터
            var first = all[0];
            var parameters = new RenderParams(first.lid.sharedMaterial) { worldBounds = total, layer = first.gameObject.layer };
            for (var start = 0; start < count; start += MaxPerDraw)
                Graphics.RenderMeshInstanced(parameters, first.mesh, 0, matrices, Mathf.Min(MaxPerDraw, count - start), start);
        }
    }
}
