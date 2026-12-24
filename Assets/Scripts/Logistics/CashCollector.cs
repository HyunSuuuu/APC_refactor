using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>현금을 흡수할 수 있는 대상 (플레이어). 현금 존이 이 목록에서 가까운 대상을 찾는다 (GDD 7.5).</summary>
    public sealed class CashCollector : MonoBehaviour
    {
        APC.Core.Registration<CashCollector> registration; // 켜진 동안 Registry<CashCollector>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<CashCollector> registry) => registration.Bind(registry, this);

        [SerializeField, Tooltip("현금 뭉치가 날아와 사라지는 지점 (발 기준)")] Vector3 catchOffset = new(0f, 1f, 0f);


        public Vector3 CatchPoint => transform.position + catchOffset;


        void OnEnable() => registration.Enable(this);

        void OnDisable() => registration.Disable(this);
    }
}
