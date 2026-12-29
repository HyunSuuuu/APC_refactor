using DG.Tweening;
using UnityEngine;

namespace APC.Site
{
    /// <summary>수리소 셔터 (2026-12-29 사용자): 정비 알바가 앞에 오면 위로 말려 올라갔다가 닫힌다. 겉모습만 — 길 · 충돌은 그대로.</summary>
    public sealed class WorkshopDoor : MonoBehaviour
    {
        [SerializeField, Tooltip("셔터 (축 = 위쪽 끝)")] Transform door;

        const float MoveSeconds = 0.6f; // `임시`
        static readonly Vector3 Rolled = new(0.86f, 0.12f, 0.3f); // 말린 셔터 — 폭 · 앞뒤도 줄여 손잡이 · 모서리가 아치 뒤로 들어간다

        Sequence motion;

        /// <summary>열고 seconds초 뒤 닫는다. 열려 있으면 그만큼 더 열어 둔다.</summary>
        public void Open(float seconds)
        {
            motion?.Kill();
            motion = DOTween.Sequence()
                .Append(door.DOScale(Rolled, MoveSeconds).SetEase(Ease.InOutQuad))
                .AppendInterval(seconds)
                .Append(door.DOScale(Vector3.one, MoveSeconds).SetEase(Ease.OutBounce))
                .SetLink(gameObject);
        }
    }
}
