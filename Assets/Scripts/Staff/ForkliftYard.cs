using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 지게차 구역 (M28-5, 기획 발표 PPT): 주차 자리(`spots`)에 **알바가 안 탄 지게차**가 서 있다 = 가진 대수(SiteExpansion.Forklifts) − 탄 알바 수. 열쇠 받은 알바가 와서 타고, 내릴 때 여기 세운다 (2026-12-10).
    /// 지게차 구역을 놓아야 컴퓨터 `구역` 탭에서 지게차를 살 수 있다. 지게차 운반 규칙(D 가구)은 그대로 — 기획 뒤.
    /// 지게차 모델(`forkliftModel`)은 자리마다 처음 한 번 만들어 켜고 끈다.
    /// **M53-4 (2026-12-15 사용자, GDD 4.2)**: 지게차 구역 모듈 삭제 → 오브젝트 상점 '지게차' = 이 컴포넌트가 붙은 주차 자리 1개 + 지게차 1대(2 × 3m).
    /// 대수 = 놓인 자리 수(`Count`), 서 있는 지게차 = 자리 수 − 탄 알바 수. 자리가 여러 개라 탈 때 · 세울 때 가장 가까운 자리.
    /// </summary>
    public sealed class ForkliftYard : MonoBehaviour
    {
        [Inject] APC.Data.GameDatabase database; // R2-5
        [SerializeField, Tooltip("주차 자리 (지게차가 서는 곳 · 방향)")] Transform[] spots;
        [SerializeField, Tooltip("서 있는 지게차 모델 (Prop Forklift)")] GameObject forkliftModel;
        [SerializeField, Tooltip("모델 재질 (M_Prop)")] Material material;

        GameObject parked; // 서 있는 지게차 모델 (자리 하나)

        internal const float ShadowSize = 2.4f; // 지게차 블롭 그림자 지름 (m) — 탄 알바와 같게
        internal const float BoardRadius = 2f; // 놓은 곳이 주차 지게차에서 이만큼 안 (m) `임시`

        bool closing;

        internal Transform Spot => spots != null && spots.Length > 0 ? spots[0] : transform;

        /// <summary>치우는 중 (열쇠를 못 줌, `ForkliftYards.Closing`).</summary>
        internal bool IsClosing => closing;

        APC.Core.Registration<ForkliftYard> registration; // 켜진 동안 Registry<ForkliftYard>에 (R3-1, 옛 정적 목록 — 질의는 ForkliftYards)
        [Inject] void BindRegistry(APC.Core.Registry<ForkliftYard> registry) => registration.Bind(registry, this);
        [Inject] ForkliftYards yards; // R3-1

        /// <summary>그 모듈 안의 지게차 구역을 치우는 중으로 표시 — 열쇠를 못 주고, 다 세우면 ModulePanel이 치운다. 구역이 없으면 false.</summary>
        public static bool Close(Component module)
        {
            var yard = module != null ? module.GetComponentInChildren<ForkliftYard>(true) : null;
            if (yard == null) return false;
            yard.closing = true;
            return true;
        }

        void OnEnable() => registration.Enable(this);

        void OnDisable() => registration.Disable(this);

        void Update()
        {
            if (forkliftModel == null) return;
            var on = yards != null && yards.IndexOf(this) < yards.FreeCount; // 서 있는 것 = 목록 앞쪽 (탄 알바 수만큼 빠짐)
            if (on && parked == null)
            {
                parked = Core.Spawn.Instantiate(forkliftModel, Spot, false);
                foreach (var r in parked.GetComponentsInChildren<Renderer>())
                {
                    if (material != null) r.sharedMaterial = material;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 타고 나가면 구운 그림자가 남는다 → 블롭으로 (2026-12-14 사용자)
                }
                Visuals.BlobShadow.Attach(parked, ShadowSize);
                Core.FacilityPop.Play(parked.transform, database.Logistics.FacilityPopDuration);
            }
            if (parked != null && parked.activeSelf != on) parked.SetActive(on);
        }
    }
}
