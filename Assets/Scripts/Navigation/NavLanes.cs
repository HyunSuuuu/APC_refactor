using System.Collections.Generic;
using UnityEngine;

namespace APC.Navigation
{
    /// <summary>
    /// 같은 길을 가는 알바끼리 겹치지 않게 옆으로 벌린다 (2026-12-29 사용자). A*가 준 길의 출발 · 도착은 그대로 두고 가운데만 옆으로 민다.
    /// 점마다 좌우로 빈 폭(최대 width)을 재고 그 안에서 lane 자리에 세운다 — 한쪽이 벽인 모퉁이에서도 빈 쪽으로 나뉜다. 막히면 원래 길.
    /// </summary>
    public static class NavLanes
    {
        const float Ramp = 1.5f; // 출발 뒤 · 도착 전 이 거리(m)에 걸쳐 벌어지고 모인다
        const float MaxShare = 0.15f; // 짧은 길은 길이의 이만큼까지만 (몇 걸음 거리에서 지그재그가 되지 않게)
        static readonly List<(Vector3 at, Vector3 side)> Points = new();

        /// <summary>번호마다 −1 ~ 1, 이웃한 번호끼리 멀리 떨어지게 (황금비).</summary>
        public static float Of(int index) => Mathf.Repeat(index * 0.618034f, 1f) * 2f - 1f;

        /// <summary>걷는 속도 배수 1 ± spread. 줄(<see cref="Of"/>)과 다른 수열이라 줄 순서대로 빨라지지 않는다.</summary>
        public static float Pace(int index, float spread) => 1f + (Mathf.Repeat(index * 0.7548777f, 1f) * 2f - 1f) * spread;

        /// <summary>path[0] = 출발, 끝 = 도착. 제자리에서 고친다. lane = −1(왼쪽 끝) ~ 1(오른쪽 끝), width = 좌우 각각 최대 (m).</summary>
        public static void Spread(NavGrid grid, List<Vector3> path, float lane, float width)
        {
            var total = 0f;
            for (var i = 1; i < path.Count; i++) total += Vector3.Distance(path[i - 1], path[i]);
            width = Mathf.Min(width, total * MaxShare);
            if (path.Count < 2 || width < 0.01f) return;
            Points.Clear();
            for (var i = 1; i < path.Count; i++)
            {
                Vector3 from = path[i - 1], to = path[i];
                var side = Side(from, to);
                var length = Vector3.Distance(from, to);
                var ramp = Mathf.Min(Ramp, length / 3f);
                if (i == 1) Points.Add((Vector3.MoveTowards(from, to, ramp), side));
                if (i == path.Count - 1) Points.Add((Vector3.MoveTowards(to, from, ramp), side));
                else Points.Add((to, (side + Side(to, path[i + 1])).normalized)); // 꺾이는 곳
            }

            var end = path[^1];
            path.RemoveRange(1, path.Count - 1);
            for (var i = 0; i < Points.Count; i++)
            {
                var (at, side) = Points[i];
                var next = i + 1 < Points.Count ? Points[i + 1].at : end;
                var left = Room(grid, path[^1], at, -side, width, next);
                var right = Room(grid, path[^1], at, side, width, next);
                var moved = at + side * Mathf.Lerp(-left, right, (lane + 1f) * 0.5f);
                path.Add(Clear(grid, path[^1], moved, next) ? moved : at); // 앞 점은 at이 보이는 자리로만 옮겼다
            }
            path.Add(end);
        }

        /// <summary>at에서 side 쪽으로 앞뒤가 보이는 채 밀 수 있는 거리 (width의 1/4 단위).</summary>
        static float Room(NavGrid grid, Vector3 from, Vector3 at, Vector3 side, float width, Vector3 next)
        {
            for (var quarter = 4; quarter > 0; quarter--)
            {
                var distance = width * quarter / 4f;
                if (Clear(grid, from, at + side * distance, next)) return distance;
            }
            return 0f;
        }

        static Vector3 Side(Vector3 from, Vector3 to) => new Vector3(to.z - from.z, 0f, from.x - to.x).normalized;

        static bool Clear(NavGrid grid, Vector3 from, Vector3 via, Vector3 to) => Sees(grid, from, via) && Sees(grid, via, to);

        static bool Sees(NavGrid grid, Vector3 from, Vector3 to)
        {
            Vector2Int a = grid.WorldToCell(from), b = grid.WorldToCell(to);
            return grid.InBounds(a.x, a.y) && grid.InBounds(b.x, b.y) && grid.LineOfSight(grid.Index(a.x, a.y), grid.Index(b.x, b.y));
        }
    }
}
