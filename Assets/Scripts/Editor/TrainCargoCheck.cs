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
    /// </summary>
    static class TrainCargoCheck
    {
        const int Boxes = 30;

        [MenuItem("APC/Test/기차 상자 수 점검")]
        static async void Run()
        {
            if (!EditorApplication.isPlaying || RailStation.All.Count < 2 || TrainService.Instance.Running == 0 || StaffService.Instance.Workers.Count > 0)
            {
                Debug.LogWarning("[기차] NewGame Play에서 기차를 연 뒤, 알바가 없을 때 실행하세요");
                return;
            }
            await Awaitable.WaitForSecondsAsync(0.2f); // 방금 연 역이 레일에서 자리를 잡게
            foreach (var bay in Object.FindObjectsByType<InboundBay>(FindObjectsSortMode.None)) bay.enabled = false;
            foreach (var bay in Object.FindObjectsByType<OutboundBay>(FindObjectsSortMode.None)) bay.enabled = false;
            var baseline = InPiles();
            var north = RailStation.All.OrderByDescending(s => s.transform.position.z).First();
            var south = RailStation.All.OrderBy(s => s.transform.position.z).First();
            for (var i = 0; i < Boxes; i++)
            {
                var cargo = CargoPool.Instance.Spawn(null, CargoState.Normal, north.transform, Vector3.up);
                cargo.MarkUnsorted(SharedStorage.PickInboundItem());
                cargo.Origin = CargoOrigin.Unscanned;
                north.Boarding.Store(cargo);
            }
            var expected = baseline + Boxes;
            var failed = 0;
            var rode = 0;

            void Check(string when)
            {
                var riding = 0;
                TrainService.Instance.ForEachCargo(_ => riding++);
                rode = Mathf.Max(rode, riding);
                if (InPiles() == expected) return;
                failed++;
                Debug.LogError($"[기차] 상자 수가 다름 — {when}: {expected} → {InPiles()}");
            }

            async Awaitable UntilRiding()
            {
                var limit = Time.time + 5f;
                while (Time.time < limit)
                {
                    await Awaitable.NextFrameAsync();
                    var riding = 0;
                    TrainService.Instance.ForEachCargo(_ => riding++);
                    if (riding >= 4) return;
                }
            }

            var trains = TrainService.Instance;
            var (owned, cars, speed) = (trains.Owned, trains.Cars, trains.Speed);
            trains.Configure(2, cars, 60f); // 점검을 1분 안에 — 상자가 타고 있을 때 바꾸도록 빨리 돈다
            await Awaitable.WaitForSecondsAsync(0.5f);
            var usual = FullMap.Instance.Config.DefaultRail;
            Vector2Int[] other = { new(38, -28), new(75, -28), new(75, -65), new(82, -65), new(82, -80), new(46, -80), new(46, -72), new(38, -72) };
            for (var i = 0; i < 10; i++)
            {
                await UntilRiding();
                Check($"레일 바꾸기 {i + 1} 전");
                if (!RailTrack.Instance.Set(i % 2 == 0 ? other : usual, out var why))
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
        static int InPiles()
        {
            var n = Object.FindObjectsByType<SharedStorage>(FindObjectsSortMode.None).Sum(s => s.Items.Count);
            TrainService.Instance.ForEachCargo(_ => n++);
            RailStation.ForEachHeld(_ => n++);
            return n;
        }
    }
}
