using DG.Tweening;
using UnityEngine;

namespace APC.Site
{
    /// <summary>곰돌이 젠가 움직임 (2026-12-30 사용자): 곰이 상자를 탑에 내려놓고, 사다리를 내려가 새 상자를 안고 올라온다. 등의 태엽은 늘 돈다. 겉모습만.</summary>
    public sealed class StorageMotion : MonoBehaviour
    {
        [SerializeField] Transform bear;
        [SerializeField, Tooltip("곰 등의 태엽")] Transform spring;
        [SerializeField] Transform box;

        // 모델 좌표 (곰 앞 = −x). FBX 원점이 모두 건물 바닥이라 도는 축을 여기 적는다 — 모양이 바뀌면 다시 잰다
        static readonly Vector3 Feet = new(0.776f, 2.65f, -0.393f), BoxBase = new(0.071f, 3.366f, -0.374f);
        static readonly Vector3 Key = new(1.5f, 3.441f, -0.468f), KeyAxis = new Vector3(0.957f, 0.29f, 0f).normalized;
        static readonly Vector3 Place = new(-0.35f, -0.06f, 0f); // 안은 자리 → 탑 윗면
        static readonly Vector3 Aside = new(0.15f, 0f, 0f);      // 사다리를 탈 때 탑에서 떨어지는 만큼
        static readonly Vector3 Rung = new(0.093f, -0.344f, 0f); // 사다리 한 칸

        const int Rungs = 5;
        const float TurnSeconds = 1.6f, StepSeconds = 0.26f; // `임시`

        void Start()
        {
            var body = Pivot("BearPivot", bear.parent, Vector3.zero, Feet, bear);
            var key = Pivot("SpringPivot", body, Feet, Key, spring);
            var load = Pivot("BoxPivot", body, Feet, BoxBase, box);
            Vector3 held = load.localPosition, placed = held + Place;

            DOVirtual.Float(0f, 360f, TurnSeconds, a => key.localRotation = Quaternion.AngleAxis(a, KeyAxis)).SetEase(Ease.Linear).SetLoops(-1).SetLink(gameObject);

            var loop = DOTween.Sequence();
            // 내려놓기: 몸을 숙이며 밀고, 펴면서 놓는다 → 상자는 탑으로 들어간다
            loop.Append(body.DOLocalRotate(new Vector3(0f, 0f, 9f), 0.4f).SetEase(Ease.InOutSine));
            loop.Join(load.DOLocalMove(placed + new Vector3(0f, 0.12f, 0f), 0.4f).SetEase(Ease.InOutSine));
            loop.Append(body.DOLocalRotate(Vector3.zero, 0.3f).SetEase(Ease.InOutSine));
            loop.Join(load.DOLocalMove(placed, 0.3f).SetEase(Ease.InQuad));
            loop.AppendInterval(0.3f);
            loop.Append(load.DOScale(Vector3.zero, 0.3f).SetEase(Ease.InBack));
            // 옆으로 돌아 내려간다
            loop.Append(body.DOLocalRotate(new Vector3(0f, 90f, 0f), 0.35f).SetEase(Ease.InOutSine));
            loop.Join(body.DOLocalMove(Feet + Aside, 0.35f).SetEase(Ease.InOutSine));
            loop.Append(load.DOLocalMove(held, 0.01f));
            for (var i = 1; i <= Rungs; i++) loop.Append(body.DOLocalMove(Feet + Aside + Rung * i, StepSeconds).SetEase(Ease.OutQuad));
            // 새 상자를 안고 올라온다
            loop.Append(load.DOScale(Vector3.one, 0.35f).SetEase(Ease.OutBack));
            for (var i = Rungs - 1; i >= 0; i--) loop.Append(body.DOLocalMove(Feet + Aside + Rung * i, StepSeconds * 1.3f).SetEase(Ease.OutQuad));
            loop.Append(body.DOLocalRotate(Vector3.zero, 0.35f).SetEase(Ease.InOutSine));
            loop.Join(body.DOLocalMove(Feet, 0.35f).SetEase(Ease.InOutSine));
            loop.AppendInterval(0.5f);
            loop.SetLoops(-1).SetLink(gameObject);
            loop.Goto(Random.value * loop.Duration(false), true); // 여러 채가 똑같이 움직이지 않게
        }

        /// <summary>모델 좌표 at에 축을 두고 part를 그 아래로 (origin = parent의 모델 좌표). 건물이 크기 0에서 커지는 중이라 로컬 값만 쓴다.</summary>
        static Transform Pivot(string name, Transform parent, Vector3 origin, Vector3 at, Transform part)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = at - origin;
            part.SetParent(pivot, false);
            part.localPosition = -at;
            return pivot;
        }
    }
}
