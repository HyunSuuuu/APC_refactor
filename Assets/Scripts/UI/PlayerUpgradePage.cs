using System;
using APC.Characters;
using APC.Contracts;
using APC.Core;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 플레이어 업그레이드 페이지 · 창 (2026-12-28, UI 문서 40 · 41): 사장실 컴퓨터 → 능력 줄 → [업그레이드] → 지금 · 다음 단계 창 → 확인창 → 알림창.
    /// 값 · 비용은 <see cref="PlayerUpgrades"/>. 정확도는 플레이어에게 효과가 없어(GDD 7장) 줄만 있고 못 산다.
    /// UI는 씬 `HudTop/PlayerUpgrade`에 꺼진 채 있다.
    /// </summary>
    public sealed class PlayerUpgradePage : MonoBehaviour
    {
        const int FaceSize = 384;

        [Serializable]
        struct Row
        {
            public Image icon;
            public TMP_Text stage, cost, buttonLabel;
            [Tooltip("코인 캡슐 — 다음 단계가 없으면 숨김")] public GameObject costPill;
            public Button button;
        }

        static readonly (string name, PlayerUpgradeKind? kind)[] Abilities =
        {
            ("이동 속도", PlayerUpgradeKind.MoveSpeed), ("힘", PlayerUpgradeKind.Carry), ("정확도", null),
        };

        [SerializeField, Tooltip("낮은 화면(가로)에서 줄여 다 보이게 할 창들")] RectTransform[] windows;

        [Header("40 페이지")]
        [SerializeField] GameObject pagePanel;
        [SerializeField] Button pageClose;
        [SerializeField, Tooltip("[설비 · 트럭] — 옛 컴퓨터 창의 나머지 탭")] Button facility;
        [SerializeField] RawImage face;
        [SerializeField] Color faceBack;
        [SerializeField, Tooltip("이동 속도 · 힘 · 정확도 순서")] Row[] rows;

        [Header("41 업그레이드 창")]
        [SerializeField] GameObject abilityPanel;
        [SerializeField] Button abilityClose, upgrade;
        [SerializeField] Image abilityIcon;
        [SerializeField] TMP_Text abilityTitle, abilityStage, abilityEffect, abilityCost, upgradeLabel;

        [Header("확인창 (UI 문서 2) · 알림창 (UI 문서 3)")]
        [SerializeField] GameObject confirmPanel;
        [SerializeField] TMP_Text confirmLabel;
        [SerializeField] Button confirmYes, confirmNo;
        [SerializeField] GameObject donePanel;
        [SerializeField] TMP_Text doneLabel;
        [SerializeField] Button doneOk;

        [Inject] PlayerUpgrades upgrades;
        [Inject] Wallet wallet;
        [Inject] PlayerMover player;
        [Inject] IDeskScreen deskScreen;

        RenderTexture photo;
        int picked;

        void Awake()
        {
            pageClose.onClick.AddListener(() => gameObject.SetActive(false));
            facility.onClick.AddListener(() => deskScreen.Open(Desk.Office));
            for (var i = 0; i < rows.Length; i++)
            {
                var index = i;
                rows[i].button.onClick.AddListener(() =>
                {
                    picked = index;
                    Show(abilityPanel);
                });
            }
            abilityClose.onClick.AddListener(() => Show(pagePanel));
            upgrade.onClick.AddListener(Ask);
            confirmNo.onClick.AddListener(() => confirmPanel.SetActive(false));
            confirmYes.onClick.AddListener(Upgrade);
            doneOk.onClick.AddListener(() => donePanel.SetActive(false));
            wallet.Cash.Subscribe(_ => Refresh()).AddTo(this);
        }

        void OnDestroy()
        {
            if (photo == null) return;
            photo.Release();
            Destroy(photo);
        }

        void OnRectTransformDimensionsChange()
        {
            var height = ((RectTransform)transform).rect.height;
            foreach (var window in windows) window.localScale = Vector3.one * Mathf.Min(1f, height / (window.rect.height + Mathf.Abs(window.anchoredPosition.y) * 2f + 40f));
        }

        public void Open()
        {
            gameObject.SetActive(true);
            if (photo == null) face.texture = photo = new RenderTexture(FaceSize, FaceSize, 24) { name = "PlayerFace", antiAliasing = 4 };
            if (!photo.IsCreated()) StaffPortrait.Capture(player.GetComponentInChildren<Animator>().gameObject, photo, faceBack); // 처음, 또는 앱 전환으로 그림을 잃었을 때
            Show(pagePanel);
        }

        void Show(GameObject panel)
        {
            pagePanel.SetActive(panel == pagePanel);
            abilityPanel.SetActive(panel == abilityPanel);
            confirmPanel.SetActive(false);
            donePanel.SetActive(false);
            Refresh();
        }

        void Refresh()
        {
            if (pagePanel.activeSelf) for (var i = 0; i < rows.Length; i++) RefreshRow(rows[i], Abilities[i].kind);
            if (abilityPanel.activeSelf) RefreshAbility();
        }

        void RefreshRow(Row row, PlayerUpgradeKind? ability)
        {
            if (ability is not { } kind)
            {
                row.stage.text = "준비 중";
                row.costPill.SetActive(false);
                row.button.interactable = false;
                row.buttonLabel.text = "준비 중";
                return;
            }
            var hasNext = upgrades.TryGetNext(kind, out var next);
            row.stage.text = StageText(kind, hasNext);
            row.costPill.SetActive(hasNext);
            row.cost.text = next.cost.ToString("N0");
            row.button.interactable = hasNext;
            row.buttonLabel.text = hasNext ? "업그레이드" : "최대";
        }

        void RefreshAbility()
        {
            var (title, ability) = Abilities[picked];
            var kind = ability.Value;
            var hasNext = upgrades.TryGetNext(kind, out var next);
            abilityTitle.text = $"{title} 업그레이드";
            abilityIcon.sprite = rows[picked].icon.sprite;
            abilityStage.text = StageText(kind, hasNext);
            var now = Effect(kind, kind == PlayerUpgradeKind.Carry ? upgrades.Capacity : upgrades.MoveSpeed);
            abilityEffect.text = hasNext ? $"효과: {now} → {Effect(kind, next.value)}" : $"효과: {now}";
            abilityCost.gameObject.SetActive(hasNext);
            abilityCost.text = $"비용: {next.cost:N0}";
            upgrade.interactable = upgrades.CanBuy(kind);
            upgradeLabel.text = !hasNext ? "최대 단계예요" : upgrade.interactable ? "업그레이드" : "돈이 부족해요";
        }

        int Stage(PlayerUpgradeKind kind) => (kind == PlayerUpgradeKind.Carry ? upgrades.CarryStep : upgrades.SpeedStep).CurrentValue + 1; // 단계 0 = 처음 = 1단계

        string StageText(PlayerUpgradeKind kind, bool hasNext) => hasNext ? $"{Stage(kind)}단계 → {Stage(kind) + 1}단계" : $"{Stage(kind)}단계";

        static string Effect(PlayerUpgradeKind kind, float value) => kind == PlayerUpgradeKind.Carry ? $"{value:0}개" : $"{value:0.0}";

        void Ask()
        {
            var (title, ability) = Abilities[picked];
            if (!upgrades.TryGetNext(ability.Value, out var next)) return;
            confirmLabel.text = $"{title}을(를) {Stage(ability.Value) + 1}단계로 올릴까요?\n비용 {next.cost:N0}";
            confirmPanel.SetActive(true);
        }

        void Upgrade()
        {
            confirmPanel.SetActive(false);
            var (title, ability) = Abilities[picked];
            if (!upgrades.TryBuy(ability.Value)) return;
            doneLabel.text = $"{title}이(가) {Stage(ability.Value)}단계가 됐어요";
            donePanel.SetActive(true);
            Refresh(); // 돈이 먼저 빠지고 단계가 나중에 올라 Cash 구독만으로는 옛 단계가 보인다
        }
    }
}
