using APC.Core;
using APC.Interaction;
using APC.UI;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Contracts
{
    /// <summary>
    /// 사무실 방 컴퓨터 (GDD 4.3, M30-2 2026-11-30: 방마다 컴퓨터, 탭을 나눔). 게이지가 차면 책상 팝업을 연다. 벗어나면 게이지를 되돌린다.
    /// 인사 담당실 = `고용 | 명부`, 사무실 = `설비 | 트럭 | 구역 | 벨트`, 사장실 = `스탯`(플레이어 업그레이드).
    /// 해금 레벨 전에는 모델(자식)이 숨겨지고 열리지 않으며, 그 레벨이 되면 팝 연출로 올라온다 (unlockLevel 1이면 처음부터).
    /// 방 모듈 프리팹 안에 있으므로 팝업은 씬에서 찾는다 (ContractPopup.Instance).
    /// </summary>
    public sealed class ContractPC : GaugeZone
    {
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.UI.ContractPopup contractPopup; // R2-5
        [SerializeField, Tooltip("어느 방 컴퓨터인가 — 여는 탭이 다르다 (M30-2)")] ContractPopup.Desk room;
        [SerializeField, Min(1), Tooltip("컴퓨터가 올라오는 레벨 (GDD 10.3). 1 = 처음부터")] int unlockLevel = 1;

        public ContractPopup.Desk Room => room;

        bool Unlocked => levelProgress.Level.CurrentValue >= unlockLevel;

        void Start()
        {
            Duration = database.Logistics.OfficeGaugeDuration;
            if (unlockLevel <= 1) return;
            var shown = Unlocked;
            SetModelShown(shown);
            levelProgress.Level.Subscribe(_ =>
            {
                if (shown || !Unlocked) return;
                shown = true;
                SetModelShown(true);
                FacilityPop.Play(transform, database.Logistics.FacilityPopDuration);
            }).AddTo(this);
        }

        void SetModelShown(bool on)
        {
            foreach (Transform child in transform) child.gameObject.SetActive(on);
        }

        protected override bool CanProgress(Interactor who) => Unlocked;

        protected override void OnCompleted(Interactor who)
        {
            if (contractPopup != null) contractPopup.Open(room);
        }

        protected override void OnExit(Interactor who) => ResetGauge();
    }
}
