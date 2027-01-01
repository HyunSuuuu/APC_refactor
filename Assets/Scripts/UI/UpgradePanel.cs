using System;
using APC.Core;
using APC.Data;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 책상 창 `트럭 강화` 탭 (M56-7): 상차 · 하차 트럭 두 줄 — `지금 → 다음` 값과 [강화]. 같은 종류 트럭 전체가 한 번에 오르고, 단계는 센터 레벨이 연다 (N2-6).
    /// 트럭을 더 두는 것은 상하차 게이트를 사는 것과 같다(게이트마다 1대). 열고 닫기는 `ContractPopup`이 한다.
    /// </summary>
    public sealed class UpgradePanel : MonoBehaviour
    {
        [Serializable]
        struct Row
        {
            public TMP_Text value;
            public Button button;
            public TMP_Text label;
        }

        [SerializeField, Tooltip("상차 트럭 줄")] Row load;
        [SerializeField, Tooltip("하차 트럭 줄")] Row unload;

        [Inject] GameDatabase database;
        [Inject] Wallet wallet;
        [Inject] PlayerUpgrades upgrades;

        void Awake()
        {
            load.button.onClick.AddListener(() => Buy(load, upgrades.TryUpgradeLoadTrucks()));
            unload.button.onClick.AddListener(() => Buy(unload, upgrades.TryUpgradeUnloadTrucks()));
        }

        void Start()
        {
            wallet.Cash.Subscribe(_ => Refresh()).AddTo(this);
            upgrades.TrucksChanged.Subscribe(_ => Refresh()).AddTo(this);
        }

        void OnEnable() => Refresh();

        void Buy(Row row, bool done)
        {
            if (!done) return;
            row.value.rectTransform.DOKill(true);
            row.value.rectTransform.DOPunchScale(Vector3.one * 0.15f, 0.3f, 6, 0.5f).SetUpdate(true).SetLink(gameObject);
            Refresh();
        }

        void Refresh()
        {
            var logistics = database.Logistics;
            var brown = database.Companies[0];
            Fill(load, upgrades.LoadStage, upgrades.TryGetNextLoadStage(out var nextLoad), nextLoad, upgrades.CanUpgradeLoadTrucks,
                s => $"{brown.DisplayName} {brown.GetOutboundCapacity(s)}상자 · {brown.GetOutboundReturn(s):0}초 · 1개 {logistics.GetOutboundLoadSeconds(s):0.##}초");
            Fill(unload, upgrades.UnloadStage, upgrades.TryGetNextUnloadStage(out var nextUnload), nextUnload, upgrades.CanUpgradeUnloadTrucks,
                s => $"{logistics.GetNormalTruckCapacity(s - 1)}상자 · {logistics.GetInboundReturn(s):0}초");
        }

        void Fill(Row row, int stage, bool hasNext, PlayerUpgradeStep next, bool canUpgrade, Func<int, string> effect)
        {
            row.value.text = hasNext ? $"{stage}단계 {effect(stage)}  →  {effect(stage + 1)}" : $"{stage}단계 {effect(stage)}";
            row.label.text = !hasNext ? "최대 단계"
                : upgrades.TruckStageLocked(stage + 1) ? $"센터 Lv.{stage + 1} 해금" : $"강화 ₩{next.cost:N0}";
            row.button.interactable = hasNext && canUpgrade;
        }
    }
}
