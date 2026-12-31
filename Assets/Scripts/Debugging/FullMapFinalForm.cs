using System.Collections;
using APC.Core;
using APC.Data;
using APC.Rail;
using APC.Site;
using APC.Staff;
using UnityEngine;

namespace APC.Debugging
{
    /// <summary>
    /// 물류센터 [최종 형태] — `DebugMenu`가 끝 단계까지 넓힌 뒤 부른다: 배치표(`CenterLayout.csv`)대로 가득 채우고, 돈으로 여는 것을 모두 열고, 알바를 채운다 (N1-7).
    /// 부를 때마다 만들고 컨테이너가 주입한다 (`Spawn.Resolver.Inject`).
    /// </summary>
    sealed class FullMapFinalForm
    {
        [VContainer.Inject] SiteGrid grid;
        [VContainer.Inject] StaffService staff;
        [VContainer.Inject] Registry<PlacedObject> placedObjects;
        [VContainer.Inject] CenterArranger center;
        [VContainer.Inject] CastleWorks works;
        [VContainer.Inject] Registry<Logistics.OutboundBay> outboundBays;
        [VContainer.Inject] Registry<RailStation> railStations;

        const int MostPerRole = 20; // 가득 찬 센터에서 직무마다 채우는 알바 (선반 자리는 59개) `임시`

        /// <summary>컨테이너로 주입한 새 것.</summary>
        public static FullMapFinalForm Create()
        {
            var form = new FullMapFinalForm();
            Spawn.Resolver.Inject(form);
            return form;
        }

        /// <summary>train = 기차역 · 기찻길 · 기차도 (끄면 구간 13의 시작).</summary>
        public IEnumerator Build(bool train = true)
        {
            center.PlaceFull(train);
            yield return null;
            yield return null; // 새 랜드마크의 Start 뒤
            foreach (var landmark in Object.FindObjectsByType<TrainLandmark>(FindObjectsSortMode.None)) landmark.DebugMax();
            works.DebugMax();
            grid.NotifyMoved();
            foreach (var role in new[] { StaffRole.Unload, StaffRole.Scan, StaffRole.Sort, StaffRole.Pick, StaffRole.Repair, StaffRole.Wrap })
                for (var i = Mathf.Min(staff.SlotCount(role), MostPerRole) - staff.CountRole(role); i > 0; i--) staff.Spawn(role);
            yield return null;
            Debug.Log($"[센터] 최종 형태 10 × 10: 하차 {placedObjects.CountPlaced("Unload")} · 상차 {outboundBays.Count} · 적재함 {Object.FindObjectsByType<Logistics.Shelf>(FindObjectsSortMode.None).Length} · 역 {railStations.Count} · 알바 {staff.Workers.Count}명");
        }
    }
}
