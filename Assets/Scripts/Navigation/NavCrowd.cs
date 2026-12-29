using System.Collections.Generic;
using UnityEngine;

namespace APC.Navigation
{
    /// <summary>
    /// 알바 이동 (멍청해도 됨, 2026-11-24). 모든 알바를 한 번의 Tick에서 움직인다 — 알바마다 Update를 두지 않는다 (CPU 목적).
    /// 웨이포인트를 일정 속도로 따라가고 가는 방향으로만 돌린다. 서로 피하지 않고 가속도 없다 (지금 NavMesh 알바도 회피 끔).
    /// </summary>
    public sealed class NavCrowd
    {
        sealed class Agent
        {
            public Transform Body;
            public float Speed;
            public bool Paused;
            public Vector3 Position;
            public int Next;
            public readonly List<Vector3> Path = new();
            // Flow를 따라가는 중에만 (자기 자리가 보이면 null → 남은 길은 Path)
            public FlowField Flow;
            public NavGrid Grid;
            public int FlowCell; // 지금 향하는 칸
            public int EndCell;
            public Vector3 End;
        }

        readonly List<Agent> agents = new();
        readonly List<int> strayed = new();

        /// <summary>마지막 Tick에서 Flow 끝까지 왔는데 자기 자리가 안 보이는 알바 (목표 = <see cref="FlowEnd"/>) — 부르는 쪽이 길을 찾아 준다.</summary>
        public IReadOnlyList<int> Strayed => strayed;

        public Vector3 FlowEnd(int agent) => agents[agent].End;

        public int Count => agents.Count;

        public int Add(Transform body, float speed)
        {
            agents.Add(new Agent { Body = body, Speed = speed, Position = body.position });
            return agents.Count - 1;
        }

        /// <summary>웨이포인트를 복사한다. [0]은 출발점(지금 위치)이라 [1]부터 간다.</summary>
        public void SetPath(int agent, List<Vector3> waypoints)
        {
            var a = agents[agent];
            a.Flow = null;
            a.Path.Clear();
            a.Path.AddRange(waypoints);
            a.Next = Mathf.Min(1, a.Path.Count);
        }

        /// <summary>
        /// Flow를 칸마다 따라가다가 자기 자리 to가 보이면 곧장 간다. 출발 · 도착이 막힌 칸이면 snapCells 안 가까운 칸에 붙인다 (A*와 같음).
        /// 이 Flow로 갈 수 없으면 false (부르는 쪽이 A*로).
        /// </summary>
        public bool SetFlow(int agent, FlowField flow, NavGrid grid, Vector3 to, int snapCells)
        {
            var a = agents[agent];
            var from = grid.WorldToCell(a.Position);
            var toCell = grid.WorldToCell(to);
            if (!grid.TryNearestWalkable(from.x, from.y, snapCells, out var start) || !grid.TryNearestWalkable(toCell.x, toCell.y, snapCells, out var end)) return false;
            if (float.IsPositiveInfinity(flow.Distance(start)) || float.IsPositiveInfinity(flow.Distance(end))) return false;
            a.Flow = flow;
            a.Grid = grid;
            a.EndCell = end;
            a.End = grid.InBounds(toCell.x, toCell.y) && grid.Index(toCell.x, toCell.y) == end ? to : Center(grid, end, a.Position.y);
            a.Path.Clear();
            a.Next = 0;
            var inside = grid.InBounds(from.x, from.y) && grid.Index(from.x, from.y) == start;
            if (inside) // 칸 가운데로 되돌아가지 않고 바로 다음 칸으로
            {
                if (StepFlow(a, start)) return true;
                a.Flow = null;
                return false;
            }
            a.FlowCell = start;
            a.Path.Add(Center(grid, start, a.Position.y));
            return true;
        }

        /// <summary>cell에 닿음 → 자기 자리가 보이면 곧장, 아니면 다음 칸. 더 갈 칸이 없으면 false.</summary>
        static bool StepFlow(Agent a, int cell)
        {
            a.Path.Clear();
            a.Next = 0;
            a.FlowCell = cell;
            if (a.Grid.LineOfSight(cell, a.EndCell))
            {
                a.Flow = null;
                a.Path.Add(a.End);
                return true;
            }
            var next = a.Flow.Next(cell);
            if (next < 0) return false;
            a.FlowCell = next;
            a.Path.Add(Center(a.Grid, next, a.Position.y));
            return true;
        }

        static Vector3 Center(NavGrid grid, int cell, float y)
        {
            var center = grid.CellCenter(cell);
            center.y = y;
            return center;
        }

        /// <summary>순간 이동 — 길을 지우고 그 자리에 둔다 (벨트 설치에 밀려남 등).</summary>
        public void Warp(int agent, Vector3 position)
        {
            var a = agents[agent];
            a.Flow = null;
            a.Path.Clear();
            a.Next = 0;
            a.Position = position;
            if (a.Body != null) a.Body.position = position;
        }

        /// <summary>길은 그대로 두고 자리만 옮긴다 (기차를 피해 옆으로 비켜서기).</summary>
        public void Nudge(int agent, Vector3 offset)
        {
            var a = agents[agent];
            a.Position += offset;
            if (a.Body != null) a.Body.position = a.Position;
        }

        public void Stop(int agent)
        {
            var a = agents[agent];
            a.Flow = null;
            a.Path.Clear();
            a.Next = 0;
        }

        /// <summary>빼기 — 길을 지우고 몸을 놓는다. 번호는 다시 쓰지 않는다 (shortcut: 고용 · 해고마다 칸이 하나씩 남음, 수천 명이면 빈 칸 재사용).</summary>
        public void Remove(int agent)
        {
            Stop(agent);
            agents[agent].Body = null;
        }

        /// <summary>멈춤 (길은 그대로, 풀면 이어서 감).</summary>
        public void SetPaused(int agent, bool paused) => agents[agent].Paused = paused;

        public void SetSpeed(int agent, float speed) => agents[agent].Speed = speed;

        /// <summary>남은 길이 (m, 지금 위치 → 남은 웨이포인트). 서 있으면 0.</summary>
        public float RemainingDistance(int agent)
        {
            var a = agents[agent];
            var total = 0f;
            var from = a.Position;
            for (var i = a.Next; i < a.Path.Count; i++)
            {
                total += Vector3.Distance(from, a.Path[i]);
                from = a.Path[i];
            }
            if (a.Flow != null) total += a.Flow.Distance(a.FlowCell) + Vector3.Distance(Center(a.Grid, a.Flow.Goal, a.End.y), a.End) + a.Grid.CellSize; // 어림 — 자기 자리가 보이기 전에는 도착이 아니다
            return total;
        }

        public bool IsMoving(int agent) => agents[agent].Next < agents[agent].Path.Count;

        public Vector3 Position(int agent) => agents[agent].Position;

        /// <summary>지금 위치나 남은 길(2m 간격으로 찍은 점)이 rooms 중 한 방에 드는가 — 다시 구운 방을 지나는 알바만 다시 길을 찾게.</summary>
        public bool PathTouchesRooms(int agent, NavGrid grid, IReadOnlyList<int> rooms)
        {
            var a = agents[agent];
            if (a.Next >= a.Path.Count) return false;
            if (a.Flow != null) return true; // Flow는 격자가 바뀌면 통째로 버린다
            var from = a.Position;
            if (InRooms(grid, from, rooms)) return true;
            var spacing = grid.CellSize * grid.CellsPerTile;
            for (var i = a.Next; i < a.Path.Count; i++)
            {
                var to = a.Path[i];
                var samples = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / spacing));
                for (var k = 1; k <= samples; k++)
                {
                    if (InRooms(grid, Vector3.Lerp(from, to, (float)k / samples), rooms)) return true;
                }
                from = to;
            }
            return false;
        }

        public void Tick(float deltaTime)
        {
            using (NavMarkers.Move.Auto())
            {
                strayed.Clear();
                for (var i = 0; i < agents.Count; i++)
                {
                    var a = agents[i];
                    if (a.Paused || a.Next >= a.Path.Count) continue;
                    var budget = a.Speed * deltaTime;
                    var position = a.Position;
                    var heading = Vector3.zero;
                    while (budget > 0f && a.Next < a.Path.Count)
                    {
                        var offset = a.Path[a.Next] - position;
                        var distance = offset.magnitude;
                        if (distance > 1e-4f) heading = offset;
                        if (distance <= budget)
                        {
                            position = a.Path[a.Next];
                            budget -= distance;
                            a.Next++;
                            if (a.Flow != null && !StepFlow(a, a.FlowCell)) strayed.Add(i);
                        }
                        else
                        {
                            position += offset * (budget / distance);
                            budget = 0f;
                        }
                    }
                    a.Position = position;
                    if (a.Body == null) continue;
                    heading.y = 0f;
                    if (heading.sqrMagnitude > 1e-6f) a.Body.SetPositionAndRotation(position, Quaternion.LookRotation(heading));
                    else a.Body.position = position;
                }
            }
        }

        static bool InRooms(NavGrid grid, Vector3 world, IReadOnlyList<int> rooms)
        {
            var cell = grid.WorldToCell(world);
            if (!grid.InBounds(cell.x, cell.y)) return false;
            var room = grid.RoomOfCell(grid.Index(cell.x, cell.y));
            for (var i = 0; i < rooms.Count; i++)
            {
                if (rooms[i] == room) return true;
            }
            return false;
        }
    }
}
