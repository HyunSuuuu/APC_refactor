using System.Collections;
using System.Collections.Generic;
using APC.Contracts;
using APC.Core;
using APC.Data;
using APC.Orders;
using APC.Site;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 하차 트럭 도착 · 차량 대기열 (GDD 7.1, M13-9). **M56-6 (2026-12-16, 레벨디자인 v2)**: 산 하차 트럭(`PlayerUpgrades.UnloadTrucks`)만 온다 —
    /// 하차장마다 고르게 나눠(1곳 최대 `inboundTrucksPerDock`) 트럭마다 다 내리고 떠난 뒤 `GetInboundReturn(단계)`초 뒤 다시 온다(처음은 바로).
    /// 옛 M46-4: 칸마다 `inboundArrivalInterval`마다 끝없이 옴.
    /// 대기 줄은 **하차 칸마다 그 칸 앞**(도로 너머)에 하나씩 (2026-11-25 — 멀리 있는 한 줄은 안 보였다).
    /// 비어 기다리는 칸이면 바로 넘기고, 아니면 그 칸 줄 뒤에 선다(칸마다 최대 `inboundQueueSize`).
    /// 하차장에 넘기는 것은 하차 파트(1)와 사무실 전에만 (PartService.InboundOpen, 2026-11-19). 상차 파트 동안 도착한 트럭은 줄에서 기다린다.
    /// 트럭 색은 도착할 때 정한다. SiteGrid 오브젝트에 붙는다 (줄 자리는 월드 좌표, InboundBay.LineSlot).
    /// </summary>
    public sealed class InboundQueue : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Logistics.InboundBay> inboundBays; // R3-1
        [Inject] APC.Core.PlayerUpgrades upgrades; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] Warehouse warehouse; // R2-5
        [Inject] Site.FullMap fullMap; // 새 물류센터: 게이트마다 1대 · 첫 하차 알바를 놓으면 시작 (N2-1)
        [Inject] Staff.StaffService staff;
        const float AppearDuration = 0.25f;

        [SerializeField] InboundTruck truckPrefab;
        [SerializeField, Min(1f), Tooltip("대기 자리 간격 (m)")] float spacing = 7f;
        [SerializeField, Tooltip("대기 자리 표시 재질 (반투명, M_TruckWaitSlot). 빌드에서 Shader.Find는 셰이더가 빠져 null — 에셋으로 둔다")] Material markerMaterial;


        readonly Dictionary<InboundBay, List<InboundTruck>> lines = new(); // 하차 칸 → 그 칸 앞 대기 줄 (0 = 맨 앞)
        readonly Dictionary<InboundBay, int> markers = new(); // 하차 칸 → 만든 대기 자리 표시 수
        readonly List<InboundBay> waiting = new();
        readonly Dictionary<InboundBay, List<float>> fleets = new(); // 하차 칸 → 배정된 트럭마다 다시 올 수 있는 시각 (나가 있음 = MaxValue, M56-6)
        readonly Dictionary<InboundTruck, (InboundBay bay, int slot)> slotOf = new(); // 나가 있는 트럭 → 그 칸 · 자리
        int arrived; // 만든 하차 트럭 수 (첫 대 = 튜토리얼 트럭)
        int docked;  // 하차장에 넘긴 트럭 수
        bool started; // 새 물류센터: 첫 하차 알바를 놓았다 — 그 뒤로는 알바가 없어도 온다

        /// <summary>디버그 메뉴: 다음 도착 트럭을 황금 트럭으로.</summary>
        public static bool ForceGoldenNext;

        /// <summary>타이쿤 시험: 돌아오는 시간 없이 바로 다시 온다 (TycoonTest가 켬, 이 오브젝트가 사라지면 꺼짐).</summary>
        public static bool FillAtOnce;

        List<InboundTruck> LineOf(InboundBay bay)
        {
            if (!lines.TryGetValue(bay, out var line)) lines[bay] = line = new List<InboundTruck>();
            return line;
        }

        int Waiting
        {
            get
            {
                var n = 0;
                foreach (var line in lines.Values) n += line.Count;
                return n;
            }
        }

        /// <summary>그 줄의 트럭을 모두 회차 (칸이 사라질 때): 바깥쪽(트럭 앞)으로 빠져나가며 작아진 뒤 사라짐.</summary>
        void SendAway(List<InboundTruck> line)
        {
            foreach (var truck in line)
            {
                var t = truck.transform;
                t.DOKill();
                DOTween.Sequence().SetLink(truck.gameObject)
                    .Append(t.DOMove(t.position + t.forward * spacing * 3f, 0.8f).SetEase(Ease.InCubic))
                    .Join(t.DOScale(0f, 0.8f).SetEase(Ease.InBack))
                    .OnComplete(() => TruckPool.Release(truck));
            }
            line.Clear();
        }

        void OnDestroy()
        {
            FillAtOnce = false;
        }

        IEnumerator Start()
        {
            var config = database.Logistics;
            // 동시에 나오는 최대 = 줄 합계 + 칸마다 1대(주차 또는 떠나는 중). 트럭 TMP Awake 비용을 시작 때 (풀 최대 64에서 잘림)
            // shortcut: 시작 때 있는 칸만 센다 — 확장으로 칸이 늘면 그만큼은 도중에 만든다
            if (truckPrefab != null) TruckPool.Prewarm(truckPrefab, config.InboundQueueSize + inboundBays.Count);

            while (true)
            {
                yield return null;
                // 트럭 = 일반(선반이 하나라도 있을 때) · 황금 (GDD 6.2, 2026-11-24 — 색 뽑기 · 3대 연속 삭제).
                if (truckPrefab == null || !Site.StartSequence.TrucksOpen || !Ready()) continue; // 상차 1을 지어야 시작 (옛 GDD 9.6)
                var bays = inboundBays;
                if (bays.Count == 0) continue;
                var center = fullMap.IsCenter(); // 새 물류센터는 트럭을 따로 안 산다 — 게이트마다 1대 (GDD 7.1)
                var perDock = center ? 1 : config.InboundTrucksPerDock;
                var total = center ? bays.Count : Mathf.Min(upgrades.UnloadTrucks, bays.Count * perDock);
                for (var i = 0; i < bays.Count; i++)
                {
                    // 산 대수를 칸마다 고르게 (앞 칸부터 1대씩 더, M56-6)
                    var bay = bays[i];
                    var fleet = FleetOf(bay);
                    var share = Mathf.Min(perDock, total / bays.Count + (i < total % bays.Count ? 1 : 0));
                    while (fleet.Count < share) fleet.Add(0f); // 새로 산 트럭은 바로 옴
                    while (fleet.Count > share) fleet.RemoveAt(fleet.Count - 1);
                    if (LineOf(bay).Count >= config.InboundQueueSize) continue;
                    var slot = fleet.FindIndex(at => at <= Time.time);
                    if (slot < 0) continue;
                    fleet[slot] = float.MaxValue;
                    slotOf[Arrive(bay, config)] = (bay, slot);
                    if (FillAtOnce) break; // 한 프레임에 한 대 (풀에서 꺼내므로 끊김 없음)
                }
            }
        }

        List<float> FleetOf(InboundBay bay)
        {
            if (!fleets.TryGetValue(bay, out var fleet)) fleets[bay] = fleet = new List<float>();
            return fleet;
        }

        /// <summary>트럭이 다 내리고 떠난다 (InboundBay): 그 자리는 돌아오는 시간 뒤 다시 온다 (M56-6).</summary>
        public void Returned(InboundTruck truck)
        {
            if (!slotOf.Remove(truck, out var at) || !fleets.TryGetValue(at.bay, out var fleet) || at.slot >= fleet.Count) return;
            fleet[at.slot] = FillAtOnce ? 0f : Time.time + database.Logistics.GetInboundReturn(upgrades.UnloadStage);
        }

        /// <summary>트럭이 올 때가 됐나: 새 물류센터 = 첫 알바를 하차 게이트에 놓은 뒤 (GDD 7.1), 그 밖 = 선반이 하나라도 있을 때.</summary>
        bool Ready() => fullMap.IsCenter() ? started = started || staff.CountRole(StaffRole.Unload) > 0 : AnyShelf();

        bool AnyShelf()
        {
            foreach (var c in database.Companies)
            {
                if (!c.IsLarge && warehouse.HasShelf(c.Items[0])) return true;
            }
            return false;
        }

        InboundTruck Arrive(InboundBay target, LogisticsConfig config)
        {
                var truck = TruckPool.Get(truckPrefab, transform);
                var tutorialTruck = arrived++ == 0 && (!Site.StartSequence.OfficeBuilt || fullMap.IsCenter()); // 새 물류센터도 첫 트럭은 보통 트럭. 튜토리얼 트럭: 황금 없음 (상자는 평소 30, `튜토리얼_v2` 설정 — M56-12)
                var step = upgrades.UnloadStage - 1; // 하차 트럭 단계 (M56-6, 강화는 M56-7)
                truck.LoadNormal(config.GetNormalTruckCapacity(step));
                if (!tutorialTruck && (ForceGoldenNext || Random.value < database.GoldenTruck.Chance)) truck.MakeGolden(); // 황금 트럭 (GDD 7.9)
                ForceGoldenNext = false;

                var line = LineOf(target);
                var t = truck.transform;
                t.localScale = Vector3.zero; // 줄 자리(또는 칸 앞)에서 커지며 나타남
                if (line.Count == 0 && CanDock && waiting.Remove(target))
                {
                    docked++;
                    t.SetPositionAndRotation(target.LineSlot(0, spacing), target.LineRotation);
                    target.Receive(truck);
                }
                else
                {
                    t.SetPositionAndRotation(target.LineSlot(line.Count, spacing), target.LineRotation);
                    t.DOScale(1f, AppearDuration).SetEase(Ease.OutBack).SetLink(truck.gameObject);
                    line.Add(truck);
                    EnsureMarkers(target, line.Count);
                }
                return truck;
        }

        /// <summary>빈 하차 칸이 트럭을 달라고 한다. 그 칸 줄에 있으면 맨 앞을 넘기고(줄은 한 칸씩 당김), 없으면 다음 도착 때 넘긴다.</summary>
        public void Request(InboundBay bay)
        {
            if (LineOf(bay).Count == 0 || !CanDock)
            {
                if (!waiting.Contains(bay)) waiting.Add(bay);
                return;
            }
            Dispatch(bay);
        }

        /// <summary>하차 파트가 다시 열리면 기다리던 하차 칸에 그 칸 줄 맨 앞을 넘긴다.</summary>
        void Update()
        {
            if (waiting.Count == 0 || !CanDock) return;
            for (var i = waiting.Count - 1; i >= 0; i--)
            {
                var bay = waiting[i];
                if (LineOf(bay).Count == 0) continue;
                waiting.RemoveAt(i);
                Dispatch(bay);
            }
        }

        /// <summary>하차장에 넘겨도 되는가: 하차 파트 진행 중이고, 튜토리얼 구간이면 아직 한 대도 안 넘겼을 때 (2026-11-20).</summary>
        bool CanDock => Economy.PartService.InboundOpen(partService) && !(docked > 0 && Economy.PartService.TutorialPhase(partService));

        void Dispatch(InboundBay bay)
        {
            docked++;
            var line = lines[bay];
            var truck = line[0];
            line.RemoveAt(0);
            for (var i = 0; i < line.Count; i++)
            {
                line[i].transform.DOMove(bay.LineSlot(i, spacing), 0.6f).SetEase(Ease.InOutSine).SetLink(line[i].gameObject);
            }
            bay.Receive(truck); // 줄 맨 앞에서 그대로 후진해 들어간다 (InboundBay)
        }

        /// <summary>하차 칸이 사라지면(모듈 재배치 등) 기다리는 목록에서 빼고 그 칸 줄은 돌려보낸다.</summary>
        public void Cancel(InboundBay bay)
        {
            waiting.Remove(bay);
            fleets.Remove(bay);
            if (lines.Remove(bay, out var line))
            {
                foreach (var truck in line) slotOf.Remove(truck);
                SendAway(line);
            }
        }

        /// <summary>그 칸 대기 자리 표시를 count개까지 만든다 (얇은 판). shortcut: 기본 큐브 — 대기 자리 표시 에셋이 오면 프리팹으로</summary>
        void EnsureMarkers(InboundBay bay, int count)
        {
            markers.TryGetValue(bay, out var made);
            for (var i = made; i < count; i++) CreateMarker(bay, i);
            if (count > made) markers[bay] = count;
        }

        void CreateMarker(InboundBay bay, int index)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = $"TruckWaitSlot_{bay.name}_{index}";
            Destroy(marker.GetComponent<Collider>());
            marker.transform.SetParent(transform, false);
            marker.transform.SetPositionAndRotation(bay.LineSlot(index, spacing) + Vector3.up * 0.02f, bay.LineRotation);
            marker.transform.localScale = new Vector3(2.6f, 0.02f, 6.4f);
            var renderer = marker.GetComponent<Renderer>();
            if (markerMaterial != null) renderer.sharedMaterial = markerMaterial;
            else renderer.enabled = false; // 재질이 없으면 분홍 대신 숨김
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
