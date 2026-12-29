using DG.Tweening;
using UnityEngine;

namespace APC.Site
{
    /// <summary>작업대 움직임 (2026-12-30 사용자): 정비 알바가 앞에 있는 동안 망치가 벽에서 내려와 상판을 두드리고 바이스 손잡이가 돈다. 겉모습만.</summary>
    public sealed class WorkbenchMotion : MonoBehaviour
    {
        [SerializeField, Tooltip("두드릴 때 눌리는 책상 = `Art/Body` (`Art` 크기는 `SizedModel`이 정한다)")] Transform art;
        [SerializeField, Tooltip("망치 (축 = 자루 끝, 제자리 = 벽)")] Transform hammer;
        [SerializeField, Tooltip("바이스 손잡이 (축 = 나사 가운데)")] Transform handle;
        [SerializeField, Tooltip("두드릴 때 자루 끝이 오는 곳 (`Art` 로컬)")] Vector3 grip;

        const float ReachSeconds = 0.35f, TurnSeconds = 1.6f; // `임시`

        Vector3 hung;
        Sequence knock;
        Tween turn;

        void Awake() => hung = hammer.localPosition;

        /// <summary>일을 시작한다. <see cref="Stop"/>까지 되풀이한다.</summary>
        public void Work()
        {
            Halt();
            hammer.DOLocalMove(grip, ReachSeconds).SetEase(Ease.OutQuad).SetLink(gameObject);
            hammer.DOLocalRotate(new Vector3(0f, 0f, -20f), ReachSeconds).SetLink(gameObject);
            knock = DOTween.Sequence()
                .Append(hammer.DOLocalRotate(new Vector3(0f, 0f, 90f), 0.14f).From(new Vector3(0f, 0f, -20f), false).SetEase(Ease.InQuad)) // 옆으로 눕혀 내려친다 — 머리의 때리는 면이 아래로
                .Append(hammer.DOLocalRotate(new Vector3(0f, 0f, -20f), 0.3f).SetEase(Ease.OutQuad))
                .Join(art.DOPunchScale(new Vector3(0.02f, -0.05f, 0.02f), 0.25f, 4, 0.5f))
                .AppendInterval(0.1f)
                .SetLoops(-1).SetDelay(ReachSeconds).SetLink(gameObject);
            turn = handle.DOLocalRotate(new Vector3(0f, 0f, 360f), TurnSeconds, RotateMode.FastBeyond360).SetEase(Ease.InOutSine).SetLoops(-1).SetLink(gameObject);
        }

        /// <summary>망치를 벽에 도로 건다.</summary>
        public void Stop()
        {
            if (knock == null) return;
            Halt();
            hammer.DOLocalMove(hung, ReachSeconds).SetEase(Ease.InOutQuad).SetLink(gameObject);
            hammer.DOLocalRotate(Vector3.zero, ReachSeconds).SetLink(gameObject);
        }

        void Halt()
        {
            knock?.Kill();
            turn?.Kill();
            knock = null;
            hammer.DOKill();
            art.localScale = Vector3.one;
        }
    }
}
