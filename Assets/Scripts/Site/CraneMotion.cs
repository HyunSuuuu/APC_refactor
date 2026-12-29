using DG.Tweening;
using UnityEngine;

namespace APC.Site
{
    /// <summary>크레인 움직임 (2026-12-29 사용자): 팔이 좌우로 살짝 돌고, 끝에서 멈출 때마다 집게발이 벌어졌다 오므라든다. 겉모습만.</summary>
    public sealed class CraneMotion : MonoBehaviour
    {
        [SerializeField, Tooltip("팔 (축 = 용수철 가운데)")] Transform boom;
        [SerializeField, Tooltip("집게발 (축 = 위쪽 끝, 앞 = 바깥쪽)")] Transform[] claws;

        const float Swing = 12f, SwingSeconds = 2.4f, Spread = 16f, GripSeconds = 0.45f; // `임시`

        void Start()
        {
            boom.localRotation = Quaternion.Euler(0f, -Swing, 0f);
            var loop = DOTween.Sequence();
            foreach (var side in new[] { Swing, -Swing })
            {
                loop.Append(boom.DOLocalRotate(new Vector3(0f, side, 0f), SwingSeconds).SetEase(Ease.InOutSine));
                var grip = loop.Duration();
                foreach (var claw in claws)
                    loop.Insert(grip, claw.DOLocalRotateQuaternion(claw.localRotation * Quaternion.Euler(-Spread, 0f, 0f), GripSeconds).SetEase(Ease.InOutSine).SetLoops(2, LoopType.Yoyo));
            }
            loop.SetLoops(-1).SetLink(gameObject);
            loop.Goto(Random.value * loop.Duration(false), true); // 여러 대가 똑같이 움직이지 않게
        }
    }
}
