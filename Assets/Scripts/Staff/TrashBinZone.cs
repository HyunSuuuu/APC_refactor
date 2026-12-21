using APC.Interaction;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 휴게실 쓰레기통 (M27-3 → 2026-12-10 사용자 개편): 용량 무제한, 플레이어만 쓴다.
    /// 휴게실 바닥에서 주운 쓰레기(`RestTrashCarry.Carried`)를 든 채 둘레 존에 멈춰 서면 머리 위 게이지(HeadGaugeBar)가
    /// 1개당 `secondsPerTrash`(0.3초 `임시`)씩 차고, 다 차면 든 쓰레기를 모두 버린다.
    /// 쓰레기 수 글자(`쓰레기 n/50`)는 삭제 (2026-12-11 사용자). M53-6: 강화 단계(M50-9) · 상태 입간판 삭제, 놓는 것은 선택.
    /// </summary>
    public sealed class TrashBinZone : GaugeZone
    {
        [SerializeField, Min(0.05f), Tooltip("쓰레기 1개 버리는 시간 (초) `임시`")] float secondsPerTrash = 0.3f;
        [SerializeField, Tooltip("버릴 때 튀는 모델")] Transform model;
        [Inject] RestTrashCarry trashCarry; // 옛 RestTrash 정적 (남김 다시 고치기)
        protected override bool CanProgress(Interactor who) => !who.RestrictToTarget && trashCarry.Carried > 0; // 플레이어만

        protected override float Advance(Interactor who, float current, float deltaTime) => current + deltaTime / (secondsPerTrash * trashCarry.Carried);

        protected override void OnCompleted(Interactor who)
        {
            trashCarry.ClearCarried(model != null ? model.position : transform.position);
            ResetGauge();
            if (model != null)
            {
                model.DOKill(true);
                model.DOPunchScale(Vector3.one * 0.25f, 0.3f, 6, 0.5f);
            }
        }
    }
}
