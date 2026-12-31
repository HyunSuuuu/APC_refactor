// 셰이더 그래프 APC/APCMetal의 Custom Function용. 금속 반사.
#ifndef APC_PROP_METAL_INCLUDED
#define APC_PROP_METAL_INCLUDED
#include "PropCommon.hlsl"

// 하늘 · 바닥이 비친 두 색 + 또렷한 반짝임. 환경맵은 쓰지 않는다. Sharpness = 하늘과 바닥 경계의 또렷함
void PropMetal_float(float3 Color, float3 PositionWS, float3 NormalWS, float3 LightDir, float3 Sky, float3 Ground, float Sharpness, float Strength, out float3 Out)
{
    Out = Color;
#if !defined(SHADERGRAPH_PREVIEW)
    float2 p = PropFlow(PositionWS);
    float3 n = PropBend(NormalWS, p, 0.25);
    float up = reflect(-PROP_VIEW, n).y;
    float soft = lerp(0.9, 0.08, Sharpness);
    float3 metal = Color * lerp(Ground, Sky, smoothstep(-soft, soft, up));
    float sweep = smoothstep(0.45, 0.95, ToyNoise(float2((p.x + p.y) * 1.6, 0.5))); // 평평한 면에 비스듬히 흐르는 빛
    float glint = smoothstep(lerp(0.80, 0.955, Sharpness), 1, dot(n, normalize(PROP_VIEW + LightDir)));
    metal = lerp(metal, 1, max(glint * 0.75, sweep * 0.22));
    Out = lerp(Color, metal, Strength);
#endif
}

#endif
