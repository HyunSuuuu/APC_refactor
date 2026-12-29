using System.Collections.Generic;
using APC.Navigation;
using NUnit.Framework;
using UnityEngine;

namespace APC.Tests
{
    /// <summary>`FlowField` · `NavCrowd.SetFlow` (알바 이동 비교): 길이는 A*와 같고, 벽 · 막힌 섬 · 닫힌 방을 지키며, 각자 자리에 정확히 선다.</summary>
    public sealed class FlowFieldTests
    {
        /// <summary>방 2 × 1 (방 하나 10m · 칸 0.5m).</summary>
        static NavGrid Grid(bool secondRoom, params Rect[] walls)
        {
            var grid = new NavGrid(Vector2.zero, 2, 1, 0.5f, 20, 4);
            grid.SetRoomOpen(0, true);
            grid.SetRoomOpen(1, secondRoom);
            var boxes = new List<NavBox>();
            foreach (var wall in walls) boxes.Add(Box(wall));
            grid.Rasterize(new RectInt(0, 0, grid.Width, grid.Height), boxes, 0f, out _);
            return grid;
        }

        static NavBox Box(Rect r) => new(r.center, r.size * 0.5f, Vector2.right);

        static int Cell(NavGrid grid, float x, float z)
        {
            var c = grid.WorldToCell(new Vector3(x, 0f, z));
            return grid.Index(c.x, c.y);
        }

        static readonly Rect Wall = new(5f, 0f, 1f, 8f); // 위쪽 2m만 트인 벽

        [Test]
        public void Follow_GoesAroundWall_SameLengthAsAStar_NoCornerCut()
        {
            var grid = Grid(true, Wall);
            int start = Cell(grid, 1f, 1f), goal = Cell(grid, 15f, 1f);
            var flow = new FlowField(grid);
            Assert.IsTrue(flow.Build(goal));

            var cost = 0;
            var cell = start;
            while (cell != goal)
            {
                var next = flow.Next(cell);
                Assert.GreaterOrEqual(next, 0);
                Assert.IsTrue(grid.IsWalkable(next));
                int dx = next % grid.Width - cell % grid.Width, dz = next / grid.Width - cell / grid.Width;
                if (dx != 0 && dz != 0)
                {
                    Assert.IsTrue(grid.IsWalkable(cell + dx) && grid.IsWalkable(cell + dz * grid.Width), "모서리를 잘랐다");
                    cost += 14;
                }
                else cost += 10;
                cell = next;
            }

            var cells = new List<int>();
            Assert.IsTrue(new GridAStar(grid).FindPath(new RectInt(0, 0, grid.Width, grid.Height), start, goal, cells));
            var best = 0;
            for (var i = 1; i < cells.Count; i++) best += cells[i] % grid.Width != cells[i - 1] % grid.Width && cells[i] / grid.Width != cells[i - 1] / grid.Width ? 14 : 10;
            Assert.AreEqual(best, cost);
            Assert.AreEqual(best * 0.05f, flow.Distance(start), 1e-3f);
            Assert.AreEqual(-1, flow.Next(goal));
        }

        [Test]
        public void ClosedRoom_And_Island_AreUnreached()
        {
            var closed = Grid(false);
            var flow = new FlowField(closed);
            Assert.IsTrue(flow.Build(Cell(closed, 1f, 1f)));
            Assert.IsTrue(float.IsPositiveInfinity(flow.Distance(Cell(closed, 15f, 1f))));

            var island = Grid(true, new Rect(5f, 0f, 1f, 10f)); // 끝까지 막은 벽
            flow = new FlowField(island);
            Assert.IsTrue(flow.Build(Cell(island, 1f, 1f)));
            Assert.AreEqual(-1, flow.Next(Cell(island, 15f, 1f)));
            Assert.IsFalse(flow.Build(Cell(island, 5.25f, 1f)), "막힌 목표");
        }

        [Test]
        public void Crowd_FollowsFlow_ThenStopsExactlyAtOwnSpot()
        {
            var grid = Grid(true, Wall);
            var flow = new FlowField(grid);
            flow.Build(Cell(grid, 15f, 1f));
            var body = new GameObject("agent").transform;
            try
            {
                body.position = new Vector3(1f, 0f, 1f);
                var crowd = new NavCrowd();
                var id = crowd.Add(body, 3f);
                var to = new Vector3(13.1f, 0f, 2.3f); // Flow 목표가 아닌 자기 자리
                Assert.IsTrue(crowd.SetFlow(id, flow, grid, to, 4));
                Assert.Greater(crowd.RemainingDistance(id), 12f);
                for (var i = 0; i < 600 && crowd.IsMoving(id); i++)
                {
                    crowd.Tick(0.05f);
                    var c = grid.WorldToCell(body.position);
                    Assert.IsTrue(grid.IsWalkable(c.x, c.y), $"벽을 뚫음 {body.position}");
                }
                Assert.AreEqual(0, crowd.Strayed.Count);
                Assert.AreEqual(0f, Vector3.Distance(to, body.position), 1e-3f);
                Assert.AreEqual(0f, crowd.RemainingDistance(id));
            }
            finally { Object.DestroyImmediate(body.gameObject); }
        }

        [Test]
        public void Crowd_FlowEndsBehindWall_ReportsStrayed()
        {
            var grid = Grid(true, Wall);
            var flow = new FlowField(grid);
            flow.Build(Cell(grid, 4f, 1f)); // 벽 왼쪽까지만 데려다줌
            var body = new GameObject("agent").transform;
            try
            {
                body.position = new Vector3(1f, 0f, 1f);
                var crowd = new NavCrowd();
                var id = crowd.Add(body, 3f);
                Assert.IsTrue(crowd.SetFlow(id, flow, grid, new Vector3(8f, 0f, 1f), 4));
                var strayed = false;
                for (var i = 0; i < 200 && !strayed; i++)
                {
                    crowd.Tick(0.05f);
                    strayed = crowd.Strayed.Count > 0;
                }
                Assert.IsTrue(strayed);
                Assert.IsTrue(crowd.RemainingDistance(id) > 1f, "아직 도착이 아니다");
            }
            finally { Object.DestroyImmediate(body.gameObject); }
        }
    }
}
