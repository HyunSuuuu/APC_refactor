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
    /// 상차 베이 1곳 (GDD 7.5). 상차 게이트 오브젝트 안에 있고, 게이트마다 트럭 1대가 그 게이트 색을 싣는다.
    /// 트럭이 돌아와 있고 칸이 비면 새 주문을 만들어(`OrderService.CreateForTruck`) 주차 칸 바깥쪽에 나타나 후진으로 곧장 주차하고, 다 실으면 앞으로 나가 사라진다.
    /// 돈은 게이트 앞 바닥에 떨어지고(`DroppedCash`), 떠난 트럭은 색 · 단계마다 정해진 시간 뒤에 돌아온다. 하루가 바뀌어도 정차한 트럭은 다 실을 때까지 남는다 (M26-1).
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
        [Inject] APC.Economy.DayService day;
        [Inject] DroppedCash dropped; // 돈을 게이트 앞 바닥에 (N2-2)
        [Inject] APC.Site.CannonShow cannonShow; // 출하를 대방출 게이지에 · 큰 주문
        APC.Orders.BigOrder BigOrder => cannonShow.BigOrder; // 대포를 세울 때 생긴다 (원본 정적 BigOrder.Instance)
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
        /// 이 상차 게이트의 색 = 카탈로그 카드의 색 (`LoadBrown` 빨강 · `LoadBlue` 파랑 · `LoadPurple` 노랑 · `LoadGreen` 초록). Start 전에는 null.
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ShippedCount = 0;
        }

        void OnEnable() { registration.Enable(this); tick.Start(this); }
        void OnDisable() { registration.Disable(this); tick.Stop(this); }

        Order current;
        float readyAt; // 이 게이트 트럭이 다시 들어올 수 있는 시각. 나가 있으면 MaxValue
        GameObject queueIcons; // 돌아와 기다리는 트럭 아이콘

        // 정차 · 출발 중에도 트럭이 돌아오면 아이콘을 맞춘다 (10프레임마다)
        void APC.Core.IUpdate.OnUpdate()
        {
            if (queueIcons == null || Time.frameCount % 10 != 0) return; // null = Start 전
            ShowQueue();
        }

        void ShowQueue()
        {
            if (queueIcons == null) queueIcons = Visuals.StorageGauge.Row(transform, spawnPoint.localPosition + Vector3.up * 4f, Visuals.StorageGauge.Icon.Truck, 5);
            Visuals.StorageGauge.SetRow(queueIcons, readyAt <= Time.time ? 1 : 0);
        }

        IEnumerator Start()
        {
            var gm = gameManager;
            var config = gm.Database.Logistics;
            Company = database.Objects.Get(GetComponentInParent<Site.PlacedObject>().Id).company; // 게이트 카드의 색 (M53-8)
            if (truckPrefab != null) TruckPool.Prewarm(truckPrefab, 2); // 임시: 트럭 TMP Awake 비용을 시작 때

            while (true)
            {
                Order order = null;
                current = null;
                // 트럭이 돌아와 있으면 새 주문
                yield return new WaitUntil(() =>
                {
                    ShowQueue();
                    if (BigOrder is { } bigOrder && bigOrder.Holds(this)) return (order = bigOrder.Take()) != null; // 큰 주문이 맡은 칸
                    if (readyAt > Time.time) return false;
                    order = orderService.CreateForTruck(Company);
                    return true;
                });
                var big = order.Big;
                var size = big ? APC.Orders.BigOrder.TruckScale : 1f;
                var outward = big ? parkPoint.localRotation * Vector3.forward * bigOffset : Vector3.zero;
                if (!big) readyAt = float.MaxValue; // 나감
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
                day.CountShipment(order.LoadedCount); // 영수증 집계
                Pay(wallet, reward, t.position);
                if (cannonShow.Running) cannonShow.Shipped(order);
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
                // 돌아오는 시간 뒤 다시 들어온다 (M46-5 그 색 · 단계)
                if (!big) readyAt = Time.time + order.Lines[0].Company.GetOutboundReturn(playerUpgrades.LoadStage);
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
            var gate = GetComponentInParent<Site.PlacedObject>().transform;
            var zone = gate.GetComponentInChildren<TruckLoadZone>().transform;
            dropped.Drop(reward, zone.position + zone.right * CashAside, gate);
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
