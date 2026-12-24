using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Logistics;
using UnityEngine;

namespace APC.Rail
{
    /// <summary>
    /// 역 · 기차 전체 질의 (R14 — 원본은 `RailStation`의 정적 목록 · 사전 · 수였다). 전체 맵 씬 스코프에만 있고, 다른 씬은 null.
    /// ① 목적지: 그 상자를 내릴 역 = 받을 곳(분류기 · 빈 적재함 · 그 색 트럭)과 가장 가까운 레일 위 역 (`RouteLife`초 동안 기억).
    /// ② 오가는 수: 역 · 역원 · 기차에 있는 상자 수 — 적재함 · 분류기가 넘치게 보내지 않도록 들고 있는 수처럼 센다 (바뀐 표시가 있을 때만 다시 셈).
    /// </summary>
    public sealed class RailNetwork
    {
        const float RouteLife = 0.5f; // 목적지를 다시 고르는 간격 — 알바 판단마다 적재함 전부를 훑지 않게

        readonly Registry<RailStation> stations;
        readonly Registry<LandmarkSorter> sorters;
        readonly Registry<OutboundBay> outboundBays;
        readonly Warehouse warehouse;
        readonly TrainService trains;

        readonly Dictionary<(ItemDefinition, int origin), (RailStation station, float until)> routes = new(); // 출처는 int로 — 튜플 안 enum은 해시할 때마다 박싱된다
        readonly Dictionary<(ItemDefinition, int origin), int> transit = new();
        readonly List<RailStation> attached = new();
        readonly List<Vector3> points = new();
        readonly List<Vector3> targets = new();
        int unsortedInTransit;
        bool transitDirty = true;

        public RailNetwork(Registry<RailStation> stations, Registry<LandmarkSorter> sorters, Registry<OutboundBay> outboundBays, Warehouse warehouse, TrainService trains)
        {
            this.stations = stations;
            this.sorters = sorters;
            this.outboundBays = outboundBays;
            this.warehouse = warehouse;
            this.trains = trains;
        }

        public Registry<RailStation> Stations => stations;

        /// <summary>역이 놓이거나 치워지거나 레일이 바뀜 — 목적지를 새로 고른다.</summary>
        internal void ForgetRoutes() => routes.Clear();

        // ── 목적지 ───────────────────────────────────────────

        /// <summary>그 상자를 내릴 역. 받을 곳이 없으면 null.</summary>
        public RailStation DestinationOf(ItemDefinition item, CargoOrigin origin)
        {
            var key = (origin is CargoOrigin.Unscanned or CargoOrigin.Cold or CargoOrigin.Green ? null : item, (int)origin);
            if (routes.TryGetValue(key, out var route) && Time.time < route.until) return route.station;
            attached.Clear();
            points.Clear();
            foreach (var station in stations)
            {
                if (!station.OnRail) continue;
                attached.Add(station);
                points.Add(station.transform.position);
            }
            CollectTargets(item, origin);
            var index = RailRouting.Destination(-1, points, targets);
            var found = index >= 0 ? attached[index] : null;
            routes[key] = (found, Time.time + RouteLife);
            return found;
        }

        void CollectTargets(ItemDefinition item, CargoOrigin origin)
        {
            targets.Clear();
            switch (origin)
            {
                case CargoOrigin.Unscanned or CargoOrigin.Cold or CargoOrigin.Green:
                    foreach (var sorter in sorters) if (LandmarkSorter.OriginOf(sorter.Branch) == origin) targets.Add(sorter.Intake.transform.position);
                    break;
                case CargoOrigin.Storage when warehouse != null:
                    foreach (var shelf in warehouse.Shelves) if (shelf.Item == item && shelf.HasSpace) targets.Add(shelf.transform.position);
                    break;
                case CargoOrigin.Shelf:
                    foreach (var bay in outboundBays) if (bay.DockedTruck != null && bay.DockedTruck.Order.GetRemaining(item) > 0) targets.Add(bay.transform.position);
                    break;
            }
        }

        /// <summary>그 레일을 깔면 서는 역이 하나도 없는가 (실린 상자를 돌려놓을 곳이 없어진다).</summary>
        public bool NoneBeside(RailLoop loop)
        {
            if (stations.Count == 0) return false; // 처음 깔 때
            var samples = RailTrack.Points(loop);
            foreach (var station in stations) if (RailTrack.Covers(samples, station.Body, RailStation.RailReach)) return false;
            return true;
        }

        public RailStation Nearest(Vector3 from, RailStation except = null)
        {
            RailStation best = null;
            var bestDistance = float.MaxValue;
            foreach (var station in stations)
            {
                var d = (station.transform.position - from).sqrMagnitude;
                if (station == except || d >= bestDistance) continue;
                best = station;
                bestDistance = d;
            }
            return best;
        }

        // ── 역 · 기차에 있는 상자 수 ─────────────────────────────

        public void MarkTransit() => transitDirty = true;

        public int UnsortedInTransit
        {
            get
            {
                CountTransit();
                return unsortedInTransit;
            }
        }

        public int InTransit(ItemDefinition item, CargoOrigin origin)
        {
            CountTransit();
            return transit.TryGetValue((item, (int)origin), out var n) ? n : 0;
        }

        /// <summary>그 출처 전부 (품목 상관없이).</summary>
        public int InTransit(CargoOrigin origin)
        {
            CountTransit();
            var n = 0;
            foreach (var pair in transit) if (pair.Key.origin == (int)origin) n += pair.Value;
            return n;
        }

        /// <summary>역원이 든 상자 전부 (상자 수 점검).</summary>
        public void ForEachHeld(System.Action<Cargo> visit)
        {
            foreach (var station in stations) station.ForEachHeld(visit);
        }

        void CountTransit()
        {
            if (!transitDirty) return;
            transitDirty = false;
            transit.Clear();
            unsortedInTransit = 0;
            foreach (var station in stations)
            {
                CountPile(station.Boarding.Pile);
                CountPile(station.Arrivals.Pile);
                station.ForEachHeld(countHeld ??= cargo => Count(in cargo.Info));
            }
            if (trains != null) trains.ForEachCargo(countHeld ??= cargo => Count(in cargo.Info));
        }

        System.Action<Cargo> countHeld; // 한 번 만들어 계속 씀 (셀 때마다 람다를 새로 만들지 않게)

        void CountPile(CargoPile pile)
        {
            for (var i = 0; i < pile.Count; i++) Count(in pile[i]);
        }

        void Count(in CargoInfo cargo)
        {
            if (cargo.Origin == CargoOrigin.Unscanned) unsortedInTransit++;
            var key = (cargo.Item, (int)cargo.Origin);
            transit[key] = transit.TryGetValue(key, out var n) ? n + 1 : 1;
        }
    }
}
