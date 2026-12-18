using APC.Data;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 알바 자리 (R3-3) — 이 기능이 그 직무 자리를 파트마다 몇 개 주는지. `StaffService.SlotCount`가 켜진 것을 더한다.
    /// 하차 칸(하차) · 분류 작업대(분류) · 선반(보관) · 상차 칸(상차)에 붙어 있다 (옛: 직무마다 오브젝트 종류를 따로 셈).
    /// </summary>
    public sealed class StaffSeat : MonoBehaviour
    {
        [SerializeField, Tooltip("자리를 주는 직무")] StaffRole role;
        [SerializeField, Min(1), Tooltip("파트마다 자리 수")] int count = 1;

        APC.Core.Registration<StaffSeat> registration;
        [Inject] void BindRegistry(APC.Core.Registry<StaffSeat> registry) => registration.Bind(registry, this);

        public StaffRole Role => role;
        public int Count => count;

        void OnEnable() => registration.Enable(this);
        void OnDisable() => registration.Disable(this);
    }
}
