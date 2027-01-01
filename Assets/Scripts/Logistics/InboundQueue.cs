using System.Collections;
using System.Collections.Generic;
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
    /// 하차 트럭 도착 · 차량 대기열 (GDD 7.1, M13-9). 첫 알바를 하차 게이트에 놓은 뒤부터 게이트마다 1대씩 — 다 내리고 떠난 뒤 `GetInboundReturn(단계)`초 뒤 다시 온다(처음은 바로).
    /// 대기 줄은 **하차 칸마다 그 칸 앞**(도로 너머)에 하나씩 (2026-11-25 — 멀리 있는 한 줄은 안 보였다).
    /// 비어 기다리는 칸이면 바로 넘기고, 아니면 그 칸 줄 뒤에 선다(칸마다 최대 `inboundQueueSize`).
    /// 트럭 색은 도착할 때 정한다. SiteGrid 오브젝트에 붙는다 (줄 자리는 월드 좌표, InboundBay.LineSlot).
    /// </summary>
    public sealed class InboundQueue : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Logistics.InboundBay> inboundBays; // R3-1
        [Inject] APC.Core.PlayerUpgrades upgrades; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] Staff.StaffService staff;
        const float AppearDuration = 0.25f;

        [SerializeField] InboundTruck truckPrefab;
        [SerializeField, Min(1f), Tooltip("대기 자리 간격 (m)")] float spacing = 7f;
        [SerializeField, Tooltip("대기 자리 표시 재질 (반투명, M_TruckWaitSlot). 빌드에서 Shader.Find는 셰이더가 빠져 null — 에셋으로 둔다")] Material markerMaterial;


        readonly Dictionary<InboundBay, List<InboundTruck>> lines = new(); // 하차 칸 → 그 칸 앞 대기 줄 (0 = 맨 앞)
        readonly Dictionary<InboundBay, int> markers = new(); // 하차 칸 → 만든 대기 자리 표시 수
        readonly List<InboundBay> waiting = new();
        readonly Dictionary<InboundBay, float> readyAt = new(); // 하차 칸 → 그 트럭이 다시 올 수 있는 시각 (나가 있음 = MaxValue, M56-6)
        readonly Dictionary<InboundTruck, InboundBay> bayOf = new(); // 나가 있는 트럭 → 그 칸
        bool firstCame; // 첫 트럭은 황금이 아니다
        bool started; // 첫 하차 알바를 놓았다 — 그 뒤로는 알바가 없어도 온다

        /// <summary>디버그 메뉴: 다음 도착 트럭을 황금 트럭으로.</summary>
        public static bool ForceGoldenNext;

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

        IEnumerator Start()
        {
            var config = database.Logistics;
            // 동시에 나오는 최대 = 줄 합계 + 칸마다 1대(주차 또는 떠나는 중). 트럭 TMP Awake 비용을 시작 때 (풀 최대 64에서 잘림)
            // shortcut: 시작 때 있는 칸만 센다 — 확장으로 칸이 늘면 그만큼은 도중에 만든다
            if (truckPrefab != null) TruckPool.Prewarm(truckPrefab, config.InboundQueueSize + inboundBays.Count);

            while (true)
            {
                yield return null;
                if (!Ready()) continue;
                for (var i = 0; i < inboundBays.Count; i++)
                {
                    var bay = inboundBays[i];
                    if (LineOf(bay).Count >= config.InboundQueueSize || readyAt.TryGetValue(bay, out var at) && at > Time.time) continue;
                    readyAt[bay] = float.MaxValue;
                    bayOf[Arrive(bay, config)] = bay;
                }
            }
        }

        /// <summary>트럭이 다 내리고 떠난다 (InboundBay): 그 자리는 돌아오는 시간 뒤 다시 온다 (M56-6).</summary>
        public void Returned(InboundTruck truck)
        {
            if (!bayOf.Remove(truck, out var bay) || !readyAt.ContainsKey(bay)) return;
            readyAt[bay] = Time.time + database.Logistics.GetInboundReturn(upgrades.UnloadStage);
        }

        /// <summary>트럭이 올 때가 됐나: 첫 알바를 하차 게이트에 놓은 뒤 (GDD 7.1).</summary>
        bool Ready() => started = started || staff.CountRole(StaffRole.Unload) > 0;

        InboundTruck Arrive(InboundBay target, LogisticsConfig config)
        {
                var truck = TruckPool.Get(truckPrefab, transform);
                truck.LoadNormal(config.GetNormalTruckCapacity(upgrades.UnloadStage - 1));
                if (firstCame && (ForceGoldenNext || Random.value < database.GoldenTruck.Chance)) truck.MakeGolden(); // 황금 트럭 (GDD 7.9)
                firstCame = true;
                ForceGoldenNext = false;

                var line = LineOf(target);
                var t = truck.transform;
                t.localScale = Vector3.zero; // 줄 자리(또는 칸 앞)에서 커지며 나타남
                if (line.Count == 0 && waiting.Remove(target))
                {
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
            if (LineOf(bay).Count == 0)
            {
                if (!waiting.Contains(bay)) waiting.Add(bay);
                return;
            }
            Dispatch(bay);
        }

        /// <summary>기다리던 하차 칸에 그 칸 줄 맨 앞을 넘긴다.</summary>
        void Update()
        {
            for (var i = waiting.Count - 1; i >= 0; i--)
            {
                var bay = waiting[i];
                if (LineOf(bay).Count == 0) continue;
                waiting.RemoveAt(i);
                Dispatch(bay);
            }
        }

        void Dispatch(InboundBay bay)
        {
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
            readyAt.Remove(bay);
            if (lines.Remove(bay, out var line))
            {
                foreach (var truck in line) bayOf.Remove(truck);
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
