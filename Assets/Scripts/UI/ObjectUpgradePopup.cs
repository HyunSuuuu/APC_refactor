using APC.Core;
using APC.Data;
using APC.Logistics;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 오브젝트 업그레이드 팝업 (2026-12-28, UI 문서 43): 지금 → 다음 단계 그림 · 스탯 줄 · 필요 재화 → 확인창 → 알림창. 배치 페이지의 [업그레이드]가 연다.
    /// 단계가 있는 것은 선반뿐이다. 값 = `EconomyConfig.ShelfStageCosts` (컴퓨터 설비 탭과 같음). 배치 저장과 상관없이 바로 오르고 돈도 바로 낸다.
    /// UI는 씬 `HudTop/ObjectPlace/Upgrade`에 꺼진 채 있다.
    /// </summary>
    public sealed class ObjectUpgradePopup : MonoBehaviour
    {
        const float WindowSpace = 1140f; // 창 960 + 위로 80 올린 만큼 양쪽 + 여백

        [SerializeField] RectTransform window;
        [SerializeField] Button close, upgrade;
        [SerializeField] Image nowIcon, nextIcon;
        [SerializeField, Tooltip("다음 단계 그림 · 화살표 · 필요 재화 — 최대 단계면 숨김")] GameObject[] nextParts;
        [SerializeField] TMP_Text title, nowStage, nextStage, statLabel, priceLabel, upgradeLabel;
        [SerializeField, Tooltip("확인창 (UI 문서 2)")] GameObject confirmPanel;
        [SerializeField] TMP_Text confirmLabel;
        [SerializeField] Button confirmYes, confirmNo;
        [SerializeField, Tooltip("알림창 (UI 문서 3)")] GameObject donePanel;
        [SerializeField] TMP_Text doneLabel;
        [SerializeField] Button doneOk;

        [Inject] GameDatabase database;
        [Inject] Wallet wallet;
        [Inject] Warehouse warehouse;

        Shelf shelf;
        ObjectDefinition definition;

        int[] Costs => database.Economy.ShelfStageCosts;

        void Awake()
        {
            close.onClick.AddListener(() => gameObject.SetActive(false));
            upgrade.onClick.AddListener(() =>
            {
                confirmLabel.text = $"{definition.displayName}을(를) {shelf.Stage + 1}단계로 올릴까요?\n필요 재화 {Costs[shelf.Stage - 1]:N0}";
                confirmPanel.SetActive(true);
            });
            confirmNo.onClick.AddListener(() => confirmPanel.SetActive(false));
            confirmYes.onClick.AddListener(Upgrade);
            doneOk.onClick.AddListener(() => donePanel.SetActive(false));
        }

        void OnRectTransformDimensionsChange() => window.localScale = Vector3.one * Mathf.Min(1f, ((RectTransform)transform).rect.height / WindowSpace);

        public void Open(Shelf target, ObjectDefinition of)
        {
            shelf = target;
            definition = of;
            gameObject.SetActive(true);
            confirmPanel.SetActive(false);
            donePanel.SetActive(false);
            title.text = $"{definition.displayName} 업그레이드";
            nowIcon.sprite = nextIcon.sprite = definition.icon;
            Refresh();
        }

        void Refresh()
        {
            var stage = shelf.Stage;
            var max = stage > Costs.Length;
            foreach (var part in nextParts) part.SetActive(!max);
            nowStage.text = $"{stage}단계";
            nextStage.text = $"{stage + 1}단계";
            var now = shelf.CapacityAt(stage);
            if (max)
            {
                statLabel.text = $"보관 상자  {now}";
                upgradeLabel.text = "최대 단계예요";
                upgrade.interactable = false;
                return;
            }
            var next = shelf.CapacityAt(stage + 1);
            statLabel.text = $"보관 상자  {now} → {next}  (+{next - now})";
            priceLabel.text = $"필요 재화 {Costs[stage - 1]:N0}";
            var enough = wallet.Cash.CurrentValue >= Costs[stage - 1];
            upgrade.interactable = enough;
            upgradeLabel.text = enough ? "업그레이드" : "돈이 부족해요";
        }

        void Upgrade()
        {
            confirmPanel.SetActive(false);
            if (!wallet.TrySpend(Costs[shelf.Stage - 1])) return;
            warehouse.RaiseShelfStage(shelf);
            doneLabel.text = $"{definition.displayName}이(가) {shelf.Stage}단계가 됐어요";
            donePanel.SetActive(true);
            Refresh();
        }
    }
}
