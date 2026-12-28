using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 벽처럼 플레이어를 가리면 반투명해질 오브젝트 표시 (2026-11-19, 하차 · 상차 모듈의 `Parking` 등). 자식 렌더러 전부가 대상.
    /// 반투명 처리는 SiteWalls가 한다 (WallFadeConfig).
    /// </summary>
    public sealed class WallFadeTarget : MonoBehaviour
    {
        APC.Core.Registration<WallFadeTarget> registration; // 켜진 동안 Registry<WallFadeTarget>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<WallFadeTarget> registry) => registration.Bind(registry, this);

        Renderer[] renderers;


        public Renderer[] Renderers => renderers ??= GetComponentsInChildren<Renderer>(true);


        void OnEnable()
        {
            registration.Enable(this);
            foreach (var r in Renderers)
            {
                if (r == null) continue;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 벽처럼 그림자 없음 (SiteWalls.NoShadow)
                r.renderingLayerMask |= Visuals.WallCutout.KeepLayerBit; // 상하차 출구는 구멍을 안 뚫는다 (2026-12-28 사용자)
            }
        }

        void OnDisable() => registration.Disable(this);
    }
}
