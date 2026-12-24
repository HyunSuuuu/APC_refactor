using APC.Core;
using APC.Logistics;
using APC.Site;
using APC.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.Orders
{
    /// <summary>
    /// 큰 주문 (성 맵, 2026-12-24 사용자): 다음에 비는 상차 칸을 맡아 두고 30초 전에 알린 뒤, 두 배 큰 트럭이 두 배 수량을 받으러 온다.
    /// 90초 안에 다 실으면 1.5배 + 대방출 게이지 가득, 못 채우면 실은 만큼만 받고 떠난다 (벌 없음). `OutboundBay`가 칸이 빌 때 묻는다.
    /// R15: `CannonShow`가 붙이고 주입한다 (`CannonShow.BigOrder`, 원본 정적 Instance). Update는 Ticker로.
    /// </summary>
    public sealed class BigOrder : MonoBehaviour, IUpdate
    {
        TickSlot tick;
        [Inject] void BindTicker(Ticker ticker) => tick.Bind(ticker, this);
        [Inject] Cameras.CameraRig rig;
        [Inject] Warehouse warehouse;
        [Inject] OrderService orders;
        [Inject] GameManager gameManager;
        [Inject] CannonShow show;

        public enum Phase { Rest, Seek, Notice, Arriving, Loading }

        const float FirstWait = 120f, Rest = 150f, NoticeSeconds = 30f, LoadSeconds = 90f, HurrySeconds = 10f; // `임시`
        public const float TruckScale = 1.6f;
        static readonly Color Alert = new(0.93f, 0.33f, 0.27f);

        public Phase State { get; private set; }

        /// <summary>이번 단계가 끝나는 시각.</summary>
        public float Until { get; private set; }

        OutboundBay bay;
        Order order;
        Canvas canvas;
        RectTransform panel, bar;
        Image box;
        TMP_Text count;
        GameObject beacon, lamp;
        int quantity;

        void Awake()
        {
            canvas = ShowLabel.NewCanvas(transform);
            panel = ShowLabel.Create(canvas.transform, "0", new Color(1f, 0.96f, 0.86f), new Color(0.24f, 0.16f, 0.1f), new Vector2(400f, 120f), 46f, () => rig.LookAt(bay.ParkPoint.position));
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
            count = panel.GetComponentInChildren<TMP_Text>();
            count.rectTransform.offsetMin = new Vector2(170f, 24f);
            AddImage(new Vector2(-135f, 12f), new Vector2(84f, 84f)).sprite = StorageGauge.Sprite(StorageGauge.Icon.Truck);
            box = AddImage(new Vector2(-50f, 12f), new Vector2(66f, 66f));
            box.sprite = StorageGauge.Sprite(StorageGauge.Icon.Box);
            var fill = AddImage(new Vector2(-180f, -42f), new Vector2(360f, 12f));
            fill.color = Alert;
            bar = fill.rectTransform;
            bar.pivot = new Vector2(0f, 0.5f);
            panel.gameObject.SetActive(false);
        }

        Image AddImage(Vector2 at, Vector2 size)
        {
            var image = new GameObject("Image", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(panel, false);
            image.rectTransform.anchoredPosition = at;
            image.rectTransform.sizeDelta = size;
            image.raycastTarget = false;
            return image;
        }

        void OnEnable() => tick.Start(this);

        void OnDisable() => tick.Stop(this);

        // ── 상차 칸이 묻는다 (`OutboundBay`) ───────────────────

        /// <summary>빈 상차 칸이 매 프레임 묻는다: 큰 주문이 맡은 칸이면 true — 평소 트럭을 받지 않는다. 자리를 찾는 중이면 이 칸을 맡는다.</summary>
        public bool Holds(OutboundBay asking)
        {
            if (State == Phase.Seek && asking.Company != null && warehouse.GetShelfCount(asking.Company.Items[0]) > 0) // 재고가 있어야 — 안 연 창고 상자는 채울 수 없다
            {
                bay = asking;
                quantity = orders.BigQuantity(bay.Company);
                Enter(Phase.Notice, NoticeSeconds);
                ShowBeacon();
            }
            return State == Phase.Notice && bay == asking;
        }

        /// <summary>예고가 끝났으면 주문을 만들어 준다. 아직이면 null.</summary>
        internal Order Take()
        {
            if (Time.time < Until) return null;
            order = orders.CreateBig(bay.Company, quantity);
            Enter(Phase.Arriving, LoadSeconds);
            Destroy(beacon);
            return order;
        }

        internal void Docked() => Enter(Phase.Loading, LoadSeconds);

        internal bool Expired => State == Phase.Loading && Time.time >= Until;

        internal void Finish()
        {
            order = null;
            bay = null;
            Enter(Phase.Rest, Rest);
        }

        void Enter(Phase next, float seconds)
        {
            State = next;
            Until = Time.time + seconds;
        }

        // ── 알림 ─────────────────────────────────────────────

        public void OnUpdate()
        {
            if (State == Phase.Rest && OutboundBay.ShippedCount == 0) Until = Time.time + FirstWait; // 첫 출고부터 센다
            if (State == Phase.Rest && Time.time >= Until) State = Phase.Seek;
            if (State > Phase.Seek && bay == null) Finish(); // 맡은 칸이 없어졌다
            var show = State > Phase.Seek;
            if (panel.gameObject.activeSelf != show) panel.gameObject.SetActive(show);
            if (!show) return;
            canvas.enabled = !gameManager.IsGameplayInputBlocked;
            var left = State == Phase.Arriving ? LoadSeconds : Mathf.Max(0f, Until - Time.time);
            var hurry = left < HurrySeconds;
            panel.localScale = Vector3.one * (ShowLabel.Unit * (hurry ? 1f + 0.05f * Mathf.Sin(Time.time * 14f) : 1f));
            panel.anchoredPosition = new Vector2(62f, -245f) * ShowLabel.Unit; // 돈 아래, 미니맵과 시계 사이
            box.color = bay.Company.Items[0].TapeColor;
            count.SetText(order == null ? "{0}" : "{1}/{0}", quantity, order == null ? 0 : order.LoadedCount);
            bar.sizeDelta = new Vector2(360f * left / (State == Phase.Notice ? NoticeSeconds : LoadSeconds), 12f);
            if (lamp != null) lamp.SetActive(Mathf.Repeat(Time.time, hurry ? 0.24f : 0.7f) < (hurry ? 0.12f : 0.35f));
        }

        /// <summary>맡은 칸에 큰 트럭 자리와 깜빡이는 경광등을 세운다.</summary>
        void ShowBeacon()
        {
            beacon = new GameObject("BigOrderBeacon");
            beacon.transform.SetParent(bay.ParkPoint, false);
            beacon.transform.localPosition = Vector3.forward * bay.BigOffset;
            var color = bay.Company.Items[0].TapeColor;
            var paint = show.Paint;
            const float half = 2f, length = 5f;
            for (var side = -1; side <= 1; side += 2)
            {
                MachinePart.Shape(PrimitiveType.Cube, beacon.transform, new Vector3(half * side, 0.06f, 0f), new Vector3(0.25f, 0.06f, length * 2f), Vector3.zero, color, paint);
                MachinePart.Shape(PrimitiveType.Cube, beacon.transform, new Vector3(0f, 0.06f, length * side), new Vector3(half * 2f, 0.06f, 0.25f), Vector3.zero, color, paint);
            }
            MachinePart.Shape(PrimitiveType.Cylinder, beacon.transform, new Vector3(0f, 1.2f, 0f), new Vector3(0.3f, 1.2f, 0.3f), Vector3.zero, Color.white, paint);
            lamp = MachinePart.Shape(PrimitiveType.Sphere, beacon.transform, new Vector3(0f, 2.7f, 0f), Vector3.one * 1.1f, Vector3.zero, Alert, paint).gameObject;
        }
    }
}
