using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using UnityEngine;

namespace APC.Rail
{
    /// <summary>
    /// 역 · 기차 전체 질의 (R14 — 원본은 `RailStation`의 정적 목록 · 사전 · 수였다). 전체 맵 씬 스코프에만 있고, 다른 씬은 null.
    /// ① 내릴 구역(`District`, 원본 2026-12-24): 상자는 역이 아니라 구역에 내린다. 받을 곳(분류기 투입구 · 그 품목 적재함)의 빈자리 − 그리로 정해진 상자(기차 + 손)가 가장 많은 구역 (`RouteLife`초 동안 기억).
    /// ② 오가는 수: 기차에 실린 상자 수 — 적재함 · 분류기가 넘치게 보내지 않도록 들고 있는 수처럼 센다 (바뀐 표시가 있을 때만 다시 셈).
    /// </summary>
    public sealed class RailNetwork
    {
        const float RouteLife = 0.5f; // 내릴 구역을 다시 고르는 간격 — 알바 판단마다 적재함 전부를 훑지 않게

        readonly Registry<RailStation> stations;
        readonly Registry<LandmarkSorter> sorters;
        readonly Registry<Interactor> people;
        readonly Warehouse warehouse;
        readonly TrainService trains;
        readonly FullMap fullMap;

        readonly Dictionary<BoxKind, (int district, float until)> routes = new();
        readonly Dictionary<(ItemDefinition, int origin), int> transit = new(); // 출처는 int로 — 튜플 안 enum은 해시할 때마다 박싱된다
        readonly List<(int district, int room)> rooms = new();
        readonly System.Action<Cargo> countOne;
        int unsortedInTransit;
        bool transitDirty = true;
        int lastStation;

        public RailNetwork(Registry<RailStation> stations, Registry<LandmarkSorter> sorters, Registry<Interactor> people, Warehouse warehouse, TrainService trains, FullMap fullMap)
        {
            this.stations = stations;
            this.sorters = sorters;
            this.people = people;
            this.warehouse = warehouse;
            this.trains = trains;
            this.fullMap = fullMap;
            countOne = Count; // 한 번 만들어 계속 씀 (셀 때마다 람다를 새로 만들지 않게)
        }

        public Registry<RailStation> Stations => stations;

        bool Castle => fullMap != null && fullMap.Config.Castle;

        /// <summary>역 구역 번호 = 놓인 차례 (원본 정적 lastNumber — 이 씬 서비스가 지니므로 씬마다 1부터).</summary>
        internal int NextStationNumber() => ++lastStation;

        /// <summary>역이 놓이거나 치워지거나 레일이 바뀜 — 구역을 새로 고르고, 실린 상자의 내릴 구역도 다시 본다.</summary>
        internal void StationsMoved()
        {
            routes.Clear();
            if (trains != null) trains.Rebind();
        }

        /// <summary>그 레일을 깔면 서는 역이 하나도 없는가 (실린 상자를 돌려놓을 곳이 없어진다).</summary>
        public bool NoneBeside(RailLoop loop)
        {
            if (stations.Count == 0) return false; // 처음 깔 때
            var samples = RailTrack.Points(loop);
            foreach (var station in stations) if (station.Reaches(samples)) return false;
            return true;
        }

        // ── 내릴 구역 ─────────────────────────────────────────

        /// <summary>그 자리가 든 구역 = 레일에 닿은 가장 가까운 역의 구역. 성 맵 적재함은 위 · 아래로 나뉜다.</summary>
        internal int DistrictAt(Vector3 at, bool shelf)
        {
            if (shelf && Castle) return (int)ShelfZone(at);
            RailStation best = null;
            foreach (var station in stations)
                if (station.OnRail && (best == null || (station.transform.position - at).sqrMagnitude < (best.transform.position - at).sqrMagnitude)) best = station;
            return best != null ? best.District : 0;
        }

        /// <summary>선반은 위 · 아래 두 구역으로 나눈다 (배치표의 보관 구역 두 곳 사이) `임시`.</summary>
        static WorkZone ShelfZone(Vector3 at) => at.z > -55f ? WorkZone.Middle : WorkZone.Lower;

        /// <summary>정차 지점이 맡을 구역 (새 물류센터): 가장 가까운 분류기 · 선반의 구역. at으로 가장 가까운 것의 자리도 준다. 아무것도 없으면 가운데 구역.</summary>
        internal WorkZone ZoneBeside(Vector3 from, out Vector3 at)
        {
            var best = float.MaxValue;
            var zone = WorkZone.Middle;
            at = from;
            foreach (var sorter in sorters)
            {
                var d = (sorter.transform.position - from).sqrMagnitude;
                if (d < best) (best, zone, at) = (d, WorkZone.Sorter, sorter.transform.position);
            }
            if (warehouse != null)
                foreach (var shelf in warehouse.Shelves)
                {
                    var d = (shelf.transform.position - from).sqrMagnitude;
                    if (d < best) (best, zone, at) = (d, ShelfZone(shelf.transform.position), shelf.transform.position);
                }
            return zone;
        }

        /// <summary>그 구역에 서는 역이 있는가.</summary>
        internal bool HasStop(int district)
        {
            foreach (var station in stations) if (station.OnRail && station.District == district) return true;
            return false;
        }

        /// <summary>그 종류를 내릴 구역: 받을 곳의 빈자리 − 그리로 정해진 상자(기차 + 손)가 가장 많은 곳. 없으면 0.</summary>
        public int DistrictFor(ItemDefinition item, CargoOrigin origin)
        {
            CollectRooms(item, origin);
            var kind = BoxKind.Of(item, origin);
            for (var i = rooms.Count - 1; i >= 0; i--)
            {
                var (district, room) = rooms[i];
                if (!HasStop(district)) rooms.RemoveAt(i);
                else rooms[i] = (district, room - BoundTo(district, kind, true));
            }
            return TrainRules.PickDistrict(rooms);
        }

        /// <summary>`DistrictFor` 뒤 남은 구역별 빈자리 (`RailStation.CollectWaiting`). 다음에 부르면 바뀐다.</summary>
        internal List<(int district, int room)> LastRooms => rooms;

        /// <summary>기차에서 내리면 정해진 구역에 바로 놓을 자리가 있는가 (알바가 든 채 서 있지 않게).</summary>
        internal bool RoomNow(in CargoInfo cargo)
        {
            CollectRooms(cargo.Item, cargo.Origin);
            foreach (var (district, room) in rooms)
                if (district == cargo.District) return room > BoundTo(district, BoxKind.Of(cargo.Item, cargo.Origin), false);
            return false;
        }

        /// <summary>구역마다 그 종류를 받을 곳의 빈자리 합 → rooms.</summary>
        void CollectRooms(ItemDefinition item, CargoOrigin origin)
        {
            rooms.Clear();
            if (stations.Count == 0) return;
            if (origin is CargoOrigin.Unscanned or CargoOrigin.Cold or CargoOrigin.Green)
            {
                foreach (var sorter in sorters)
                    if (LandmarkSorter.OriginOf(sorter.Branch) == origin) AddRoom(DistrictAt(sorter.transform.position, false), sorter.Intake.Capacity - sorter.Intake.Pile.Count);
            }
            else if (origin == CargoOrigin.Storage && warehouse != null)
            {
                foreach (var shelf in warehouse.Shelves) if (shelf.Item == item) AddRoom(DistrictAt(shelf.transform.position, true), shelf.FreeSpace);
            }
        }

        void AddRoom(int district, int room)
        {
            for (var i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].district != district) continue;
                rooms[i] = (district, rooms[i].room + room);
                return;
            }
            rooms.Add((district, room));
        }

        /// <summary>그 구역으로 정해진 상자 수 (손, onTrain이면 기차 위도).</summary>
        int BoundTo(int district, BoxKind kind, bool onTrain)
        {
            var n = onTrain && trains != null ? trains.CountBound(district, kind) : 0;
            foreach (var who in people)
            {
                if (who.Stack == null) continue;
                foreach (var cargo in who.Stack.Items) if (cargo.District == district && BoxKind.Of(cargo.Item, cargo.Origin).Equals(kind)) n++;
            }
            return n;
        }

        /// <summary>`DistrictFor`를 잠깐 기억한 값 (알바 판단용).</summary>
        internal int RouteOf(ItemDefinition item, CargoOrigin origin)
        {
            var kind = BoxKind.Of(item, origin);
            if (routes.TryGetValue(kind, out var route) && Time.time < route.until) return route.district;
            var district = DistrictFor(item, origin);
            routes[kind] = (district, Time.time + RouteLife);
            return district;
        }

        /// <summary>그 상자를 태울 수 있는 가장 가까운 역. 없으면 null (기차가 없는 동안도).</summary>
        public RailStation NearestFor(Cargo cargo, Vector3 from)
        {
            RailStation best = null;
            if (trains == null || trains.Running == 0) return null;
            foreach (var station in stations)
                if (station.Boards(cargo) && (best == null || (station.transform.position - from).sqrMagnitude < (best.transform.position - from).sqrMagnitude)) best = station;
            return best;
        }

        /// <summary>걸어서 나르기보다 기차가 충분히 나은가 (새 물류센터, GDD 7.8): 가장 가까운 받을 곳까지와 정차 지점까지를 견준다.</summary>
        public bool WorthRiding(ItemDefinition item, CargoOrigin origin, Vector3 from, Vector3 station)
        {
            var near = float.MaxValue;
            if (origin == CargoOrigin.Storage)
            {
                if (warehouse != null)
                    foreach (var shelf in warehouse.Shelves)
                        if (shelf.Item == item && shelf.FreeSpace > 0) near = Mathf.Min(near, Flat(shelf.transform.position - from));
            }
            else
                foreach (var sorter in sorters)
                    if (LandmarkSorter.OriginOf(sorter.Branch) == origin) near = Mathf.Min(near, Flat(sorter.transform.position - from));
            return TrainRules.Rides(near, Flat(station - from));
        }

        static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;

        /// <summary>기차에서 내린 상자를 그 자리에 놓아도 되는가 — 정해진 구역 안의 적재함 · 투입구만.</summary>
        internal bool InDistrict(in CargoInfo cargo, Vector3 at, bool shelf) => cargo.District == 0 || cargo.District == DistrictAt(at, shelf);

        /// <summary>그 구역의 분류기. 없으면 null.</summary>
        public LandmarkSorter SorterIn(int district)
        {
            foreach (var sorter in sorters) if (DistrictAt(sorter.transform.position, false) == district) return sorter;
            return null;
        }

        /// <summary>기차에 실렸던 상자를 되돌려 놓을 자리: 분류 전 → 메인 투입구, 창고행 → 메인 옆 창고행 자리, 분류됨 → 그 종류가 나오는 자리 (원본 `SharedStorage.HomeOf`).</summary>
        public SharedStorage HomeOf(Cargo cargo)
        {
            var main = LandmarkSorter.Of(sorters, CargoBranch.Main);
            if (cargo.Origin is CargoOrigin.Cold or CargoOrigin.Green && main.Intake.TransferOf(cargo.Branch) is { } transfer) return transfer;
            if (cargo.Origin == CargoOrigin.Storage)
            {
                foreach (var line in main.Lines) if (line.Kind == StorageKind.Sorted && line.Item == cargo.Item) return line;
                foreach (var sorter in sorters)
                    foreach (var line in sorter.Lines) if (line.Kind == StorageKind.Sorted && line.Item == cargo.Item) return line;
            }
            return main.Intake;
        }

        // ── 기차에 실린 상자 수 ─────────────────────────────

        /// <summary>기차 짐이 바뀌었다 — 수와 내릴 구역을 다시 센다.</summary>
        public void MarkTransit()
        {
            transitDirty = true;
            routes.Clear();
        }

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

        void CountTransit()
        {
            if (!transitDirty) return;
            transitDirty = false;
            transit.Clear();
            unsortedInTransit = 0;
            if (trains != null) trains.ForEachCargo(countOne);
        }

        void Count(Cargo cargo)
        {
            if (cargo.Origin == CargoOrigin.Unscanned) unsortedInTransit++;
            var key = (cargo.Item, (int)cargo.Origin);
            transit[key] = transit.TryGetValue(key, out var n) ? n + 1 : 1;
        }
    }
}
