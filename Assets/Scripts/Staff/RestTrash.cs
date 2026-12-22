using APC.Logistics;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 쓰레기 1개 (2026-12-10 사용자): 다 쉰 알바가 남긴다 (RestArea.DropTrash). **M53-6**: 앉았던 소파 앞에, 그 소파(`Owner`) 자식 · 목록으로 (옛 M49: 휴게실 바닥 무작위).
    /// 플레이어가 `PickupRadius` 안을 지나가면 저절로 주워 `Carried`에 더한다 → 쓰레기통(TrashBinZone)에 버린다.
    /// **M44-5 (규칙 1210)**: 상자를 들고 있으면 줍지 않고, 한 번에 `MaxCarried`(임시)까지. 쓰레기를 들고 있으면 상자를 못 든다 (Interactor.CanPickOrigin).
    /// 주운 쓰레기는 택배처럼 손(운반 스택 바닥)에 쌓인다 (2026-12-11, 머리 위 개수 글자 삭제).
    /// </summary>
    public sealed class RestTrash : MonoBehaviour, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        APC.Core.Registration<RestTrash> registration; // 켜진 동안 Registry<RestTrash>에 (옛 Find — 남김 다시 고치기)
        [Inject] void BindRegistry(APC.Core.Registry<RestTrash> registry) => registration.Bind(registry, this);

        [Inject] APC.Core.Registry<APC.Logistics.CashCollector> cashCollectors; // R3-1
        const float PickupRadius = 1.2f; // `임시`
        public const int MaxCarried = 10; // 플레이어가 한 번에 드는 쓰레기 `임시` (M44-5)

        [Inject] RestTrashCarry carry; // 줍기 · 버리기 · 풀 (옛 정적 목록 — 남김 다시 고치기)

        internal bool picked;
        internal float height;            // 쌓을 때 한 칸 높이 (모델 크기)
        internal Quaternion baseRotation; // 모델 기본 자세 (눕힌 각도)
        internal GameObject model;        // 풀 열쇠

        /// <summary>남긴 소파 (주우면 그 소파 목록에서 빠짐).</summary>
        internal RestSeat Owner { get; set; }

        void APC.Core.IUpdate.OnUpdate()
        {
            if (picked || cashCollectors.Count == 0) return;
            var player = cashCollectors[0];
            if (carry.Carried >= MaxCarried) return;
            var offset = player.transform.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > PickupRadius * PickupRadius) return; // 거리 먼저 — GetComponent는 반경 안에서만 (최적화 3차 C5)
            var stack = player.GetComponent<CarryStack>();
            if (stack != null && stack.Count.CurrentValue > 0) return; // 상자를 든 채로는 안 주움

            picked = true;
            if (Owner != null) Owner.RemoveTrash(this);
            Owner = null;
            // 택배처럼 손(운반 스택 바닥) 위에 쌓는다 (2026-12-11 사용자)
            var anchor = stack != null ? stack.Anchor : player.transform;
            var y = carry.Pick(this);
            transform.DOKill();
            transform.SetParent(anchor, true);
            transform.DOLocalJump(new Vector3(0f, y, 0f), 1f, 1, 0.3f).SetLink(gameObject);
            var localBase = Quaternion.Inverse(anchor.rotation) * baseRotation;
            transform.DOLocalRotateQuaternion(Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * localBase, 0.3f).SetLink(gameObject);
        }

        void OnEnable() { registration.Enable(this); tick.Start(this); }
        void OnDisable() { registration.Disable(this); tick.Stop(this); }
    }
}
