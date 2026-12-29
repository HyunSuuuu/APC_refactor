using System;
using APC.Interaction;
using UnityEngine;
using UnityEngine.UI;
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
        [Inject] SpaceOpenings openings;
        [Header("잠긴 구역 (UI 문서 12)")]
        [SerializeField] Image icon;
        [SerializeField, Tooltip("잠긴 구역을 여는 발판의 그림 (강화 발판은 돈 그림 그대로)")] Sprite lockIcon;

        string openedMessage;
        Renderer[] body;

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

        public override bool CanPay => base.CanPay && (FinishGate == null || FinishGate());

        /// <summary>잠긴 구역을 여는 발판인가 — 누르면 개방 말풍선이 뜨고, 다 내면 알림창이 뜬다.</summary>
        public bool OpensSpace => openedMessage != null;

        /// <param name="message">열린 뒤 알림창에 쓸 문장.</param>
        /// <param name="locked">발판 말고도 누를 수 있는 잠긴 건물.</param>
        public void SetOpensSpace(string message, Renderer[] locked = null)
        {
            openedMessage = message;
            body = locked;
            icon.sprite = lockIcon;
        }

        /// <summary>화면에서 누른 광선이 발판(onPad)이나 잠긴 건물에 닿는가.</summary>
        public bool IsHit(Ray ray, out bool onPad)
        {
            onPad = new Plane(Vector3.up, transform.position).Raycast(ray, out var enter) && Contains(ray.GetPoint(enter));
            return onPad || (body != null && Array.Exists(body, r => r != null && r.bounds.IntersectRay(ray)));

            bool Contains(Vector3 p) => WorldRect.Contains(new Vector2(p.x, p.z));
        }

        public void Setup(string placementId, string title, int cost)
        {
            PlacementId = placementId;
            SetupPad(title, cost);
        }

        protected override void OnPurchased(Interactor who)
        {
            if (!string.IsNullOrEmpty(PlacementId)) siteGrid.Unlock(PlacementId);
            Purchased?.Invoke();
            if (OpensSpace) openings.Open(openedMessage);
        }
    }
}
