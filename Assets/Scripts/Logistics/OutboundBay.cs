using System.Collections;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Orders;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 상차 베이 1곳 (GDD 7.5). 상차장 오브젝트 안에 있다.
    /// 칸이 비면 **새 주문을 바로 만들어**(OrderService.CreateForTruck) 그 트럭이 주차 칸 바깥쪽에 나타나 **후진으로 곧장** 주차하고,
    /// 주문을 다 실으면 앞으로 나가 사라지며 보상이 지갑에 바로 들어간다 (M53-9). 새 물류센터는 게이트 앞 바닥에 떨어진다 (`DroppedCash`, GDD 7.5). InboundBay와 같은 방식이라 모듈이 어디에 붙든 혼자 동작한다.
    /// 파트 · 하루가 바뀌어도 정차한 트럭은 주문을 다 실을 때까지 남는다 (M26-1 — 옛: 하루 끝에 덜 실은 채 떠남).
    /// **M56-5 (2026-12-16, 레벨디자인 v2)**: 트럭은 색 없이 산다(`PlayerUpgrades.LoadTrucks`) — 상차장마다 고르게 나눠(1곳 최대 `LoadTrucksPerDock`) 이 칸 색을 따른다.
    /// 트럭마다 떠난 뒤 돌아오는 시간(이 색 · 단계)이 따로 돌고, 다 돈 트럭은 대기열에 서서(머리 위 `대기 n대`) 칸이 비고 주문이 생기면 차례로 들어온다. 트럭이 없으면 안 옴.
    /// 옛 2026-12-12: 색마다 사서 같은 색 칸끼리 나눠 씀.
    /// </summary>
    public sealed class OutboundBay : MonoBehaviour, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        APC.Core.Registration<OutboundBay> registration; // 켜진 동안 Registry<OutboundBay>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<OutboundBay> registry) => registration.Bind(registry, this);
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.PlayerUpgrades playerUpgrades; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Orders.OrderService orderService; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [Inject] Visuals.CashFlyEffect cashFly; // R2-5
        [Inject] DroppedCash dropped; // 새 물류센터에만 (N2-2) — 돈을 게이트 앞 바닥에
        [Inject] APC.Site.Areas areas; // R4-1
        [Inject] APC.Site.FullMap fullMap; // 전체 맵에만 (R14) — 대기 트럭을 아이콘 줄로
        [Inject] APC.Site.CannonShow cannonShow; // 성 맵에만 (R15) — 출하를 대방출 게이지에 · 큰 주문
        APC.Orders.BigOrder BigOrder => cannonShow != null ? cannonShow.BigOrder : null; // 대포를 세울 때 생긴다 (원본 정적 BigOrder.Instance)
        const float AppearDuration = 0.25f;
        const float CashAside = 2f; // 돈이 떨어지는 자리 = 싣는 자리 옆 (m) `임시`

        [SerializeField] OutboundTruck truckPrefab;
        [SerializeField, Tooltip("주차 위치 · 방향. 앞(+z) = 바깥쪽, 뒷문은 물류센터 쪽")] Transform parkPoint;
        [SerializeField, Tooltip("트럭이 나타나고 사라지는 위치 (주차 위치에서 바깥쪽)")] Transform spawnPoint;

        /// <summary>정차해서 상차를 받는 중인 트럭. 없으면 null.</summary>
        public OutboundTruck DockedTruck { get; private set; }


        /// <summary>이번 실행에서 출고한 트럭 수 (튜토리얼 '첫 돈').</summary>
        public static int ShippedCount { get; private set; }


        /// <summary>주차 위치 · 방향 (앞 = 바깥쪽). 밤 문 빛(DayLighting)이 문 자리를 잰다.</summary>
        public Transform ParkPoint => parkPoint;

        /// <summary>큰 트럭은 뒷문이 제자리에 오게 이만큼 바깥에 선다 (m).</summary>
        internal float BigOffset => bigOffset;
        [SerializeField] float bigOffset = 2.4f;

        /// <summary>
        /// 이 상차 칸의 색 (2026-12-11 사용자, 레벨디자인 `상차는 지역마다 1개`): 오브젝트 카탈로그 색(`LoadBrown` 빨강 · `LoadGreen` 초록 · `LoadBlue` 파랑 · `LoadPurple` 노랑).
        /// null = 배치 id가 `Out{n}`이 아닌 테스트 모듈 — 아무 색이나 (옛 동작).
        /// </summary>
        public CompanyDefinition Company { get; private set; }

        /// <summary>그 색 트럭이 올 상차 칸이 있나 (새 지역 상자가 섞여 오는 조건).</summary>
        public static bool HasBayFor(Core.Registry<OutboundBay> bays, CompanyDefinition company) // R3-1: 목록을 인자로 (없으면 칸 없음)
        {
            if (bays == null) return false;
            foreach (var bay in bays)
            {
                if (bay.Company == null || bay.Company == company) return true;
            }
            return false;
        }

        CompanyDefinition ColorOf(Transform t)
        {
            // 상차 오브젝트 (M53-8): 카탈로그 그 카드의 색 (상차 빨강 · 초록 · 파랑 · 노랑)
            var placed = t.GetComponentInParent<Site.PlacedObject>();
            if (placed != null) return database.Objects.Get(placed.Id)?.company;
            var area = areas.Of(t);
            const string prefix = "Module_Out";
            if (area == null || !area.Name.StartsWith(prefix) || !int.TryParse(area.Name.Substring(prefix.Length), out var n)) return null;
            var companies = database.Companies;
            return n >= 1 && n <= companies.Count ? companies[n - 1] : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ShippedCount = 0;
        }

        void OnEnable() { registration.Enable(this); tick.Start(this); }
        void OnDisable() { registration.Disable(this); tick.Stop(this); }

        Order current; // 파트 · 하루가 바뀌어도 정차한 트럭은 다 실을 때까지 남는다 (M26-1)
        // 이 칸 트럭마다 다시 들어올 수 있는 시각. 나가 있는 트럭 = MaxValue (M56-5: 칸마다 — 옛 색마다 공용)
        readonly List<float> readyAt = new();

        /// <summary>이 칸에 배정된 트럭 수 (M56-5): 가진 대수를 칸마다 고르게(앞 칸부터 1대씩 더), 1곳 최대까지.</summary>
        public int AssignedTrucks
        {
            get
            {
                if (fullMap.IsCenter()) return 1; // 새 물류센터는 게이트마다 1대 (GDD 7.5)
                var upgrades = playerUpgrades;
                var all = registration.Registry;
                var bays = all != null ? all.Count : 0;
                var index = all != null ? all.IndexOf(this) : -1;
                if (bays == 0 || index < 0) return 0;
                var perDock = upgrades.LoadTrucksPerDock;
                var total = Mathf.Min(upgrades.LoadTrucks, bays * perDock);
                return Mathf.Min(perDock, total / bays + (index < total % bays ? 1 : 0));
            }
        }
        TMPro.TextMeshPro queueLabel; // 대기 n대
        GameObject queueIcons; // 전체 맵: 글자 대신 트럭 아이콘 n개

        /// <summary>돌아와서 칸이 비기를 기다리는 트럭 수.</summary>
        public int Waiting
        {
            get
            {
                var n = 0;
                foreach (var t in readyAt) if (t <= Time.time) n++;
                return n;
            }
        }

        // 산 대수에 맞춘다 — 새로 산 트럭은 바로 대기열에
        void SyncFleet()
        {
            var count = AssignedTrucks;
            while (readyAt.Count < count) readyAt.Add(0f);
            while (readyAt.Count > count) readyAt.RemoveAt(readyAt.Count - 1);
        }

        // 가장 먼저 돌아온 트럭. 없으면 −1
        int FirstReady()
        {
            var best = -1;
            for (var i = 0; i < readyAt.Count; i++)
                if (readyAt[i] <= Time.time && (best < 0 || readyAt[i] < readyAt[best])) best = i;
            return best;
        }

        // 정차 · 출발 중에도 대수가 늘거나 트럭이 돌아오면 글자를 맞춘다 (10프레임마다)
        void APC.Core.IUpdate.OnUpdate()
        {
            if (Company == null && queueLabel == null && queueIcons == null) return; // Start 전
            if (Time.frameCount % 10 != 0) return;
            SyncFleet();
            ShowQueue();
        }

        void ShowQueue()
        {
            if (fullMap != null)
            {
                if (queueIcons == null) queueIcons = Visuals.StorageGauge.Row(transform, spawnPoint.localPosition + Vector3.up * 4f, Visuals.StorageGauge.Icon.Truck, 5);
                Visuals.StorageGauge.SetRow(queueIcons, Waiting);
                return;
            }
            if (queueLabel == null) queueLabel = BuildQueueLabel();
            var waiting = Waiting;
            queueLabel.gameObject.SetActive(waiting > 0);
            if (waiting > 0) queueLabel.text = $"대기 {waiting}대";
        }

        TMPro.TextMeshPro BuildQueueLabel()
        {
            var text = new GameObject("QueueLabel").AddComponent<TMPro.TextMeshPro>();
            text.transform.SetParent(transform, false);
            text.transform.localPosition = spawnPoint.localPosition + Vector3.up * 4f;
            var font = database.Logistics.ScanFont;
            if (font != null) text.font = font;
            text.fontSize = 6f;
            text.fontStyle = TMPro.FontStyles.Bold;
            text.alignment = TMPro.TextAlignmentOptions.Center;
            text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            text.outlineWidth = 0.2f;
            text.outlineColor = Color.black;
            Visuals.Billboard.AddTo(text.gameObject); // R9-5: 주입까지 (Billboards 목록)
            return text;
        }

        IEnumerator Start()
        {
            var gm = gameManager;
            var config = gm.Database.Logistics;
            Company = ColorOf(transform); // 모듈 이름(Module_{id})은 Instantiate 뒤에 붙으므로 OnEnable이 아니라 여기서
            if (truckPrefab != null) TruckPool.Prewarm(truckPrefab, 2); // 임시: 트럭 TMP Awake 비용을 시작 때

            while (true)
            {
                Order order = null;
                current = null;
                var slot = -1;
                // 파트 진행 중 · 돌아온 트럭이 있으면 새 주문 (M26-1 — 모든 파트에 상차, 튜토리얼만 상차 파트에서)
                yield return new WaitUntil(() =>
                {
                    SyncFleet();
                    ShowQueue();
                    if (!Economy.PartService.OutboundOpen(partService) || orderService == null) return false;
                    if (BigOrder is { } bigOrder && bigOrder.Holds(this)) // 성 맵 큰 주문이 맡은 칸
                    {
                        slot = -1;
                        return (order = bigOrder.Take()) != null;
                    }
                    return (slot = FirstReady()) >= 0
                        && (order = orderService.CreateForTruck(Company)) != null;
                });
                var big = order.Big;
                var size = big ? APC.Orders.BigOrder.TruckScale : 1f;
                var outward = big ? parkPoint.localRotation * Vector3.forward * bigOffset : Vector3.zero;
                if (!big) readyAt[slot] = float.MaxValue; // 나감
                ShowQueue();
                var orders = orderService;

                // 로컬 좌표로 움직인다 (확장 모듈이 커지는 중에 나와도 제자리로, InboundBay와 같음)
                var truck = TruckPool.Get(truckPrefab, transform);
                truck.Assign(order);
                current = order;

                var t = truck.transform;
                t.SetLocalPositionAndRotation(spawnPoint.localPosition + outward, parkPoint.localRotation);
                t.localScale = Vector3.zero;
                yield return DOTween.Sequence()
                    .Append(t.DOScale(size, AppearDuration).SetEase(Ease.OutBack))
                    .Append(t.DOLocalMove(parkPoint.localPosition + outward, config.OutboundReverseDuration).SetEase(Ease.OutCubic))
                    .SetLink(truck.gameObject)
                    .WaitForCompletion();
                // 주차 → 뒷문이 다 열린 뒤에 싣기 시작 (M36-2)
                truck.TryGetComponent<TruckRig>(out var rig);
                if (rig != null)
                {
                    rig.SetDoorsOpen(true);
                    yield return new WaitUntil(() => rig.DoorsOpen);
                }
                DockedTruck = truck;
                orders.MarkDocked(order);
                if (big) BigOrder.Docked();

                yield return new WaitUntil(() => order.IsFulfilled || big && BigOrder.Expired); // 큰 주문은 못 채워도 떠난다
                DockedTruck = null;

                // 마지막 상자가 뒷문에 들어갈 때까지 기다렸다가 출발한다. 출발하는 순간 출고 현금 (GDD 7.5).
                yield return new WaitForSeconds(gm.Database.Carry.FlyDuration);
                var reward = orders.Complete(order);
                partService?.CountShipment(order.LoadedCount, reward); // 영수증 집계
                Pay(wallet, reward, t.position);
                if (cannonShow != null && cannonShow.Running) cannonShow.Shipped(order);
                if (big) BigOrder.Finish();
                if (rig != null) // 문을 닫고 나서 출발
                {
                    rig.SetDoorsOpen(false);
                    yield return new WaitUntil(() => rig.DoorsClosed);
                }
                DOTween.Sequence()
                    .Append(t.DOLocalMove(spawnPoint.localPosition + outward, config.OutboundLeaveDuration).SetEase(Ease.InCubic))
                    .Append(t.DOScale(0f, AppearDuration).SetEase(Ease.InBack))
                    .SetLink(truck.gameObject)
                    .OnComplete(() => TruckPool.Release(truck));
                // 이 트럭은 돌아오는 시간 뒤 다시 대기열 (M46-5 그 색 단계, 2026-12-12 트럭마다 따로). 다음 트럭은 나간 트럭이 빠진 뒤 바로
                SyncFleet();
                if (!big && slot < readyAt.Count) readyAt[slot] = Time.time + order.Lines[0].Company.GetOutboundReturn(playerUpgrades.LoadStage);
                yield return new WaitForSeconds(config.OutboundLeaveDuration + AppearDuration);
            }
        }

        /// <summary>
        /// 출고 돈은 지갑에 바로 (M53-9, GDD 7.5). 금액은 바로 더하고(종료돼도 안 사라지게) 트럭에서 HUD 지갑으로 지폐 몇 장을 날린다.
        /// </summary>
        void Pay(Wallet wallet, int reward, Vector3 from)
        {
            ShippedCount++;
            if (reward <= 0) return;
            if (dropped != null)
            {
                var gate = GetComponentInParent<Site.PlacedObject>().transform;
                var zone = gate.GetComponentInChildren<TruckLoadZone>().transform;
                dropped.Drop(reward, zone.position + zone.right * CashAside, gate);
                return;
            }
            wallet.AddToPiggy(reward); // DirectToCash = 지갑 · 번 돈(장 확장 조건)에도 셈
            var fly = cashFly;
            if (fly == null) return;
            var count = Mathf.Clamp(reward / 20, 1, 8);
            for (var i = 0; i < count; i++) fly.Fly(from + Vector3.up, null);
        }

        void OnDrawGizmos()
        {
            if (parkPoint == null || spawnPoint == null) return;
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.9f);
            Gizmos.DrawLine(spawnPoint.position + Vector3.up * 0.5f, parkPoint.position + Vector3.up * 0.5f);
            Gizmos.DrawWireSphere(spawnPoint.position + Vector3.up * 0.5f, 0.4f);
        }
    }
}
