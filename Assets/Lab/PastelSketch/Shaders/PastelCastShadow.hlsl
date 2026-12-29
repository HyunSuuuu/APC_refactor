// 바닥 그래프(APC/Pastel/PastelFloor)만 쓰는 노드: 방향광 그림자 지도를 읽어 0(밝음) ~ 1(그늘)을 준다. 색은 PastelShade가 Hue Shift로 입힌다.
// 다른 그래프에 넣으면 아래 multi_compile만큼 변형이 는다 — 프로젝트 규칙대로 그림자는 바닥만 받는다.
#pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
#ifndef APC_PASTEL_CAST_SHADOW_INCLUDED
#define APC_PASTEL_CAST_SHADOW_INCLUDED

#if !defined(SHADERGRAPH_PREVIEW)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

half PastelLit(float3 p)
{
    float4 coord = TransformWorldToShadowCoord(p);
    return any(coord.xyz <= 0) || any(coord.xyz >= 1) ? 1 : MainLightRealtimeShadow(coord);
}
#endif

void PastelCastShadow_float(float3 PositionWS, float Softness, out float Shadow)
{
    Shadow = 0;
#if !defined(SHADERGRAPH_PREVIEW) && (defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE))
    float s = Softness;
    half lit = PastelLit(PositionWS) + PastelLit(PositionWS + float3(s, 0, s)) + PastelLit(PositionWS + float3(-s, 0, s))
             + PastelLit(PositionWS + float3(s, 0, -s)) + PastelLit(PositionWS - float3(s, 0, s));
    Shadow = 1 - lit * 0.2;
#endif
}

#endif
