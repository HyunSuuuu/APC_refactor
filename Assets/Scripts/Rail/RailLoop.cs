using System.Collections.Generic;
using UnityEngine;

namespace APC.Rail
{
    /// <summary>
    /// 이어진 레일 고리 (Full_설계 3.1, 계산만): 1m 격자 모서리 → 직선 + 반지름 3m 90° 곡선. 거리(m)로 자리와 앞 방향을 얻는다.
    /// 거리 0 = 첫 모서리의 곡선이 끝난 자리.
    /// </summary>
    public sealed class RailLoop
    {
        public const float Radius = 3f;
        /// <summary>레일 폭의 절반 (m).</summary>
        public const float HalfWidth = 0.8f;
        const float ArcLength = Radius * Mathf.PI * 0.5f;

        /// <summary>조각 하나. Turn 0 = 직선, 1 = 오른쪽 · −1 = 왼쪽 90° 곡선.</summary>
        public readonly struct Piece
        {
            public readonly Vector3 Start, Direction;
            public readonly int Turn;
            public readonly float Length, At;

            public Piece(Vector3 start, Vector3 direction, int turn, float length, float at)
            {
                Start = start;
                Direction = direction;
                Turn = turn;
                Length = length;
                At = at;
            }

            public Vector3 Side => new Vector3(Direction.z, 0f, -Direction.x) * Turn; // 도는 쪽 (직선이면 0)
        }

        readonly List<Piece> pieces = new();

        public IReadOnlyList<Piece> Pieces => pieces;
        public IReadOnlyList<Vector2Int> Corners { get; private set; }
        public float Length { get; private set; }

        /// <summary>모서리(1m 칸, x · z)를 차례로 이어 고리를 만든다 — 마지막은 첫 모서리로 닫힌다. 못 만들면 why.</summary>
        public static bool TryBuild(IReadOnlyList<Vector2Int> corners, out RailLoop loop, out string why)
        {
            loop = null;
            why = null;
            var c = new List<Vector2Int>(corners);
            for (var i = c.Count - 1; i >= 0 && c.Count > 2; i--) // 곧은 줄 위의 점은 모서리가 아니다
            {
                var before = c[i] - c[(i + c.Count - 1) % c.Count];
                var after = c[(i + 1) % c.Count] - c[i];
                if (before.x * after.y == before.y * after.x && before.x * after.x + before.y * after.y >= 0) c.RemoveAt(i);
            }
            if (c.Count < 4)
            {
                why = "처음 자리로 돌아와 이어지게 그려 주세요";
                return false;
            }
            var n = c.Count;
            for (var i = 0; i < n; i++)
            {
                var a = c[i];
                var b = c[(i + 1) % n];
                var next = c[(i + 2) % n] - b;
                var d = b - a;
                if (d.x != 0 && d.y != 0 || d.x * next.y == d.y * next.x) // 비스듬하거나 되돌아감
                {
                    why = "처음 자리로 돌아와 이어지게 그려 주세요";
                    return false;
                }
                if (Mathf.Abs(d.x) + Mathf.Abs(d.y) < Radius * 2f)
                {
                    why = "꺾는 곳 사이가 6m보다 짧아요";
                    return false;
                }
                for (var j = i + 2; j < n; j++) // 이웃하지 않은 줄끼리 닿으면 안 됨
                {
                    if (i == 0 && j == n - 1 || !Strip(a, b).Overlaps(Strip(c[j], c[(j + 1) % n]))) continue;
                    why = "레일끼리 겹쳐요";
                    return false;
                }
            }

            loop = new RailLoop { Corners = c };
            for (var i = 0; i < n; i++)
            {
                var a = World(c[i]);
                var b = World(c[(i + 1) % n]);
                var dir = (b - a).normalized;
                var next = (World(c[(i + 2) % n]) - b).normalized;
                loop.Add(a + dir * Radius, dir, 0, Vector3.Distance(a, b) - Radius * 2f);
                loop.Add(b - dir * Radius, dir, Vector3.Cross(dir, next).y > 0f ? 1 : -1, ArcLength);
            }
            return true;
        }

        static Vector3 World(Vector2Int p) => new(p.x, 0f, p.y);

        static Rect Strip(Vector2Int a, Vector2Int b)
        {
            var min = Vector2.Min(a, b) - Vector2.one * HalfWidth;
            return new Rect(min, Vector2.Max(a, b) + Vector2.one * HalfWidth - min);
        }

        void Add(Vector3 start, Vector3 direction, int turn, float length)
        {
            if (length < 0.001f) return; // 모서리 사이가 딱 6m면 직선 없음
            pieces.Add(new Piece(start, direction, turn, length, Length));
            Length += length;
        }

        /// <summary>거리(고리 길이로 나눈 나머지)의 자리와 앞 방향.</summary>
        public void Sample(float distance, out Vector3 position, out Quaternion rotation)
        {
            distance = Mathf.Repeat(distance, Length);
            var i = pieces.Count - 1;
            while (i > 0 && pieces[i].At > distance) i--;
            var piece = pieces[i];
            var along = distance - piece.At;
            rotation = Quaternion.LookRotation(piece.Direction);
            if (piece.Turn == 0)
            {
                position = piece.Start + piece.Direction * along;
                return;
            }
            var angle = along / Radius;
            position = piece.Start + piece.Side * (Radius * (1f - Mathf.Cos(angle))) + piece.Direction * (Radius * Mathf.Sin(angle));
            rotation = Quaternion.Euler(0f, piece.Turn * angle * Mathf.Rad2Deg, 0f) * rotation;
        }

        /// <summary>world에서 가장 가까운 레일 위 자리의 거리.</summary>
        public float Nearest(Vector3 world)
        {
            var best = float.MaxValue;
            var result = 0f;
            foreach (var piece in pieces)
            {
                var offset = world - piece.Start;
                offset.y = 0f;
                float along;
                if (piece.Turn == 0) along = Mathf.Clamp(Vector3.Dot(offset, piece.Direction), 0f, piece.Length);
                else
                {
                    var fromCenter = offset - piece.Side * Radius;
                    var angle = Mathf.Atan2(Vector3.Dot(fromCenter, piece.Direction), -Vector3.Dot(fromCenter, piece.Side));
                    along = Mathf.Clamp(angle * Radius, 0f, piece.Length);
                }
                Sample(piece.At + Mathf.Min(along, piece.Length - 0.0001f), out var p, out _);
                var gap = new Vector2(p.x - world.x, p.z - world.z).sqrMagnitude;
                if (gap >= best) continue;
                best = gap;
                result = piece.At + along;
            }
            return result;
        }
    }
}
