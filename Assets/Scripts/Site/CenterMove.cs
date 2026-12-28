using System.Collections.Generic;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 땅이 넓어질 때 놓인 것들이 갈 자리 (N1-2, GDD 4.2). 순수 계산 — 테스트 `CenterMoveTests`.
    /// 주요 건물 · 게이트는 가까운 벽을 따라간다(`CenterMap.Follow` — 차례와 간격이 줄지 않아 서로 겹칠 일이 없다). 하위 건물은 제 주요 건물과 같은 만큼 가므로
    /// 다른 것과 겹칠 수 있다 → 범위 안의 가장 가까운 빈자리 → 없으면 보관함.
    /// </summary>
    public static class CenterMove
    {
        const float Step = Data.ObjectDefinition.Cell;
        const float Touch = 0.05f; // 배치 화면 판정과 같게 — 딱 맞닿는 것은 겹침이 아니다

        const float Beside = 6f;    // 이 안의 건물을 따라간다 (m) `임시`

        /// <summary>놓인 것 하나. 사각형은 모두 제 자리(<see cref="At"/>) 기준.</summary>
        public sealed class Item
        {
            public string Id;
            public Vector3 At;
            public Rect Body;    // 몸체
            public Rect Solid;   // 막는 바닥 — 주요 건물은 모델이 선 자리, 나머지는 몸체와 같다
            public Rect[] Zones; // 작업 자리
            public Item Parent;  // 하위 건물의 주요 건물 (없으면 null)
            public Rect Range;   // 주요 건물의 본체 + 범위

            public Vector3 To;   // 갈 자리
            public bool Stored;  // 놓을 자리가 없어 보관함으로
        }

        /// <summary>모두의 갈 자리를 정한다.</summary>
        public static void Plan(IReadOnlyList<Item> items, Rect before, Rect after)
        {
            var settled = new List<Item>();
            foreach (var item in items)
            {
                item.Stored = false;
                if (item.Parent != null) continue;
                item.To = item.Id == CenterMap.Castle ? new Vector3(after.center.x, item.At.y, after.center.y) : CenterMap.Follow(item.At, before, after);
                settled.Add(item);
            }
            var clashing = new List<Item>();
            foreach (var item in items)
            {
                if (item.Parent == null) continue;
                item.To = item.At + item.Parent.To - item.Parent.At;
                if (Fits(item, settled, after)) settled.Add(item);
                else clashing.Add(item);
            }
            foreach (var item in clashing)
            {
                item.Stored = !FindSpot(item, settled, after);
                if (!item.Stored) settled.Add(item);
            }
        }

        /// <summary>아무 자리 p가 옮겨 갈 곳 (알바 · 플레이어): 가장 가까운 건물 · 선반과 함께, 둘레에 아무것도 없으면 가까운 벽을 따라.</summary>
        public static Vector3 Shift(Vector3 p, IReadOnlyList<Item> items, Rect before, Rect after)
        {
            Item best = null;
            var nearest = Beside * Beside;
            foreach (var item in items)
            {
                if (item.Stored) continue;
                var body = Move(item.Body, item.At);
                var dx = Mathf.Max(body.xMin - p.x, p.x - body.xMax, 0f);
                var dz = Mathf.Max(body.yMin - p.z, p.z - body.yMax, 0f);
                var distance = dx * dx + dz * dz;
                if (distance >= nearest) continue;
                nearest = distance;
                best = item;
            }
            return best != null ? p + best.To - best.At : CenterMap.Follow(p, before, after);
        }

        static bool FindSpot(Item item, List<Item> settled, Rect land)
        {
            var start = item.To;
            var rings = Mathf.CeilToInt(Mathf.Max(item.Parent.Range.width, item.Parent.Range.height) / Step);
            for (var r = 1; r <= rings; r++)
            {
                var best = int.MaxValue;
                var spot = start;
                for (var x = -r; x <= r; x++)
                for (var z = -r; z <= r; z++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != r || x * x + z * z >= best) continue;
                    item.To = start + new Vector3(x, 0f, z) * Step;
                    if (!Fits(item, settled, land)) continue;
                    best = x * x + z * z;
                    spot = item.To;
                }
                if (best == int.MaxValue) continue;
                item.To = spot;
                return true;
            }
            return false;
        }

        /// <summary>하위 건물이 갈 자리에 놓일 수 있나: 땅 · 범위 안이고 아무것과도 안 부딪힘.</summary>
        static bool Fits(Item item, List<Item> settled, Rect land)
        {
            var body = Move(item.Body, item.To);
            if (!Holds(land, body) || !Holds(Move(item.Parent.Range, item.Parent.To), body)) return false;
            foreach (var other in settled) if (Clash(item, other)) return false;
            return true;
        }

        /// <summary>갈 자리에서 둘이 부딪히나: 몸체끼리 겹치거나 한쪽이 다른 쪽의 작업 자리를 덮는다. 하위 건물은 제 주요 건물의 본체 바닥에 설 수 있다.</summary>
        public static bool Clash(Item a, Item b)
        {
            if (Overlaps(Move(IsSubOf(b, a) ? a.Solid : a.Body, a.To), Move(IsSubOf(a, b) ? b.Solid : b.Body, b.To))) return true;
            return Covers(a, b) || Covers(b, a);
        }

        static bool IsSubOf(Item sub, Item main) => sub.Parent != null && sub.Parent.Id == main.Id; // 같은 종류가 둘이면 어느 쪽 바닥이든 (배치 화면과 같게)

        static bool Covers(Item blocker, Item owner)
        {
            var solid = Move(blocker.Solid, blocker.To);
            foreach (var zone in owner.Zones) if (Overlaps(solid, Move(zone, owner.To))) return true;
            return false;
        }

        public static Rect Move(Rect rect, Vector3 to) => new(rect.x + to.x, rect.y + to.z, rect.width, rect.height);

        public static bool Holds(Rect outer, Rect inner)
            => inner.xMin >= outer.xMin - 0.01f && inner.xMax <= outer.xMax + 0.01f && inner.yMin >= outer.yMin - 0.01f && inner.yMax <= outer.yMax + 0.01f;

        static bool Overlaps(Rect a, Rect b) => a.xMin < b.xMax - Touch && b.xMin < a.xMax - Touch && a.yMin < b.yMax - Touch && b.yMin < a.yMax - Touch;
    }
}
