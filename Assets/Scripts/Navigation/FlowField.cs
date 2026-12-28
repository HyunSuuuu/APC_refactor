using System;
using System.Collections.Generic;
using UnityEngine;

namespace APC.Navigation
{
    /// <summary>
    /// 목표 하나로 모이는 길 지도 (2026-12-29, 비교용 시제품). 목표에서 거꾸로 퍼뜨려 칸마다 남은 거리와 다음 칸을 든다 —
    /// 한 번 깔면 어느 칸에서 출발하든 탐색 없이 따라간다. 비용 규칙은 <see cref="GridAStar"/>와 같다 (곧은 10 · 대각선 14, 모서리 자르기 금지).
    /// 격자가 바뀌면 낡으므로 버리고 새로 깐다.
    /// </summary>
    public sealed class FlowField
    {
        const ushort Unreached = ushort.MaxValue;
        const int BucketCount = GridAStar.Diagonal + 1; // 한 걸음 비용이 최대 14라 양동이 15개를 돌려 쓰면 힙이 필요 없다

        static readonly List<int>[] Buckets = NewBuckets(); // 까는 동안만 쓴다 (메인 스레드)

        readonly NavGrid grid;
        readonly ushort[] cost;
        readonly sbyte[] step; // 다음 칸 방향 (GridAStar.DirX/DirZ 번호), 목표 · 닿지 못함 = -1

        public FlowField(NavGrid grid)
        {
            this.grid = grid;
            cost = new ushort[grid.Width * grid.Height];
            step = new sbyte[cost.Length];
        }

        public int Goal { get; private set; } = -1;

        public int MemoryBytes => cost.Length * (sizeof(ushort) + sizeof(sbyte));

        /// <summary>goal로 모이는 지도를 깐다. 목표가 막힌 칸이면 false.</summary>
        public bool Build(int goal)
        {
            using (NavMarkers.Flow.Auto())
            {
                Goal = goal;
                Array.Fill(cost, Unreached);
                Array.Fill(step, (sbyte)-1);
                if (!grid.IsWalkable(goal)) return false;

                foreach (var bucket in Buckets) bucket.Clear();
                cost[goal] = 0;
                Buckets[0].Add(goal);
                var waiting = 1;
                for (var here = 0; waiting > 0; here++)
                {
                    var bucket = Buckets[here % BucketCount];
                    waiting -= bucket.Count;
                    foreach (var cell in bucket) // 걸음 비용이 1 ~ 14라 도는 중인 양동이에는 넣지 않는다
                    {
                        if (cost[cell] == here) waiting += Spread(cell, here); // 아니면 더 싼 길로 이미 지나간 칸
                    }
                    bucket.Clear();
                }
                return true;
            }
        }

        int Spread(int cell, int here)
        {
            var added = 0;
            int x = cell % grid.Width, z = cell / grid.Width;
            for (var d = 0; d < 8; d++)
            {
                // cell로 들어오는 칸 = 방향의 반대쪽
                int px = x - GridAStar.DirX[d], pz = z - GridAStar.DirZ[d];
                if (!grid.IsWalkable(px, pz)) continue;
                if (d >= 4 && (!grid.IsWalkable(px, z) || !grid.IsWalkable(x, pz))) continue;
                var total = here + (d >= 4 ? GridAStar.Diagonal : GridAStar.Straight);
                var from = grid.Index(px, pz);
                if (total >= cost[from]) continue; // ushort를 넘는 먼 칸(3km 이상)은 닿지 못함으로 남는다
                cost[from] = (ushort)total;
                step[from] = (sbyte)d;
                Buckets[total % BucketCount].Add(from);
                added++;
            }
            return added;
        }

        /// <summary>다음 칸. 목표이거나 닿지 못하면 -1.</summary>
        public int Next(int cell)
        {
            var d = step[cell];
            return d < 0 ? -1 : cell + GridAStar.DirZ[d] * grid.Width + GridAStar.DirX[d];
        }

        /// <summary>목표까지 남은 거리 (m). 닿지 못하면 무한대.</summary>
        public float Distance(int cell) => cost[cell] == Unreached ? float.PositiveInfinity : cost[cell] * grid.CellSize / GridAStar.Straight;

        static List<int>[] NewBuckets()
        {
            var buckets = new List<int>[BucketCount];
            for (var i = 0; i < BucketCount; i++) buckets[i] = new List<int>();
            return buckets;
        }
    }
}
