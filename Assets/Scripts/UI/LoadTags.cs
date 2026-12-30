using APC.Core;
using APC.Data;
using APC.Logistics;
using APC.Site;
using UnityEngine;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 트럭 · 하차 팔레트 위 적재량 말풍선 (UI 문서 14, GDD 11.4). 늘 보인다. 말풍선은 씬에 꺼진 채 놓아 두고 화면에 보이는 트럭 · 팔레트 수만큼 `SetActive`로 켠다.
    /// 새 물류센터에서만 — 다른 씬은 옛 표시(`OrderBubble` · `StorageGauge`) 그대로.
    /// </summary>
    public sealed class LoadTags : MonoBehaviour
    {
        [SerializeField, Tooltip("300 × 110")] LoadTag[] trucks;
        [SerializeField, Tooltip("240 × 100")] LoadTag[] pallets;
        [SerializeField, Tooltip("이 화면 세로 절반(m)까지는 문서 크기 그대로, 더 멀면 줄인다 `임시`")] float fullSizeUntil = 14f;
        [SerializeField, Range(0.3f, 1f), Tooltip("가장 멀 때 크기 `임시`")] float smallest = 0.6f;

        const float Edge = 160f; // 화면 밖 여유 (px)
        const float PalletTop = 1.5f, PileTop = 5.2f; // 빈 팔레트 · 가득 쌓인 더미 위 (m) `임시`

        [Inject] FullMap fullMap;
        [Inject] GameDatabase database;
        [Inject] ObjectPlacer placer;
        [Inject] Registry<InboundTruck> inbound;
        [Inject] Registry<OutboundTruck> outbound;
        [Inject] Registry<SharedStorage> storages;

        Camera view;
        float scale;
        int usedTrucks, usedPallets;

        void Start() => enabled = fullMap.IsCenter();

        void LateUpdate() // 카메라가 움직인 뒤
        {
            usedTrucks = usedPallets = 0;
            view = Camera.main;
            if (view != null && !placer.IsActive) ShowAll();
            for (var i = usedTrucks; i < trucks.Length; i++) trucks[i].Hide();
            for (var i = usedPallets; i < pallets.Length; i++) pallets[i].Hide();
        }

        void ShowAll()
        {
            scale = Mathf.Clamp(fullSizeUntil / view.orthographicSize, smallest, 1f);
            foreach (var truck in outbound)
                if (truck.Order != null) Put(trucks, ref usedTrucks, truck, truck.TagPoint, truck.Loaded, truck.Needed, truck.Order.Lines[0].Item.TapeColor, false);
            foreach (var truck in inbound)
                if (truck.HasCargo) Put(trucks, ref usedTrucks, truck, truck.TagPoint, truck.Remaining.CurrentValue, truck.Capacity, truck.Golden ? database.GoldenTruck.BodyColor : null, false);
            var warn = database.Logistics.OverflowWarnRatio;
            foreach (var storage in storages)
                if (storage.Kind == StorageKind.Pallet && storage.Capacity > 0)
                    Put(pallets, ref usedPallets, storage, storage.Center + Vector3.up * (Mathf.Lerp(PalletTop, PileTop, (float)storage.Stored / storage.Capacity) * storage.Size), storage.Stored, storage.Capacity, null, storage.Stored >= storage.Capacity * warn);
        }

        void Put(LoadTag[] tags, ref int used, Component owner, Vector3 at, int loaded, int max, Color? tint, bool warn)
        {
            if (used >= tags.Length) return;
            var screen = view.WorldToScreenPoint(at);
            if (screen.x < -Edge || screen.x > Screen.width + Edge || screen.y < -Edge || screen.y > Screen.height + Edge) return;
            var tag = tags[used++];
            tag.Show(owner, loaded, max, tint, warn);
            var t = tag.transform;
            t.position = new Vector3(screen.x, screen.y, 0f);
            t.localScale = Vector3.one * (scale * Mathf.Clamp01(owner.transform.lossyScale.x)); // 트럭이 나타나고 사라질 때 같이 커지고 작아진다
        }
    }
}
