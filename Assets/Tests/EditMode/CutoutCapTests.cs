using System.Collections.Generic;
using APC.Visuals;
using NUnit.Framework;
using UnityEngine;

namespace APC.Tests
{
    /// <summary>컷아웃으로 잘린 면 채우기 (`CutoutCap.Slice`, 2026-12-30): 밑이 뚫린 껍데기도 안쪽 전체가 채워지고, 문은 몸체와 같이 잘라야 닫힌다.</summary>
    public sealed class CutoutCapTests
    {
        // 바닥 · 지붕 없는 x × z 상자 옆면. open = 앞(−z) 벽을 뺌
        static Mesh Walls(float x, float z, bool open)
        {
            var (vertices, triangles) = (new List<Vector3>(), new List<int>());
            void Wall(Vector2 a, Vector2 b)
            {
                var n = vertices.Count;
                vertices.AddRange(new[] { new Vector3(a.x, 0f, a.y), new Vector3(a.x, 2f, a.y), new Vector3(b.x, 2f, b.y), new Vector3(b.x, 0f, b.y) });
                triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            if (!open) Wall(new Vector2(0f, 0f), new Vector2(x, 0f));
            Wall(new Vector2(x, 0f), new Vector2(x, z));
            Wall(new Vector2(x, z), new Vector2(0f, z));
            Wall(new Vector2(0f, z), new Vector2(0f, 0f));
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        [TestCase(false, 1f)]
        [TestCase(true, 1f)]   // 한쪽이 뚫려도 다른 방향으로 훑어 채운다
        [TestCase(false, -1f)] // 뒤집힌 크기
        public void FillsInsideOfShell(bool open, float flip)
        {
            var mesh = Walls(3f, 2f, open);
            var cap = CutoutCap.Slice(new[] { (mesh, Matrix4x4.Scale(new Vector3(flip, 1f, 1f))) }, 0.4f, out _, out _);
            Assert.IsNotNull(cap);
            Assert.AreEqual(3f, cap.bounds.size.x, 0.06f);
            Assert.AreEqual(2f, cap.bounds.size.z, 0.06f);
            Assert.AreEqual(0.4f, cap.bounds.center.y, 0.001f);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(cap);
        }

        /// <summary>안쪽에 한 겹짜리 판(문틀)이 두 방향으로 서 있어도 빈 줄이 없다 (본사 분류기).</summary>
        [Test]
        public void OneSidedPanels_LeaveNoGaps()
        {
            var (walls, panels) = (Walls(3f, 2f, false), new Mesh());
            panels.vertices = new[]
            {
                new Vector3(1f, 0f, 0.5f), new Vector3(1f, 2f, 0.5f), new Vector3(1f, 2f, 1f), new Vector3(1f, 0f, 1f),
                new Vector3(2f, 0f, 1f), new Vector3(2f, 2f, 1f), new Vector3(2.5f, 2f, 1f), new Vector3(2.5f, 0f, 1f),
            };
            panels.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
            var cap = CutoutCap.Slice(new[] { (walls, Matrix4x4.identity), (panels, Matrix4x4.identity) }, 0.4f, out _, out _);
            Assert.AreEqual(40 * 4, cap.vertexCount, "2m ÷ 0.05m 줄마다 판 하나");
            foreach (var mesh in new[] { walls, panels, cap }) Object.DestroyImmediate(mesh);
        }

        [Test]
        public void NothingAboveTheModel()
        {
            var mesh = Walls(3f, 2f, false);
            Assert.IsNull(CutoutCap.Slice(new[] { (mesh, Matrix4x4.identity) }, 5f, out _, out _));
            Object.DestroyImmediate(mesh);
        }
    }
}
