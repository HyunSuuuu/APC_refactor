using System.Collections.Generic;
using UnityEngine;

namespace APC.UI
{
    /// <summary>벨트 설치 화면이 같이 쓰는 규칙 값 · 선 계산 (R6-2, 옛 BeltPlacer 안).</summary>
    static class BeltGeometry
    {
        public const float EndStraight = 1f;  // 존에 붙는 끝 곧은 길이 m (M40-9 `임시`, 타일 1칸)
        public const float MinTurnGap = 2f;   // 꺾임과 꺾임 사이 곧은 길이 m — 짧으면 앞뒤 곡선 모델(반지름 0.5)이 겹친다 (2026-12-16 사용자) `임시`
        public const float OverlayHeight = 0.04f;
        public const float PathHeight = 0.08f;
        public static readonly Vector3[] Directions = { Vector3.right, Vector3.forward, Vector3.left, Vector3.back }; // (d + 2) % 4 = 반대쪽

        public static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        public static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            var t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>이웃한 두 꺾임 사이 곧은 길이 중 가장 짧은 것. 꺾임이 둘 미만이면 무한.</summary>
        public static float ShortestTurnGap(List<Vector3> line)
        {
            var shortest = float.PositiveInfinity;
            var dir = Vector3.zero;
            var corner = Vector3.zero;
            var hasCorner = false;
            for (var i = 1; i < line.Count; i++)
            {
                var step = line[i] - line[i - 1];
                step.y = 0f;
                var length = step.magnitude;
                if (length < 0.001f) continue;
                var d = step / length;
                if (dir != Vector3.zero && Vector3.Dot(dir, d) < 0.99f)
                {
                    if (hasCorner) shortest = Mathf.Min(shortest, Flat(line[i - 1] - corner).magnitude);
                    corner = line[i - 1];
                    hasCorner = true;
                }
                dir = d;
            }
            return shortest;
        }

        /// <summary>끝(앞 또는 뒤)에서 처음 꺾이는 점까지 곧은 길이. 안 꺾이면 무한.</summary>
        public static float StraightRun(List<Vector3> line, bool fromEnd)
        {
            var n = line.Count;
            Vector3 At(int i) => line[fromEnd ? n - 1 - i : i];
            var run = 0f;
            var dir = Vector3.zero;
            for (var i = 1; i < n; i++)
            {
                var step = At(i) - At(i - 1);
                var length = step.magnitude;
                if (length < 0.001f) continue; // 같은 점이 두 번(Z 모양 가운데 등)
                if (dir == Vector3.zero) dir = step / length;
                else if (Vector3.Dot(dir, step / length) < 0.99f) return run;
                run += length;
            }
            return float.PositiveInfinity;
        }

        public static bool InsideAny(List<Rect> rects, Vector3 p)
        {
            foreach (var rect in rects)
            {
                if (rect.Contains(new Vector2(p.x, p.z))) return true;
            }
            return false;
        }
    }
}
