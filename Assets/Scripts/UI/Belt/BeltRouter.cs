using System.Collections.Generic;
using APC.Interaction;
using UnityEngine;
using static APC.UI.BeltGeometry;

namespace APC.UI
{
    /// <summary>
    /// 저절로 꺾이는 길 (M50-11, R6-2에서 BeltPlacer에서 뗌) — 누르기 · 막힌 곳 돌아가기.
    /// 그리던 줄(`BeltDraft`)의 마지막 점에서 1m 칸을 따라 막힌 곳을 피해 가장 덜 꺾이는 짧은 길. 가리키는 칸이 그대로면 앞 결과를 쓴다.
    /// </summary>
    sealed class BeltRouter
    {
        const int TurnCost = 4; // 한 번 꺾기 = 4칸 돌아가기와 같은 값 `임시` — 클수록 덜 꺾는다

        readonly BeltDraft draft;
        readonly BeltSiteMap map;
        readonly Data.GameDatabase database;
        readonly List<int>[] buckets = new List<int>[32]; // 값 순서대로 꺼내는 통 (한 걸음 최대 = 1 + TurnCost < 32)
        readonly List<Vector3> route = new();
        readonly List<Vector3> drawnRoute = new();
        int[] routeCost = System.Array.Empty<int>(); // 칸 × 4방향
        int[] routeFrom = System.Array.Empty<int>();
        sbyte[] cellFree = System.Array.Empty<sbyte>(); // 0 = 아직 안 봄, 1 = 놓을 수 있음, −1 = 막힘
        (Vector3 from, int count, int cell, InteractionZone zone, bool exact) routeKey;
        bool routeFound;
        (Vector3 from, int count, Vector3 tap) cellsKey; // cellFree를 계산한 조건 — 끝만 옮기는 동안은 다시 검사하지 않는다 (검사가 길 찾기 시간의 대부분)

        public BeltRouter(BeltDraft draft, BeltSiteMap map, Data.GameDatabase database)
        {
            this.draft = draft;
            this.map = map;
            this.database = database;
        }

        Data.LogisticsConfig Config => database.Logistics;

        /// <summary>그리던 점이 바뀌어 앞 결과 · 칸 검사를 버린다.</summary>
        public void Forget()
        {
            routeKey = default;
            cellsKey = default;
        }

        /// <summary>
        /// 마지막 점에서 target 칸까지 1m 칸을 따라 막힌 곳을 피해 가장 덜 꺾이는 짧은 길 (꺾임 점 + 끝을 output에).
        /// zone이 있으면 그 존 변에 곧게 들어가는 길. exact가 아니면 못 가는 칸일 때 갈 수 있는 가장 가까운 칸까지. 가리키는 칸이 그대로면 앞 결과를 쓴다.
        /// </summary>
        public bool TryRoute(Vector3 target, InteractionZone zone, bool exact, List<Vector3> output)
        {
            output.Clear();
            var points = draft.Points;
            var startZone = draft.StartZone;
            var siteArea = map.Area;
            if (zone == null && !exact) target = siteArea.ClosestPoint(target); // 부지 밖을 가리키면 가장 가까운 안쪽으로
            var size = Config.BeltSnap;
            var p = points[^1]; // 칸은 이 점을 가운데로 나눈다 (1m 바닥 칸과 어긋난 깔린 벨트에서 나눠도 이어지게)
            var x0 = Mathf.FloorToInt((siteArea.min.x - p.x) / size) - 1;
            var z0 = Mathf.FloorToInt((siteArea.min.z - p.z) / size) - 1;
            var w = Mathf.CeilToInt(siteArea.size.x / size) + 4;
            var h = Mathf.CeilToInt(siteArea.size.z / size) + 4;

            int Cell(Vector3 q) // 칸 밖이면 −1
            {
                var x = Mathf.RoundToInt((q.x - p.x) / size) - x0;
                var z = Mathf.RoundToInt((q.z - p.z) / size) - z0;
                return x < 0 || z < 0 || x >= w || z >= h ? -1 : x + z * w;
            }
            Vector3 At(int cell) => new(p.x + (cell % w + x0) * size, 0f, p.z + (cell / w + z0) * size);

            var goal = Cell(target);
            var key = (p, points.Count, goal, zone, exact);
            if (key.Equals(routeKey) && goal >= 0)
            {
                output.AddRange(route);
                return routeFound;
            }
            routeKey = key;
            routeFound = false;
            route.Clear();

            var need = EndStraight + Config.BeltWidth * 0.5f;
            // 존으로 들어가는 네 자리: 변에서 need 이상 떨어진 축 위 칸 → 변
            var gates = new List<(int cell, int into, Vector3 edge)>();
            if (zone != null)
            {
                var rect = BeltSiteMap.EndRect(zone, out var closed);
                var axis = map.EndAxis(zone, rect);
                for (var d = 0; d < 4; d++)
                {
                    var outward = -Directions[d];
                    if (outward == closed) continue; // 분류 작업대 쪽 변 (M54-3)
                    var edge = d % 2 == 0 ? new Vector3(outward.x > 0f ? rect.xMax : rect.xMin, 0f, axis.z) : new Vector3(axis.x, 0f, outward.z > 0f ? rect.yMax : rect.yMin);
                    var cell = Cell(edge + outward * (need + size * 0.5f - 0.01f)); // 반올림해도 need보다 가깝지 않게
                    if (cell < 0) continue;
                    var at = At(cell);
                    if (Mathf.Abs(d % 2 == 0 ? at.z - edge.z : at.x - edge.x) > 0.01f || !draft.SegmentFree(at, edge, zone)) continue;
                    gates.Add((cell, d, edge));
                }
                if (gates.Count == 0) return false;
            }
            else if (exact && (goal < 0 || (At(goal) - target).sqrMagnitude > 0.0001f)) return false;

            var runCap = Mathf.Max(1, Mathf.RoundToInt(MinTurnGap / size));
            var states = w * h * 4 * runCap;
            if (routeCost.Length < states)
            {
                routeCost = new int[states];
                routeFrom = new int[states];
            }
            if (cellFree.Length < w * h) cellFree = new sbyte[w * h];
            System.Array.Fill(routeCost, int.MaxValue);
            var cells = (p, points.Count, draft.EndTap?.Point ?? Vector3.positiveInfinity);
            if (!cells.Equals(cellsKey)) System.Array.Clear(cellFree, 0, cellFree.Length);
            cellsKey = cells;
            for (var i = 0; i < buckets.Length; i++) (buckets[i] ??= new List<int>()).Clear();
            var waiting = 0;

            void Reach(int state, int cost, int from)
            {
                if (cost >= routeCost[state]) return;
                routeCost[state] = cost;
                routeFrom[state] = from;
                buckets[cost % buckets.Length].Add(state);
                waiting++;
            }
            bool Free(int cell)
            {
                if (cellFree[cell] == 0) cellFree[cell] = (sbyte)(draft.CellOpen(At(cell)) ? 1 : -1);
                return cellFree[cell] > 0;
            }

            var first = Cell(p);
            if (first < 0) return false;
            // 상태 = (칸, 방향, 꺾은 뒤 곧게 온 칸 수 1 ~ runCap) — runCap 칸을 와야 다시 꺾을 수 있다 (MinTurnGap)
            int State(int c, int d, int run) => (c * 4 + d) * runCap + Mathf.Clamp(run, 1, runCap) - 1;
            for (var d = 0; d < 4; d++)
            {
                if (points.Count > 1)
                {
                    var run = StraightRun(points, true); // 이미 그린 마지막 꺾임부터
                    if (Vector3.Dot(points[^1] - points[^2], Directions[d]) > 0.01f) Reach(State(first, d, float.IsInfinity(run) ? runCap : Mathf.FloorToInt(run / size + 0.05f)), 0, -1);
                }
                else if (startZone == null) Reach(State(first, d, runCap), 0, -1); // 분리: 깔린 벨트 쪽은 칸 검사가 막는다
                else // 하차 팔레트: 변에서 1칸 곧게 나간 자리부터
                {
                    var extent = d % 2 == 0 ? startZone.WorldRect.width * 0.5f : startZone.WorldRect.height * 0.5f;
                    var n = Mathf.CeilToInt((extent + need - 0.01f) / size);
                    var exit = p + Directions[d] * (n * size);
                    if (Cell(exit) >= 0 && draft.SegmentFree(p, exit, null)) Reach(State(Cell(exit), d, n), Mathf.Min(n, buckets.Length - 1), -1);
                }
            }

            var best = -1;
            var bestEdge = Vector3.zero;
            var bestScore = zone != null ? float.MaxValue : Flat(target - p).sqrMagnitude; // 제자리보다 가까워져야 길
            for (var cost = 0; waiting > 0 && !(zone != null && cost >= bestScore); cost++)
            {
                var bucket = buckets[cost % buckets.Length];
                var arrived = false;
                for (var i = 0; i < bucket.Count; i++)
                {
                    var state = bucket[i];
                    waiting--;
                    if (routeCost[state] != cost) continue; // 더 싼 길로 이미 지나감
                    var cell = state / (4 * runCap);
                    var dir = state / runCap % 4;
                    var straight = state % runCap + 1;
                    if (zone != null)
                    {
                        foreach (var gate in gates)
                        {
                            if (gate.cell != cell || dir == (gate.into + 2) % 4 || dir != gate.into && straight < runCap) continue;
                            var total = cost + (dir == gate.into ? 0 : TurnCost);
                            if (total >= bestScore) continue;
                            bestScore = total;
                            best = state;
                            bestEdge = gate.edge;
                        }
                    }
                    else
                    {
                        var distance = cell == goal ? -1f : Flat(target - At(cell)).sqrMagnitude;
                        if (distance < bestScore - 0.0001f && (cell == goal || !exact))
                        {
                            bestScore = distance;
                            best = state;
                        }
                        if (cell == goal)
                        {
                            arrived = true;
                            break;
                        }
                    }
                    for (var d = 0; d < 4; d++)
                    {
                        if (d == (dir + 2) % 4 || d != dir && straight < runCap) continue;
                        var next = Cell(At(cell) + Directions[d] * size);
                        if (next >= 0 && Free(next)) Reach(State(next, d, d == dir ? straight + 1 : 1), cost + 1 + (d == dir ? 0 : TurnCost), state);
                    }
                }
                bucket.Clear();
                if (arrived) break;
            }
            if (best < 0) return false;

            // 되짚어 꺾이는 점만 남긴다
            if (zone != null) route.Add(bestEdge);
            for (var state = best; state >= 0; state = routeFrom[state]) route.Add(At(state / (4 * runCap)));
            route.Add(p);
            route.Reverse();
            for (var i = route.Count - 2; i > 0; i--)
            {
                if (Vector3.Cross(route[i] - route[i - 1], route[i + 1] - route[i]).sqrMagnitude < 0.0001f) route.RemoveAt(i);
            }
            route.RemoveAt(0);

            // 누르기와 같은 판정으로 한 번 더 (존 예외 · 자기 겹침 · 끝 1칸 곧게)
            drawnRoute.Clear();
            drawnRoute.AddRange(points);
            routeFound = route.Count > 0;
            foreach (var q in route)
            {
                routeFound &= draft.SegmentFree(drawnRoute[^1], q, zone) && !draft.OverlapsSelf(drawnRoute[^1], q, drawnRoute);
                drawnRoute.Add(q);
            }
            draft.TrimStart(drawnRoute);
            routeFound &= draft.BentEndReason(drawnRoute, zone != null) == null;
            if (!routeFound) route.Clear();
            output.AddRange(route);
            return routeFound;
        }
    }
}
