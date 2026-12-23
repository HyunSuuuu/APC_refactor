using System;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 사장실을 꼭짓점으로 부지를 부채꼴 구역으로 나눈다 (`TeamShow`). 이웃 구역과의 경계는 두 방향의 한가운데.
    /// 각도는 라디안, 0 = +z(북), 시계 방향.
    /// </summary>
    public sealed class FanSectors
    {
        public static readonly Rect Site = Rect.MinMaxRect(42f, -78f, 78f, -30f); // [최종 형태] 3 × 4 부지 (x, z)
        const float Turn = Mathf.PI * 2f;

        readonly Vector2 center;
        readonly float[] from, width; // 구역마다 시작 각도 · 폭

        public FanSectors(Vector3 office, Vector3[] at)
        {
            center = new Vector2(office.x, office.z);
            var angles = Array.ConvertAll(at, p => Mathf.Repeat(Mathf.Atan2(p.x - office.x, p.z - office.z), Turn));
            var order = new int[at.Length];
            for (var i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) => angles[a].CompareTo(angles[b]));
            from = new float[at.Length];
            width = new float[at.Length];
            for (var i = 0; i < order.Length; i++)
            {
                var before = Mathf.Repeat(angles[order[i]] - angles[order[(i + order.Length - 1) % order.Length]], Turn) * 0.5f;
                var after = Mathf.Repeat(angles[order[(i + 1) % order.Length]] - angles[order[i]], Turn) * 0.5f;
                from[order[i]] = angles[order[i]] - before;
                width[order[i]] = before + after;
            }
        }

        public static Vector3 Direction(float angle) => new(Mathf.Sin(angle), 0f, Mathf.Cos(angle));

        /// <summary>구역 안의 각도. t 0 ~ 1 = 시작 경계 ~ 끝 경계.</summary>
        public float Angle(int zone, float t) => from[zone] + width[zone] * t;

        public int ZoneAt(Vector3 p)
        {
            var angle = Mathf.Atan2(p.x - center.x, p.z - center.y);
            for (var i = 0; i < from.Length; i++) if (Mathf.Repeat(angle - from[i], Turn) < width[i]) return i;
            return 0;
        }

        /// <summary>사장실에서 그 방향으로 부지 끝(margin 안쪽)까지의 거리.</summary>
        public float Reach(float angle, float margin)
        {
            float x = Mathf.Sin(angle), z = Mathf.Cos(angle), reach = float.MaxValue;
            if (x > 1e-4f) reach = Mathf.Min(reach, (Site.xMax - margin - center.x) / x);
            if (x < -1e-4f) reach = Mathf.Min(reach, (Site.xMin + margin - center.x) / x);
            if (z > 1e-4f) reach = Mathf.Min(reach, (Site.yMax - margin - center.y) / z);
            if (z < -1e-4f) reach = Mathf.Min(reach, (Site.yMin + margin - center.y) / z);
            return reach;
        }

        public Vector3 Point(float angle, float distance) => new Vector3(center.x, 0f, center.y) + Direction(angle) * distance;

        /// <summary>u · v(0 ~ 1)로 고르는 구역 안의 자리. 넓이에 고르게 퍼진다.</summary>
        public Vector3 Spot(int zone, float u, float v, float inner, float margin)
        {
            var angle = Angle(zone, Mathf.Lerp(0.1f, 0.9f, u));
            return Point(angle, Mathf.Lerp(inner, Reach(angle, margin), Mathf.Sqrt(v)));
        }
    }
}
