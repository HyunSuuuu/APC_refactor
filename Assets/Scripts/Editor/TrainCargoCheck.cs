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
    /// 기차 상자 수 점검 (Play용, 전체 맵): 트럭을 멈추고 역에 상자를 넣은 뒤 레일 바꾸기 10번 · 역 옮기기 5번 · 역 빼기 1번을 하며
    /// 상자가 하나도 사라지거나 늘지 않는지 본다. 약 30초. 성공은 `통과`.
    /// R14: 원본 정적 Instance · 목록 → 실행 중 씬 컨테이너(`DebugServices`)에서 꺼낸다.
    /// </summary>
    static class TrainCargoCheck
    {
        const int Boxes = 30;

        [MenuItem("APC/Test/기차 상자 수 점검")]
        static T Get<T>() where T : class => Core.DebugServices.Get<T>();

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
            foreach (var bay in Object.FindObjectsByType<InboundBay>(FindObjectsSortMode.None)) bay.enabled = false;
            foreach (var bay in Object.FindObjectsByType<OutboundBay>(FindObjectsSortMode.None)) bay.enabled = false;
            var baseline = InPiles(trains);
            var north = stations.OrderByDescending(s => s.transform.position.z).First();
            var south = stations.OrderBy(s => s.transform.position.z).First();
            for (var i = 0; i < Boxes; i++)
            {
                var cargo = Get<CargoPool>().Spawn(null, CargoState.Normal, north.transform, Vector3.up);
                cargo.MarkUnsorted(SharedStorage.PickInboundItem(Get<Core.Registry<SharedStorage>>(), Get<Core.Registry<OutboundBay>>(), Get<Warehouse>(), Get<GameDatabase>(), Get<Core.LevelProgress>().Level.CurrentValue));
                cargo.Origin = CargoOrigin.Unscanned;
                north.Boarding.Store(cargo);
            }
            var expected = baseline + Boxes;
            var failed = 0;
            var rode = 0;

            void Check(string when)
            {
                var riding = 0;
                trains.ForEachCargo(_ => riding++);
                rode = Mathf.Max(rode, riding);
                if (InPiles(trains) == expected) return;
                failed++;
                Debug.LogError($"[기차] 상자 수가 다름 — {when}: {expected} → {InPiles(trains)}");
            }

            async Awaitable UntilRiding()
            {
                var limit = Time.time + 5f;
                while (Time.time < limit)
                {
                    await Awaitable.NextFrameAsync();
                    var riding = 0;
                    trains.ForEachCargo(_ => riding++);
                    if (riding >= 4) return;
                }
            }

            var (owned, cars, speed) = (trains.Owned, trains.Cars, trains.Speed);
            trains.Configure(2, cars, 60f); // 점검을 1분 안에 — 상자가 타고 있을 때 바꾸도록 빨리 돈다
            await Awaitable.WaitForSecondsAsync(0.5f);
            var usual = Get<FullMap>().Config.DefaultRail;
            var track = Get<RailTrack>();
            Vector2Int[] other = { new(38, -28), new(75, -28), new(75, -65), new(82, -65), new(82, -80), new(46, -80), new(46, -72), new(38, -72) };
            for (var i = 0; i < 10; i++)
            {
                await UntilRiding();
                Check($"레일 바꾸기 {i + 1} 전");
                if (!track.Set(i % 2 == 0 ? other : usual, out var why))
                {
                    failed++;
                    Debug.LogError($"[기차] 레일을 못 바꿈 — {why}");
                }
                Check($"레일 바꾸기 {i + 1}");
            }
            for (var i = 0; i < 5; i++)
            {
                await UntilRiding();
                south.transform.position += Vector3.right * (i % 2 == 0 ? -4f : 4f);
                Check($"역 옮기기 {i + 1}");
            }
            await UntilRiding();
            south.HandOver();
            south.gameObject.SetActive(false);
            Check("역 빼기");
            await Awaitable.WaitForSecondsAsync(1.5f);
            south.gameObject.SetActive(true);
            Check("역 다시 놓기");
            trains.Configure(owned, cars, speed);
            Check("기차 1대 줄임");
            if (rode < 4)
            {
                failed++;
                Debug.LogError("[기차] 상자가 탄 채로 바꿔 보지 못함");
            }
            foreach (var bay in Object.FindObjectsByType<InboundBay>(FindObjectsSortMode.None)) bay.enabled = true;
            foreach (var bay in Object.FindObjectsByType<OutboundBay>(FindObjectsSortMode.None)) bay.enabled = true;
            if (failed == 0) Debug.Log($"[기차] 상자 수 점검 통과 — {Boxes}개, 한꺼번에 탄 상자 최대 {rode}개");
        }

        /// <summary>더미(역 · 분류기 · 색별 자리)와 기차에 실제로 들어 있는 상자 수.</summary>
        static int InPiles(TrainService trains)
        {
            var n = Object.FindObjectsByType<SharedStorage>(FindObjectsSortMode.None).Sum(s => s.Pile.Count);
            trains.ForEachCargo(_ => n++);
            Get<RailNetwork>().ForEachHeld(_ => n++);
            return n;
        }
    }
}
