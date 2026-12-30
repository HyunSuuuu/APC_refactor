// 곡면 렌더링 시험 (2026-12-30, Document/CurvedWorldCheckList.md): 그림만 휜다 — 화면에 그리기 직전에 높이만 내린다.
// 값은 전역이며 Visuals/CurvedWorld.cs가 메인 카메라를 그리는 동안만 넣는다. 세기 0(안 넣은 씬 · 에디터)이면 그대로.
// 색 · 컷아웃 · 실내 판정 · 그림자는 평평한 위치로 계산한다 → positionWS는 그대로 두고 positionCS만 CurvedHClip으로 구한다. ShadowCaster는 휘지 않는다.
#ifndef APC_CURVED_WORLD_INCLUDED
#define APC_CURVED_WORLD_INCLUDED

float4 _CurvedCenter; // xyz = 휘지 않는 한가운데 (카메라가 보는 땅), w = 세기 (1/m, 0 = 끔)
float4 _CurvedAxis;   // xy = 카메라가 보는 수평 방향 (월드 xz), z = 0 원통 · 1 공

float CurvedDrop(float2 xz)
{
    float2 d = xz - _CurvedCenter.xz;
    float along = dot(d, _CurvedAxis.xy);
    return _CurvedCenter.w * lerp(along * along, dot(d, d), _CurvedAxis.z);
}

float3 CurvedBend(float3 positionWS) { positionWS.y -= CurvedDrop(positionWS.xz); return positionWS; }
// xz가 안 바뀌므로 같은 값을 더하면 정확히 되돌아온다 (깊이에서 월드 위치를 구한 곳)
float3 CurvedFlatten(float3 bentWS) { bentWS.y += CurvedDrop(bentWS.xz); return bentWS; }

#ifndef SHADERGRAPH_PREVIEW
float4 CurvedHClip(float3 positionWS) { return TransformWorldToHClip(CurvedBend(positionWS)); }
#endif

// 셰이더 그래프(APC/CapsuleClear)의 Vertex Position용 — 물체 공간 → 물체 공간
void CurvedObject_float(float3 PositionOS, out float3 Out)
{
#ifdef SHADERGRAPH_PREVIEW
    Out = PositionOS;
#else
    Out = _CurvedCenter.w == 0 ? PositionOS : TransformWorldToObject(CurvedBend(TransformObjectToWorld(PositionOS)));
#endif
}

#endif
