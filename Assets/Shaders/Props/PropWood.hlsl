// 셰이더 그래프 APC/APCWood의 Custom Function용. 나무 결.
#ifndef APC_PROP_WOOD_INCLUDED
#define APC_PROP_WOOD_INCLUDED
#include "PropCommon.hlsl"

// 회색 · 흰색은 나무 색으로, 진한 색은 칠한 나무로 (APC/SoftTone과 같은 결)
void PropWood_float(float3 Color, float3 PositionWS, float3 NormalWS, float3 Light, float3 Dark, float Size, float Strength, out float3 Out)
{
    Out = Color;
#if !defined(SHADERGRAPH_PREVIEW)
    Out = lerp(Color, WoodSurface(Color, PropPlane(PositionWS, NormalWS), max(Size, 0.001), 1, Light, Dark), Strength);
#endif
}

#endif
