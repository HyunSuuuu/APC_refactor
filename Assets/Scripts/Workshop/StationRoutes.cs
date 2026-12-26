using System.Collections.Generic;
using UnityEngine;

namespace APC.Workshop
{
    /// <summary>작업장 바닥 선 하나가 잇는 것 (2026-12-27 사용자).</summary>
    public enum StationRoute
    {
        None,
        /// <summary>앞 진열대 → 개봉대.</summary>
        Supply,
        /// <summary>개봉대 → 냉장고 · 온장고.</summary>
        Return,
        /// <summary>냉장고 · 온장고 → 조합대.</summary>
        Goods,
    }

    /// <summary>
    /// 작업장 바닥에 긋는 선의 길 찾기 + 메시 (2026-12-27 사용자): 0.5m 점 격자에서 건물 · 작업대를 피해 직각으로만 꺾이는 가장 싼 길. 꺾임 · 다른 종류와 겹침은 비싸고 같은 종류끼리는 싸다 — 한 줄기로 가다 갈라진다.
    /// 막힌 곳도 못 지나는 것이 아니라 아주 비싸다 — 빽빽하게 놓아도 선이 끊기지 않는다. 그림일 뿐 알바의 길이 아니다 (`StaffNav`).
    /// 자리는 모두 건물 기준 (x · z). 쓰는 쪽은 `StationWeb`.
    /// </summary>
    sealed class StationRoutes
    {
        const float Step = 0.5f, Clear = 0.5f; // 격자 간격 · 물건에서 떨어지는 거리 (m)
        const int Walk = 2, Shared = 1, Turn = 7, Near = 4, Crowd = 3, Cross = 8, Unseen = 14, Solid = 40; // 한 점 가는 값 (`임시`)
        const float Width = 0.18f, Bend = 0.45f, TipLength = 0.55f, TipWidth = 0.62f; // 선 굵기 · 모서리 둥글기 · 화살촉 (m, `임시`)
        static readonly Vector2Int[] Ways = { new(1, 0), new(0, 1), new(-1, 0), new(0, -1) };

        /// <summary>선이 물건에 닿는 자리: 격자점 + 그 변의 바깥쪽 방향 + 변 위의 점.</summary>
        readonly struct Port
        {
            public readonly int Point, Out;
            public readonly Vector2 Edge;
            public Port(int point, int outward, Vector2 edge) => (Point, Out, Edge) = (point, outward, edge);
        }

        readonly List<Vector3> verts = new();
        readonly List<Vector2> uvs = new();
        readonly List<int> tris = new();
        readonly List<Port> starts = new(), ends = new();
        readonly Dictionary<int, Port> goals = new();
        readonly List<int>[] queue = new List<int>[128]; // 값이 작은 정수뿐이라 돌려 쓰는 통 줄이면 된다
        Vector2 origin;
        int width, height;
        int[] extra, cost, from;
        StationRoute[] used;
        byte[] crowd;
        Vector2 uv;

        public StationRoutes()
        {
            for (var i = 0; i < queue.Length; i++) queue[i] = new List<int>();
        }

        // ── 판 ─────────────────────────────

        /// <summary>새 판: 이 땅 안에서만 긋는다.</summary>
        public void Begin(Rect land, Vector2 color)
        {
            origin = new Vector2(Mathf.Ceil(land.xMin / Step + 0.5f), Mathf.Ceil(land.yMin / Step + 0.5f)) * Step;
            width = Mathf.FloorToInt((land.xMax - origin.x) / Step - 0.5f) + 1;
            height = Mathf.FloorToInt((land.yMax - origin.y) / Step - 0.5f) + 1;
            var n = width * height;
            if (extra == null || extra.Length != n) (extra, cost, from, used, crowd) = (new int[n], new int[n * 4], new int[n * 4], new StationRoute[n], new byte[n]);
            else foreach (var one in new System.Array[] { extra, used, crowd }) System.Array.Clear(one, 0, n);
            verts.Clear();
            uvs.Clear();
            tris.Clear();
            uv = color;
        }

        Vector2 At(int point) => origin + new Vector2(point % width, point / width) * Step;

        /// <summary>선이 피해 갈 물건.</summary>
        public void Block(Rect solid)
        {
            for (var p = 0; p < extra.Length; p++)
            {
                var gap = Gap(solid, At(p));
                if (gap <= 0f) extra[p] = Solid;
                else if (gap < Clear - 0.01f) extra[p] = Mathf.Max(extra[p], Near);
            }
        }

        /// <summary>되도록 비켜 갈 곳 (발판).</summary>
        public void Avoid(Rect area) => Raise(area, Near);

        /// <summary>건물에 가려 화면에 안 보이는 바닥 — 조금 돌더라도 보이는 데로.</summary>
        public void Hide(Rect area) => Raise(area, Unseen);

        void Raise(Rect area, int value)
        {
            for (var p = 0; p < extra.Length; p++) if (area.Contains(At(p))) extra[p] = Mathf.Max(extra[p], value);
        }

        static float Gap(Rect r, Vector2 p) => Mathf.Max(Mathf.Max(r.xMin - p.x, p.x - r.xMax), Mathf.Max(r.yMin - p.y, p.y - r.yMax));

        // ── 닿는 자리 ─────────────────────────────

        public void ClearPorts()
        {
            starts.Clear();
            ends.Clear();
        }

        public void StartAt(Rect solid, Rect? within = null) => Touch(solid, within, starts);
        public void EndAt(Rect solid, Rect? within = null) => Touch(solid, within, ends);

        // 네 변의 바깥 첫 격자 줄. within = 변에서 이 안에 드는 곳만 (집는 자리 · 넣는 자리)
        void Touch(Rect solid, Rect? within, List<Port> into)
        {
            for (var way = 0; way < 4; way++)
            {
                var outward = Ways[way];
                var across = outward.x != 0;
                var edge = way switch { 0 => solid.xMax, 1 => solid.yMax, 2 => solid.xMin, _ => solid.yMin };
                var sign = across ? outward.x : outward.y;
                var from0 = across ? origin.x : origin.y;
                var row = (edge + sign * Clear - from0) / Step;
                var line = sign > 0 ? Mathf.CeilToInt(row - 0.01f) : Mathf.FloorToInt(row + 0.01f);
                if (line < 0 || line >= (across ? width : height)) continue;
                for (var k = 0; k < (across ? height : width); k++)
                {
                    var point = across ? k * width + line : line * width + k;
                    var at = At(point);
                    var along = across ? at.y : at.x;
                    if (along < (across ? solid.yMin : solid.xMin) + 0.3f || along > (across ? solid.yMax : solid.xMax) - 0.3f) continue;
                    var on = across ? new Vector2(edge, along) : new Vector2(along, edge);
                    if (within is { } w && !w.Contains(on)) continue;
                    into.Add(new Port(point, way, on));
                }
            }
        }

        // ── 길 찾기 ─────────────────────────────

        /// <summary>지금 자리들 사이에 선 하나를 긋는다. 그은 길 (물건 가장자리 → 가장자리), 못 그으면 null.</summary>
        public List<Vector2> Draw(StationRoute kind)
        {
            goals.Clear();
            foreach (var end in ends) goals[end.Point * 4 + (end.Out + 2) % 4] = end; // 물건 쪽을 보고 도착
            System.Array.Fill(cost, int.MaxValue);
            foreach (var bucket in queue) bucket.Clear();
            var waiting = 0;
            foreach (var start in starts) Reach(start.Point * 4 + start.Out, extra[start.Point] + Other(start.Point, kind), -1);
            for (var now = 0; waiting > 0; now++)
            {
                var bucket = queue[now % queue.Length];
                for (var i = 0; i < bucket.Count; i++)
                {
                    var state = bucket[i];
                    waiting--;
                    if (cost[state] != now) continue; // 더 싼 길로 이미 지나갔다
                    if (goals.TryGetValue(state, out var goal)) return Finish(state, goal, kind);
                    int point = state / 4, way = state % 4;
                    Reach(point * 4 + (way + 1) % 4, now + Turn, state);
                    Reach(point * 4 + (way + 3) % 4, now + Turn, state);
                    int x = point % width + Ways[way].x, z = point / width + Ways[way].y;
                    if (x < 0 || z < 0 || x >= width || z >= height) continue;
                    var next = z * width + x;
                    Reach(next * 4 + way, now + (used[next] == kind ? Shared : Walk) + extra[next] + Other(next, kind), state);
                }
                bucket.Clear();
            }
            return null;

            void Reach(int state, int value, int before)
            {
                if (value >= cost[state]) return;
                cost[state] = value;
                from[state] = before;
                queue[value % queue.Length].Add(state);
                waiting++;
            }
        }

        int Other(int point, StationRoute kind)
            => used[point] != StationRoute.None && used[point] != kind ? Cross : (crowd[point] & ~(1 << (int)kind)) != 0 ? Crowd : 0;

        List<Vector2> Finish(int state, Port goal, StationRoute kind)
        {
            var points = new List<Vector2> { goal.Edge };
            var first = state;
            for (var s = state; s >= 0; s = from[s])
            {
                var at = At(s / 4);
                if (points[^1] != at) points.Add(at);
                Mark(s / 4, kind);
                first = s;
            }
            foreach (var start in starts)
            {
                if (start.Point * 4 + start.Out != first) continue;
                points.Add(start.Edge);
                break;
            }
            points.Reverse();
            for (var i = points.Count - 2; i > 0; i--) // 곧은 구간은 양 끝만
                if (Mathf.Abs(Cross2(points[i] - points[i - 1], points[i + 1] - points[i])) < 0.001f) points.RemoveAt(i);
            Arrow(points);
            return points;
        }

        static float Cross2(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        void Mark(int point, StationRoute kind)
        {
            used[point] = kind;
            foreach (var way in Ways)
            {
                int x = point % width + way.x, z = point / width + way.y;
                if (x >= 0 && z >= 0 && x < width && z < height) crowd[z * width + x] |= (byte)(1 << (int)kind);
            }
        }

        // ── 그리기 ─────────────────────────────

        /// <summary>모서리가 둥근 사각 선 (분류대 임시 자리와 같은 모양).</summary>
        public void Frame(Rect r) => Stroke(new List<Vector2>
        {
            new(r.center.x, r.yMin), new(r.xMin, r.yMin), new(r.xMin, r.yMax), new(r.xMax, r.yMax), new(r.xMax, r.yMin), new(r.center.x, r.yMin),
        });

        void Arrow(List<Vector2> points)
        {
            var tip = points[^1];
            var way = (tip - points[^2]).normalized;
            var side = new Vector2(way.y, -way.x) * (TipWidth * 0.5f);
            var foot = tip - way * TipLength;
            var i = verts.Count;
            Vert(tip);
            Vert(foot + side);
            Vert(foot - side);
            tris.AddRange(new[] { i, i + 1, i + 2 });
            Stroke(new List<Vector2>(points) { [points.Count - 1] = foot + way * 0.1f });
        }

        void Stroke(List<Vector2> points)
        {
            var path = new List<Vector2> { points[0] };
            for (var i = 1; i < points.Count - 1; i++) // 모서리를 굽힌다
            {
                Vector2 before = points[i - 1] - points[i], after = points[i + 1] - points[i];
                var r = Mathf.Min(Bend, before.magnitude * 0.5f, after.magnitude * 0.5f);
                Vector2 a = points[i] + before.normalized * r, b = points[i] + after.normalized * r;
                for (var k = 0; k <= 6; k++) path.Add(Vector2.Lerp(Vector2.Lerp(a, points[i], k / 6f), Vector2.Lerp(points[i], b, k / 6f), k / 6f));
            }
            path.Add(points[^1]);
            for (var i = 0; i < path.Count; i++)
            {
                var way = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                var side = new Vector2(way.y, -way.x) * (Width * 0.5f);
                Vert(path[i] - side);
                Vert(path[i] + side);
                if (i == 0) continue;
                var n = verts.Count;
                tris.AddRange(new[] { n - 4, n - 2, n - 3, n - 3, n - 2, n - 1 });
            }
        }

        void Vert(Vector2 at)
        {
            verts.Add(new Vector3(at.x, 0f, at.y));
            uvs.Add(uv);
        }

        /// <summary>지금까지 그은 것을 메시에.</summary>
        public void Bake(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            var up = new Vector3[verts.Count];
            System.Array.Fill(up, Vector3.up);
            mesh.SetNormals(up);
            mesh.SetTriangles(tris, 0);
        }
    }
}
