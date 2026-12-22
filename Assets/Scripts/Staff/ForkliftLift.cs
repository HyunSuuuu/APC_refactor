using APC.Logistics;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 지게차 포크 올리기 (M36-2 A2): 위 `CarryStack`에 짐이 있으면 포크 · 팔레트 · 짐 바닥(`raised`)을 `height`만큼 올리고, 비면 내린다.
    /// 높이 0.28 = `Forklift.fbx` 클립(Take 001) 포크 y 0.28 → 0.56. 클립 대신 코드로 — 알바 100명 Animator 비용 없이.
    /// </summary>
    public sealed class ForkliftLift : MonoBehaviour, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [VContainer.Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        [SerializeField, Tooltip("같이 올라갈 것: 포크(Forkliift_Fork) · 팔레트 · ForkliftAnchor")] Transform[] raised;
        [SerializeField, Min(0f)] float height = 0.28f;
        [SerializeField, Min(0.01f), Tooltip("올리고 내리는 시간 (초)")] float duration = 0.3f;

        CarryStack stack;
        float[] baseY;
        float lift; // 0 = 내림, 1 = 올림

        void Awake()
        {
            stack = GetComponentInParent<CarryStack>();
            baseY = new float[raised.Length];
            for (var i = 0; i < raised.Length; i++) baseY[i] = raised[i].localPosition.y;
        }

        void OnEnable() => tick.Start(this);

        void OnDisable()
        {
            tick.Stop(this);
            lift = 0f;
            Apply();
        }

        void APC.Core.IUpdate.OnUpdate()
        {
            var target = stack != null && stack.Count.CurrentValue > 0 ? 1f : 0f;
            if (Mathf.Approximately(lift, target)) return;
            lift = Mathf.MoveTowards(lift, target, Time.deltaTime / duration);
            Apply();
        }

        void Apply()
        {
            var y = Mathf.SmoothStep(0f, 1f, lift) * height;
            for (var i = 0; i < raised.Length; i++)
            {
                var p = raised[i].localPosition;
                raised[i].localPosition = new Vector3(p.x, baseY[i] + y, p.z);
            }
        }
    }
}
