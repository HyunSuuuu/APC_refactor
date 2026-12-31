// 소품 셰이더 그래프 5종(APCClay · APCMetal · APCFur · APCWood · APCPlush)이 같이 쓰는 함수 (2026-12-31): 게임 공통 빛 방향 · 구운 AO · 매끈한 광 · 모서리 밝은 선.
// 종류마다 다른 부분은 PropWood · PropMetal · PropFur · PropPlush.hlsl.
// 데이터는 APC/SoftTone과 같은 것을 읽는다 — 정점 색 A = AO(1 = 트임), uv2 = 모서리 거리.
#ifndef APC_PROP_COMMON_INCLUDED
#define APC_PROP_COMMON_INCLUDED

#if !defined(SHADERGRAPH_PREVIEW)
#include "../Tone/SoftSurface.hlsl"
float4 _APC_ShadeDir; // 빛 쪽 방향 (월드). CameraRig가 넣는다
#endif

#define PROP_EDGE_STRENGTH 0.5 // APC/SoftTone의 _EdgeStrength와 같게 `임시`

// 전역이 안 들어온 씬(0)이면 재질의 방향
void PropLight_float(float3 Fallback, out float3 Out)
{
    Out = Fallback;
#if !defined(SHADERGRAPH_PREVIEW)
    if (any(_APC_ShadeDir.xyz)) Out = _APC_ShadeDir.xyz;
#endif
}

void PropAo_float(float HeightAo, float Open, float Strength, out float Out)
{
    Out = max(HeightAo, (1 - saturate(Open)) * Strength);
}

#if !defined(SHADERGRAPH_PREVIEW)
// 물체에 붙어 있는 면 위의 자리 (m)
float2 PropPlane(float3 positionWS, float3 normalWS)
{
    return SurfacePlane(SurfaceSpace(positionWS - TransformObjectToWorld(float3(0, 0, 0))), SurfaceSpace(normalWS));
}

// 빛이 흐르는 자리: 면이 바뀌어도 이어져 둥근 물체에 이음매가 없다
float2 PropFlow(float3 positionWS)
{
    float3 p = SurfaceSpace(positionWS - TransformObjectToWorld(float3(0, 0, 0)));
    return float2(p.x + p.z, p.y + (p.x - p.z) * 0.37);
}

// 노멀을 넓게 휘어 평평한 면에도 빛이 흐르게
float3 PropBend(float3 normalWS, float2 p, float amount)
{
    normalWS.xz += (float2(ToyNoise(p * 1.7), ToyNoise(p * 1.7 + 17.3)) - 0.5) * amount;
    return normalize(normalWS);
}
#define PROP_VIEW UNITY_MATRIX_V[2].xyz // 직교 카메라라 어디서나 같다
#endif

// 매끈한 표면의 넓은 광 (Clay · Metal · Wood). Bump = 손으로 빚은 듯한 낮은 굴곡, 0 = 완전히 매끈
void PropGloss_float(float3 Color, float3 PositionWS, float3 NormalWS, float3 LightDir, float Size, float Strength, float Bump, out float3 Out)
{
    Out = Color;
#if !defined(SHADERGRAPH_PREVIEW)
    float3 n = NormalWS;
    UNITY_BRANCH if (Bump > 0) n = PropBend(n, PropFlow(PositionWS), Bump);
    float shine = smoothstep(lerp(0.97, 0.6, Size), 1, dot(n, normalize(PROP_VIEW + LightDir)));
    Out = lerp(Color, 1, shine * Strength);
#endif
}

// 모서리 밝은 선 (APC/SoftTone과 같은 계산). Width = 메시 단위, 0 = 끔
void PropEdge_float(float3 Color, float4 Edge, float3 LineColor, float Width, float Lit, out float3 Out)
{
    Out = Color;
#if !defined(SHADERGRAPH_PREVIEW)
    if (Edge.y > 1.5) Edge = 0; // uv2가 없으면 uv1(벽 그라데이션, 2 이상)이 넘어온다
    float d = 1 - max(Edge.x, max(Edge.y, Edge.z));
    float pixel = max(fwidth(d), 1e-6);
    float bevel = saturate(1 - d / max(Width, pixel)) * saturate(Width / pixel) * Lit;
    Out = lerp(Color, LineColor, bevel * PROP_EDGE_STRENGTH * Max3(Color.r, Color.g, Color.b));
#endif
}

#endif
