using System.Collections.Generic;
using System.Linq;
using APC.Data;
using APC.Logistics;
using APC.Rail;
using APC.Site;
using APC.Staff;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 기차 상자 수 점검 (Play용, 전체 맵): 트럭 · 분류기를 멈추고 메인 색 자리에 상자를 넣은 뒤, 점검이 알바 대신 싣고 내리면서
    /// 레일 바꾸기 10번 · 역 옮기기 5번 · 역 빼기 1번 · 기차 줄이기를 한다. 상자가 사라지거나 늘지 않고, 한 칸에 한 종류만 있고, 내린 상자는 다시 안 실려야 한다. 약 30초.
    /// R14: 원본 정적 Instance · 목록 → 실행 중 씬 컨테이너(`DebugServices`)에서 꺼낸다.
    /// </summary>
    static class TrainCargoCheck
    {
        static T Get<T>() where T : class => Core.DebugServices.Get<T>();

        const int Boxes = 30;

        [MenuItem("APC/Test/기차 상자 수 점검")]
        static async void Run()
        {
            var stations = EditorApplication.isPlaying ? Get<Core.Registry<RailStation>>() : null;
            var trains = EditorApplication.isPlaying ? Get<TrainService>() : null;
            var staff = EditorApplication.isPlaying ? Get<StaffService>() : null;
            if (stations == null || trains == null || stations.Count < 2 || trains.Running == 0 || staff != null && staff.Workers.Count > 0)
            {
                Debug.LogWarning("[기차] NewGame Play에서 기차를 연 뒤, 알바가 없을 때 실행하세요");
                return;
            }
            await Awaitable.WaitForSecondsAsync(0.2f); // 방금 연 역이 레일에서 자리를 잡게
            var stopped = new List<Behaviour>();
            stopped.AddRange(Object.FindObjectsByType<InboundBay>(FindObjectsSortMode.None));
            stopped.AddRange(Object.FindObjectsByType<OutboundBay>(FindObjectsSortMode.None));
            var main = LandmarkSorter.Of(Get<Core.Registry<LandmarkSorter>>(), CargoBranch.Main);
            var warehouse = Get<Warehouse>();
            var network = Get<RailNetwork>();
            foreach (var one in stopped) one.enabled = false;

            var baseline = Everywhere(trains, warehouse);
            var lines = main.Lines.Where(l => l.Kind == StorageKind.Sorted && warehouse.GetShelfFreeSpace(l.Item) > 0).ToArray();
            for (var i = 0; i < Boxes; i++)
            {
                var line = lines[i % lines.Length];
                var cargo = Get<CargoPool>().Spawn(line.Item, CargoState.Normal, line.transform, Vector3.up);
                cargo.Origin = CargoOrigin.Storage;
                line.Store(cargo);
            }
            var expected = baseline + Boxes;
            var failed = 0;
            var rode = 0;
            var unloaded = 0;

            void Fail(string what)
            {
                failed++;
                Debug.LogError($"[기차] {what}");
            }

            void Check(string when)
            {
                rode = Mathf.Max(rode, Riding(trains));
                if (Everywhere(trains, warehouse) != expected) Fail($"상자 수가 다름 — {when}: {expected} → {Everywhere(trains, warehouse)}");
                if (trains.MixedCars > 0) Fail($"한 칸에 두 종류 — {when}");
            }

            // 알바 대신: 서 있는 기차에 역 앞 분류기 상자를 싣고, 내릴 상자는 내려 제자리로 돌려놓는다 (선반이 차서 실을 것이 없어지지 않게)
            void Serve()
            {
                foreach (var station in stations)
                {
                    if (!trains.StoppedAt(station)) continue;
                    if (trains.HasFor(station))
                    {
                        var cargo = trains.Unload(station, station.transform.position);
                        if (station.Boards(cargo) || trains.CanLoad(station, cargo)) Fail("방금 내린 상자를 다시 실으려 함");
                        network.HomeOf(cargo).Store(cargo);
                        unloaded++;
                        continue;
                    }
                    if (station.Sorter == null) continue;
                    foreach (var line in station.Sorter.Lines)
                    {
                        if (line.Pile.Count == 0 || !trains.CanLoad(station, in line.Pile[line.Pile.Count - 1]) || line.TakeForShelves() is not { } cargo) continue;
                        trains.Load(station, cargo);
                        break;
                    }
                }
            }

            async Awaitable ServeFor(float seconds, bool untilRiding)
            {
                var limit = Time.time + seconds;
                while (Time.time < limit && !(untilRiding && Riding(trains) >= 4))
                {
                    Serve();
                    await Awaitable.NextFrameAsync();
                }
            }

            var (owned, cars, speed) = (trains.Owned, trains.Cars, trains.Speed);
            trains.Configure(2, cars, 60f); // 1분 안에 끝나게 빨리 돈다
            var config = Get<FullMap>().Config;
            var castle = config.Castle;
            var usual = castle ? CenterMap.Track(Get<GameDatabase>().Center.Layout) : config.DefaultRail;
            var track = Get<RailTrack>();
            Vector2Int[] other = castle
                ? new Vector2Int[] { new(33, -9), new(87, -9), new(87, -60), new(99, -60), new(99, -99), new(60, -99), new(60, -78), new(33, -78) }
                : new Vector2Int[] { new(38, -28), new(75, -28), new(75, -65), new(82, -65), new(82, -80), new(46, -80), new(46, -72), new(38, -72) };
            await ServeFor(5f, false);
            for (var i = 0; i < 10; i++)
            {
                await ServeFor(5f, true);
                Check($"레일 바꾸기 {i + 1} 전");
                if (!track.Set(i % 2 == 0 ? other : usual, out var why)) Fail($"레일을 못 바꿈 — {why}");
                if (Riding(trains) > 0) Fail("레일을 바꿨는데 기차에 상자가 남음");
                Check($"레일 바꾸기 {i + 1}");
            }
            var south = stations.OrderBy(s => s.transform.position.z).First();
            for (var i = 0; i < 5; i++)
            {
                await ServeFor(5f, true);
                south.transform.position += Vector3.right * (i % 2 == 0 ? -4f : 4f);
                Check($"역 옮기기 {i + 1}");
            }
            await ServeFor(5f, true);
            south.gameObject.SetActive(false);
            Check("역 빼기");
            await ServeFor(1.5f, false);
            Check("역 뺀 뒤 돌기");
            south.gameObject.SetActive(true);
            await ServeFor(5f, true);
            trains.Configure(1, cars, 60f);
            Check("기차 줄이기");
            trains.Configure(owned, cars, speed);
            if (rode < 4) Fail("상자가 탄 채로 바꿔 보지 못함");
            if (unloaded == 0) Fail("한 개도 내려 보지 못함");
            foreach (var one in stopped) one.enabled = true;
            if (failed == 0) Debug.Log($"[기차] 상자 수 점검 통과 — {Boxes}개, 한꺼번에 탄 상자 최대 {rode}개, 내린 상자 {unloaded}개");
        }

        static int Riding(TrainService trains)
        {
            var n = 0;
            trains.ForEachCargo(_ => n++);
            return n;
        }

        /// <summary>더미 · 선반 · 기차에 실제로 들어 있는 상자 수.</summary>
        static int Everywhere(TrainService trains, Warehouse warehouse)
            => Object.FindObjectsByType<SharedStorage>(FindObjectsSortMode.None).Sum(s => s.Pile.Count) + warehouse.Shelves.Sum(s => s.Count.CurrentValue) + Riding(trains);
    }
}
