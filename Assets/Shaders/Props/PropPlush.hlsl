// 셰이더 그래프 APC/APCPlush의 Custom Function용. 봉제 인형: 솜털 · 천 결 · 봉제선과 실땀.
#ifndef APC_PROP_PLUSH_INCLUDED
#define APC_PROP_PLUSH_INCLUDED
#include "PropFur.hlsl"

#if !defined(SHADERGRAPH_PREVIEW)
// 엮은 천 한 면 (0 ~ 1): 가로 · 세로 올이 번갈아 볼록하다
float PlushWeave(float2 p)
{
    float2 a = 1 - abs(frac(p) - 0.5) * 2;
    float over = frac((floor(p.x) + floor(p.y)) * 0.5) * 2;
    return lerp(a.x, a.y, over) * 0.6 + a.x * a.y * 0.4;
}
#endif

// 천 결 + 봉제선. 봉제선은 물체 경계 상자 가운데를 지나는 평면(SeamDir = 물체 축)이 겉면과 만나는 줄이라 모델에 따로 심을 것이 없다
void PropPlush_float(float3 Color, float3 PositionWS, float3 NormalWS, float WeaveSize, float WeaveStrength, float3 SeamDir, float SeamOffset, float SeamWidth, float SeamStrength, float StitchGap, float3 ThreadColor, out float3 Out)
{
    Out = Color;
#if !defined(SHADERGRAPH_PREVIEW)
    float3 n = normalize(NormalWS);
    UNITY_BRANCH if (WeaveStrength > 0)
    {
        float3 p = SurfaceSpace(PositionWS - TransformObjectToWorld(float3(0, 0, 0))) / max(WeaveSize, 0.001), w = pow(abs(SurfaceSpace(n)), 4);
        float weave = (PlushWeave(p.zy) * w.x + PlushWeave(p.xz) * w.y + PlushWeave(p.xy) * w.z) / (w.x + w.y + w.z);
        Out *= 1 + (weave - 0.42) * WeaveStrength * saturate(2 - 2 * ToyPixel(float2(p.x + p.z, p.y)));
    }
    UNITY_BRANCH if (SeamStrength > 0)
    {
        float3 axis = normalize(TransformObjectToWorldDir(any(SeamDir) ? SeamDir : float3(0, 0, 1)));
        float3 center = (unity_RendererBounds_Min.xyz + unity_RendererBounds_Max.xyz) * 0.5, size = unity_RendererBounds_Max.xyz - unity_RendererBounds_Min.xyz;
        float3 p = PositionWS - center;
        float across = dot(n, axis), width = max(SeamWidth, 0.001);
        float d = (dot(p, axis) - SeamOffset) / sqrt(max(1 - across * across, 0.05)); // 겉면을 따라 잰 거리
        float pixel = max(fwidth(d), 1e-5);
        UNITY_BRANCH if (abs(d) < width * 4)
        {
            float3 up = abs(axis.y) < 0.9 ? normalize(float3(0, 1, 0) - axis * axis.y) : normalize(float3(1, 0, 0) - axis * axis.x);
            float2 flat = float2(dot(p, cross(axis, up)), dot(p, up));
            // 실땀 간격: 가운데를 도는 각도로 센다. 가운데에 가까우면 땀이 몰리므로 반지름이 반이 될 때마다 땀 수도 반으로
            float whole = (size.x + size.y + size.z) / 6, radius = max(length(flat), 0.001);
            float count = max(round(6.2832 * whole / max(StitchGap, 0.01) * exp2(round(log2(radius / whole)))), 1);
            float u = (frac(atan2(flat.x, flat.y) / 6.2832 * count) - 0.5) * 6.2832 * radius / count;
            float groove = exp2(-4 * d * d / (width * width));
            float puff = exp2(-0.35 * d * d / (width * width)) - groove; // 당겨져 볼록해진 옆
            float3 sewn = Out * (1 - groove * 0.42 + puff * 0.10);
            float thread = max(abs(u - d * 0.35) - width * 0.28, abs(d) - width * 1.5); // 봉제선을 비스듬히 건너는 실땀
            sewn = lerp(sewn, ThreadColor * (1 - 0.25 * saturate(abs(d) / (width * 1.5))), saturate(0.5 - thread / pixel));
            Out = lerp(Out, sewn, SeamStrength * smoothstep(0.1, 0.35, 1 - across * across)); // 평면과 나란한 면에서는 선이 길게 번져 감춘다
        }
    }
#endif
}

#endif
