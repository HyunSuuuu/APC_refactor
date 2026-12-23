using System.Collections.Generic;
using APC.Rail;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 구역에서 하는 일 (2026-12-23 사용자 "그냥 서성이는 것처럼 보여"): 맵에 실제로 놓인 물건 두 곳 사이를 오간다. 상자는 모습만이고 실제 재고는 그대로다.
    /// 분류기 = 하차장 → 분류기 · 기차역 = 레일 역 → 기차역 · 보온/냉동 = 창고 → 선반, 선반 → 상차장 · 설비 = 설비실 → 고칠 물건.
    /// </summary>
    public sealed partial class TeamShow
    {
        const float BuildingReach = 3.5f; // 건물 가운데에서 서는 자리까지
        const float ObjectReach = 2f;
        const float Haul = 14f;         // 나르는 거리는 이쯤 `임시`

        readonly List<Vector3> docks = new(), shelves = new(), repairs = new();

        /// <summary>집는 곳과 놓는 곳을 새로 고른다. 너무 멀면 걷기만, 너무 가까우면 제자리로 보여서 몇 번 뽑아 `Haul`에 가까운 짝을 쓴다.</summary>
        internal (Vector3 from, Vector3 to) NewRoute(int zone)
        {
            FindPlaces(zone);
            var at = zones[zone].at;
            if (zones[zone].kind == ZoneKind.Pro) return Stand(at, BuildingReach, Pick(repairs, at), ObjectReach);
            if (shelves.Count == 0) return Stand(Pick(docks, at), ObjectReach, at, BuildingReach); // 분류기 · 기차역
            if (docks.Count == 0 || Random.value < 0.5f) return Stand(at, BuildingReach, Pick(shelves, at), ObjectReach);
            var dock = docks[Random.Range(0, docks.Count)];
            var shelf = Pick(shelves, dock);
            if ((shelf - dock).sqrMagnitude < 8f * 8f) return Stand(at, BuildingReach, dock, ObjectReach); // 바로 앞이면 제자리로 보인다 — 창고에서 싣는다
            return Stand(shelf, ObjectReach, dock, ObjectReach);
        }

        /// <summary>물건은 옮길 수 있어 고를 때마다 다시 찾는다 (조마다 25초에 한 번).</summary>
        void FindPlaces(int zone)
        {
            docks.Clear();
            shelves.Clear();
            repairs.Clear();
            var stores = zones[zone].kind == ZoneKind.Work;
            foreach (var placed in PlacedObject.All)
            {
                var p = placed.transform.position;
                if (fan.ZoneAt(p) != zone) continue;
                if (placed.Id.StartsWith("Unload") || placed.Id.StartsWith("Load")) docks.Add(p);
                else if (placed.TryGetComponent<Logistics.Shelf>(out _)) (stores ? shelves : repairs).Add(p);
                else if (placed.Id.StartsWith("Decor")) repairs.Add(p);
            }
            if (docks.Count > 0 || !stores) return;
            foreach (var station in RailStation.All) // 기차역 구역에는 하차장이 없다 — 가까운 레일 역에서 가져온다
                if ((station.transform.position - zones[zone].at).sqrMagnitude < 45f * 45f) docks.Add(station.transform.position);
            if (docks.Count > 0 || shelves.Count > 0) return;
            foreach (var placed in PlacedObject.All) if (placed.Id == "Unload") docks.Add(placed.transform.position); // 역도 없으면 하차장에서
        }

        static Vector3 Pick(List<Vector3> places, Vector3 near)
        {
            if (places.Count == 0) return near + Vector3.forward * 12f;
            var best = places[Random.Range(0, places.Count)];
            for (var i = 0; i < 7; i++)
            {
                var other = places[Random.Range(0, places.Count)];
                if (Off(other) < Off(best)) best = other;
            }
            return best;

            float Off(Vector3 p) => Mathf.Abs(Vector3.Distance(p, near) - Haul);
        }

        /// <summary>서로 마주 보는 쪽 앞에 선다.</summary>
        static (Vector3, Vector3) Stand(Vector3 from, float fromReach, Vector3 to, float toReach)
        {
            var d = to - from;
            d.y = 0f;
            d.Normalize();
            return (from + d * fromReach, to - d * toReach);
        }
    }
}
