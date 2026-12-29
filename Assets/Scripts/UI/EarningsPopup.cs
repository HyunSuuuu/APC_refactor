using APC.Core;
using APC.Site;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 누적 수익 팝업 (UI 문서 24): HUD 돈 칸을 누르면 지금까지 번 돈과 다음 센터 레벨까지 모자란 돈을 보인다.
    /// 센터 레벨은 번 돈이 아니라 확장 값(`CenterLevel.csv`)을 내면 오르므로 '다음 레벨까지' = 값 − 가진 돈 (GDD 9.1).
    /// 창은 씬 `HudTop/Earnings`에 꺼진 채 있다. 떠 있는 동안 이동만 막고 시간은 흐른다 — 숫자도 바로 따라 바뀐다.
    /// </summary>
    public sealed class EarningsPopup : MonoBehaviour
    {
        const float PopSeconds = 0.2f;

        [SerializeField, Tooltip("HUD 돈 칸")] Button openButton;
        [SerializeField] GameObject panel;
        [SerializeField] RectTransform window;
        [SerializeField] TMP_Text earned, next;
        [SerializeField] Button ok;

        [Inject] GameManager game;
        [Inject] LevelProgress level;
        [Inject] Wallet wallet;
        [Inject] SiteExpansion expansion;

        public bool IsOpen => panel.activeSelf;

        void Awake()
        {
            panel.SetActive(false); // 씬에서 고치느라 켜 둔 채 저장해도 닫힌 채 시작
            openButton.onClick.AddListener(Open);
            ok.onClick.AddListener(Close);
        }

        void Start() => Observable.Merge(level.Xp, wallet.Cash, expansion.Stage).Subscribe(_ => { if (IsOpen) Refresh(); }).AddTo(this);

        void Open()
        {
            if (IsOpen || game.State.CurrentValue != GameState.Playing) return;
            game.OpenPopup(stopTime: false);
            panel.SetActive(true);
            Refresh();
            window.DOKill();
            window.localScale = Vector3.one * 0.9f;
            window.DOScale(1f, PopSeconds).SetEase(Ease.OutBack).SetUpdate(true).SetLink(window.gameObject);
        }

        public void Close()
        {
            if (!IsOpen) return;
            panel.SetActive(false);
            game.ClosePopup(stopTime: false);
        }

        void Refresh()
        {
            earned.SetGrouped(level.TotalXp, "₩");
            var left = expansion.UpgradePrice - wallet.Cash.CurrentValue;
            if (expansion.IsMaxStage) next.text = "최고 레벨";
            else if (left <= 0) next.text = "지금 넓힐 수 있어요";
            else next.SetGrouped(left, "₩");
        }
    }
}
