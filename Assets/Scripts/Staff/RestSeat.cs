using DG.Tweening;
using TMPro;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 소파 · 간식 (M31-2, GDD 10.5): 앉는 자리들. `RestArea`가 모아 쓴다.
    /// `vending` = 간식(자판기 · 간식 바구니) — 앉는 자리가 아니라 쉬러 온 알바가 들러 1개 꺼내는 곳.
    /// 재고 `stockMax`(임시), 비면 플레이어가 `RefillRadius` 안에 들어오면 무료로 가득 채운다.
    /// </summary>
    public sealed class RestSeat : MonoBehaviour, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        APC.Core.Registration<RestSeat> registration; // 켜진 동안 Registry<RestSeat>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<RestSeat> registry) => registration.Bind(registry, this);
        [Inject] APC.Core.Registry<APC.Logistics.CashCollector> cashCollectors; // R3-1
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        const float RefillRadius = 1.6f; // `임시` (자리 점에서)
        const float LabelHeight = 2.4f;

        [SerializeField, Tooltip("앉는(서는) 자리. 앞(forward)이 보는 방향")] Transform[] points;
        [SerializeField, Min(0f), Tooltip("간식: 먹으면 바로 줄어드는 스트레스 (M50-8 `임시`). 의자(소파)는 안 씀")] float snackRelief = 10f;
        [SerializeField, Tooltip("간식 (자판기 · 간식 바구니): 쉬러 오면 먼저 들러 하나 꺼낸다")] bool vending;
        [SerializeField, Min(1), Tooltip("간식 재고 최대 (M44-4 임시)")] int stockMax = 10;

        TextMeshPro label;

        void OnEnable() { registration.Enable(this); tick.Start(this); }
        void OnDisable() { registration.Disable(this); tick.Stop(this); }

        public Transform[] Points => points;

        /// <summary>간식: 먹으면 바로 줄어드는 스트레스.</summary>
        public float SnackRelief => snackRelief;
        public bool Vending => vending;
        public int Stock { get; private set; }

        void Awake()
        {
            Stock = stockMax;
            if (vending) label = BuildLabel();
            UpdateLabel();
        }

        /// <summary>간식 1개를 꺼낸다 (재고 없으면 false).</summary>
        public bool TakeOne()
        {
            if (!vending || Stock <= 0) return false;
            Stock--;
            UpdateLabel();
            return true;
        }

        void APC.Core.IUpdate.OnUpdate()
        {
            if (!vending || Stock >= stockMax || cashCollectors.Count == 0 || points.Length == 0 || points[0] == null) return;
            var offset = cashCollectors[0].transform.position - points[0].position;
            offset.y = 0f;
            if (offset.sqrMagnitude > RefillRadius * RefillRadius) return;
            Stock = stockMax; // 플레이어가 앞에 오면 무료로 가득 (M44-4)
            UpdateLabel();
            transform.DOKill(true);
            transform.DOPunchScale(Vector3.one * 0.12f, 0.3f, 6, 0.5f).SetLink(gameObject);
        }

        void UpdateLabel()
        {
            if (label == null) return;
            label.SetText("{0}/{1}", Stock, stockMax);
            label.color = Stock > 0 ? Color.white : new Color(0.9f, 0.15f, 0.15f);
        }

        TextMeshPro BuildLabel()
        {
            var text = new GameObject("StockLabel").AddComponent<TextMeshPro>();
            text.transform.SetParent(transform, false);
            text.transform.localPosition = Vector3.up * LabelHeight;
            var font = gameManager != null ? database.Logistics.ScanFont : null;
            if (font != null) text.font = font;
            text.fontSize = 4f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.outlineWidth = 0.2f;
            text.outlineColor = Color.black;
            Visuals.Billboard.AddTo(text.gameObject); // R9-5: 주입까지 (Billboards 목록)
            return text;
        }
    }
}
