// 방향광 그림자 지도에 실루엣을 찍는 정점 · 픽셀 (SunShadows, 2026-12-24). Core.hlsl과 UnityPerMaterial을 먼저 넣은 셰이더의 "ShadowCaster" 패스가 쓴다.
// 그림자를 받는 것은 바닥 판(APC/FloorShadow)뿐이라 자기 그림자 줄무늬가 없어 바이어스를 쓰지 않는다 (가는 기둥이 얇아지지 않게).
#ifndef APC_SHADOW_CASTER_INCLUDED
#define APC_SHADOW_CASTER_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

struct CasterAttributes
{
    float4 positionOS : POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

float4 CasterVert(CasterAttributes input) : SV_POSITION
{
    UNITY_SETUP_INSTANCE_ID(input);
    return ApplyShadowClamping(TransformObjectToHClip(input.positionOS.xyz));
}

half4 CasterFrag() : SV_Target { return 0; }

#endif
