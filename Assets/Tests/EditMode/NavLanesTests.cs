using System.Collections.Generic;
using APC.Navigation;
using NUnit.Framework;
using UnityEngine;

namespace APC.Tests
{
    /// <summary>`NavLanes`: 같은 출발 · 도착이라도 가운데는 벌어지고, 양 끝은 그대로, 벽은 뚫지 않는다.</summary>
    public sealed class NavLanesTests
    {
        static readonly Vector3 From = new(1f, 0f, 5f), To = new(18f, 0f, 5f);

        static NavGrid Grid(params Rect[] walls)
        {
            var grid = new NavGrid(Vector2.zero, 2, 1, 0.5f, 20, 4);
            grid.SetRoomOpen(0, true);
            grid.SetRoomOpen(1, true);
            var boxes = new List<NavBox>();
            foreach (var r in walls) boxes.Add(new NavBox(r.center, r.size * 0.5f, Vector2.right));
            grid.Rasterize(new RectInt(0, 0, grid.Width, grid.Height), boxes, 0f, out _);
            return grid;
        }

        [Test]
        public void OpenFloor_SpreadsMiddle_KeepsEnds()
        {
            var grid = Grid();
            List<Vector3> left = new() { From, To }, right = new() { From, To };
            NavLanes.Spread(grid, left, -1f, 1f);
            NavLanes.Spread(grid, right, 1f, 1f);
            Assert.AreEqual(From, left[0]);
            Assert.AreEqual(To, left[^1]);
            Assert.AreEqual(2f, Vector3.Distance(left[1], right[1]), 1e-3f);
            Assert.AreEqual(2f, Vector3.Distance(left[^2], right[^2]), 1e-3f);
        }

        [Test]
        public void NarrowGap_NeverLeavesWalkableCells()
        {
            var grid = Grid(new Rect(8f, 0f, 1f, 4.5f), new Rect(8f, 5.5f, 1f, 4.5f)); // 가운데 1m만 트임
            for (var lane = -1f; lane <= 1f; lane += 0.125f)
            {
                var path = new List<Vector3> { From, To };
                NavLanes.Spread(grid, path, lane, 2f);
                for (var i = 1; i < path.Count; i++)
                {
                    Vector2Int a = grid.WorldToCell(path[i - 1]), b = grid.WorldToCell(path[i]);
                    Assert.IsTrue(grid.LineOfSight(grid.Index(a.x, a.y), grid.Index(b.x, b.y)), $"lane {lane} 구간 {i}");
                }
            }
        }

        [Test]
        public void Corner_WithWallOnOneSide_StillSpreads()
        {
            var grid = Grid(new Rect(8f, 0f, 1f, 6f)); // 벽 위로 돌아가는 모퉁이
            List<Vector3> a = new() { From, new(8.25f, 0f, 6.25f), To }, b = new(a);
            NavLanes.Spread(grid, a, -1f, 1f);
            NavLanes.Spread(grid, b, 1f, 1f);
            Assert.Greater(Vector3.Distance(a[2], b[2]), 0.7f);
        }

        [Test]
        public void ShortTrip_BarelyBends()
        {
            var path = new List<Vector3> { From, From + Vector3.right };
            NavLanes.Spread(Grid(), path, 1f, 1f);
            foreach (var p in path) Assert.LessOrEqual(Mathf.Abs(p.z - From.z), 0.16f);
        }

        [Test]
        public void Pace_AveragesToOne()
        {
            var sum = 0f;
            for (var i = 0; i < 1000; i++)
            {
                var pace = NavLanes.Pace(i, 0.08f);
                Assert.That(pace, Is.InRange(0.919f, 1.081f));
                sum += pace;
            }
            Assert.AreEqual(1f, sum / 1000f, 0.002f);
        }

        [Test]
        public void NeighbourIndexes_GetFarApartLanes()
        {
            for (var i = 0; i < 100; i++) Assert.Greater(Mathf.Abs(NavLanes.Of(i) - NavLanes.Of(i + 1)), 0.7f);
        }
    }
}
