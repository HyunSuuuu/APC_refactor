using APC.Core;
using APC.Orders;
using APC.Site;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 출고 트럭 1대 (GDD 7.5). 주문 1건을 맡고, 위에 주문 카드(품목별 실은 수 / 필요 수)를 띄운다.
    /// 이동은 OutboundBay가 한다.
    /// </summary>
    public sealed class OutboundTruck : MonoBehaviour, IPooledTruck
    {
        [Inject] APC.Core.PlayerUpgrades playerUpgrades; // R2-5
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        [Inject] APC.Site.FullMap fullMap; // 전체 맵에만 (R14) — 별관 보너스 · 아이콘 말풍선
        APC.Core.Registration<OutboundTruck> registration; // 켜진 동안 Registry<OutboundTruck>에 (적재량 말풍선)
        [Inject] void BindRegistry(APC.Core.Registry<OutboundTruck> registry) => registration.Bind(registry, this);
        [SerializeField, Tooltip("상자가 들어가는 위치 (뒷문)")] Transform cargoEntry;
        [SerializeField] TMP_Text orderLabel;
        [SerializeField, Tooltip("모델 갈아 끼우기 · 문 · 바퀴 (M36-2). 상차 트럭 = 무작위 색 × 트럭 단계")] TruckRig rig;

        OrderBubble bubble; // 시안 A 말풍선 (2026-12-11) — orderLabel 자리에 코드로 만든다, 옛 글자는 끔
        System.IDisposable orderSubscription; // 풀에서 다시 쓰므로 AddTo(this) 대신 직접 푼다

        public Order Order { get; private set; }

        /// <summary>주문 모든 줄의 실은 수 · 필요 수 합.</summary>
        public int Loaded { get; private set; }
        public int Needed { get; private set; }

        /// <summary>적재량 말풍선(`UI.LoadTags`)이 붙는 자리.</summary>
        public Vector3 TagPoint => rig.Top;

        bool Tagged => fullMap.IsCenter(); // 새 물류센터는 말풍선을 씬의 `UI.LoadTags`가 띄운다

        void OnEnable() => registration.Enable(this);
        void OnDisable() => registration.Disable(this);

        float nextLoadAt;
        int stage = 1; // 맡은 주문 색의 트럭 단계 (Assign 때) // 싣는 속도 (M46-6): 누가 넣든 이 시각 전엔 안 받는다

        /// <summary>지금 상자 1개를 더 받을 수 있나 = 지난 상자 뒤 단계별 싣는 간격이 지났나 (M46-6).</summary>
        public bool ReadyToLoad => Time.time >= nextLoadAt;

        public void Assign(Order order)
        {
            orderSubscription?.Dispose();
            Order = order;
            nextLoadAt = 0f;
            orderSubscription = order.Changed.Subscribe(_ => Refresh());
            Refresh();
            var gm = gameManager;
            var company = order.Lines[0].Company;
            stage = playerUpgrades.LoadStage; // 모든 상차 트럭 같은 단계 (M56-5)
            if (rig != null) rig.SetModel(company.GetTruckModel(Mathf.Clamp(stage - 1, 0, 3))); // 주문 색 트럭 (M46-5), 단계마다 모델 (M47-5)
        }

        /// <summary>TruckPool에 돌려줄 때: 주문 구독 · 카드를 지운다.</summary>
        public void ResetForPool()
        {
            orderSubscription?.Dispose();
            orderSubscription = null;
            Order = null;
            if (!Tagged) Bubble.transform.DOKill(true);
        }

        OrderBubble Bubble
        {
            get
            {
                if (bubble != null) return bubble;
                bubble = OrderBubble.Create(orderLabel.transform.parent, orderLabel.transform.localPosition, orderLabel.font, fullMap != null);
                orderLabel.gameObject.SetActive(false);
                return bubble;
            }
        }

        void Start()
        {
            if (Tagged) orderLabel.gameObject.SetActive(false);
            else if (cameraRig != null) cameraRig.HideWhenZoomedOut(Bubble.Canvas, this); // 줌아웃하면 주문 말풍선 숨김 (2026-11-30)
        }

        void OnDestroy() => orderSubscription?.Dispose();

        /// <summary>실은 상자 수 (누적, 상자 총수 점검용 `CastleFlowProbe`).</summary>
        public static int LoadedCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => LoadedCount = 0;

        /// <summary>상자 1개(래핑 박스면 4개 분, 시간은 같다 — GDD 7.5)를 싣는다: 주문에 기록하고, 상자는 뒷문으로 날아 들어가 풀로 돌아간다.</summary>
        public void Receive(Cargo cargo)
        {
            LoadedCount += cargo.Boxes;
            var gm = gameManager;
            nextLoadAt = Time.time + gm.Database.Logistics.GetOutboundLoadSeconds(stage);
            if (!Order.TryLoad(cargo.Item, cargo.Premium && fullMap != null ? fullMap.Config.AnnexBonus : 0f, cargo.Boxes))
            {
                GameLog.Warn($"[OutboundTruck] 주문 #{Order.Number}에 필요 없는 {cargo.Item.Id}가 들어왔습니다.", this);
            }

            var config = database.Carry;
            var t = cargo.transform;
            t.DOKill();
            t.SetParent(null, true);
            t.DOJump(cargoEntry.position, config.JumpPower, 1, config.FlyDuration)
                .OnComplete(cargo.Release);
            t.DOScale(0.6f, config.FlyDuration).SetEase(Ease.InQuad);

            if (!Tagged) Bubble.Punch();
        }

        /// <summary>주문 말풍선 (GDD 11.2): 모든 줄 합 `실은 / 필요` + 막대. 색 = 아직 덜 실은 첫 줄의 테이프 색, 다 실으면 초록.</summary>
        void Refresh()
        {
            int loaded = 0, total = 0;
            var color = Color.white;
            var colored = false;
            foreach (var line in Order.Lines)
            {
                loaded += line.Loaded;
                total += line.Quantity;
                if (colored || line.Remaining <= 0) continue;
                color = line.Item.TapeColor;
                colored = true;
            }
            (Loaded, Needed) = (loaded, total);
            if (!Tagged) Bubble.Set(loaded, total, color);
        }
    }
}
