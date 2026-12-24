// 셰이더 그래프(APC/Matte)의 Custom Function용 — 선반에 올라간 상자가 플레이어를 가리면 선반과 같이 구멍을 뚫는다.
// WallCutout.cs가 재질 사본에 _WALL_CUTOUT을 켤 때만 계산한다 (키워드는 그래프에 선언).
#ifndef APC_CAPSULE_CUTOUT_INCLUDED
#define APC_CAPSULE_CUTOUT_INCLUDED

#if defined(_WALL_CUTOUT) && !defined(SHADERGRAPH_PREVIEW)
#include "../WallCutout.hlsl"
#endif

void CapsuleCutout_float(float3 Color, float3 PositionWS, float2 Pixel, float Front, out float3 Out)
{
    Out = Color;
#if defined(_WALL_CUTOUT) && !defined(SHADERGRAPH_PREVIEW)
    // APC/MatCapToon과 같게: 사본은 양면이라 뒷면은 남긴 밑동 안에서만 그린다
    if (Front < 0.5) clip(_WallCutoutCount > 0 && PositionWS.y < _WallCutoutShelf.w ? 1 : -1);
    else WallCutoutClipAt(PositionWS, Pixel, false);
#endif
}

#endif
