using System;
using APC.Interaction;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 모듈 해금 발판 (GDD 4.4 · 9.3). 다 내면 그 배치의 묶음 전체를 해금한다 (+ XP, PurchasePad). SiteUnlocker가 만들고 놓는다.
    /// 시작 순서(StartSequence, 옛 GDD 9.6)도 쓴다: XP 없음, 배치 id가 없으면(건물 발판) 해금 없이 Purchased만 보낸다.
    /// </summary>
    public sealed class ExpansionPad : PurchasePad
    {
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        /// <summary>해금할 배치 (묶음의 대표 id). null이면 해금하지 않는다.</summary>
        public string PlacementId { get; private set; }

        /// <summary>다 냈을 때 (해금 뒤).</summary>
        public event Action Purchased;

        /// <summary>
        /// 돈을 넣어도 되는가 (M28-1 장 확장: 누적 금액). null이면 늘 true. false면 발판이 잠긴다 (M46-1 — 옛 '미리 넣고 99% 대기' 삭제).
        /// </summary>
        public Func<bool> FinishGate { get; set; }

        /// <summary>이름 글자 바꾸기 (누적 금액 진행 표시).</summary>
        public void Retitle(string title) => SetTitle(title);

        protected override bool CanProgress(Interactor who)
            => base.CanProgress(who) && (FinishGate == null || FinishGate()); // 누적 금액 조건 전엔 못 넣음 (M46-1)

        public void Setup(string placementId, string title, int cost)
        {
            PlacementId = placementId;
            SetupPad(title, cost);
        }

        protected override void OnPurchased(Interactor who)
        {
            if (!string.IsNullOrEmpty(PlacementId)) siteGrid.Unlock(PlacementId);
            Purchased?.Invoke();
        }
    }
}
