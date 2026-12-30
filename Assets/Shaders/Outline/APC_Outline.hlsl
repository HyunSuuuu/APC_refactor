// 스텐실 인버티드 헐 외곽선 함수 (APC/OutlineStencil · APC/Toon · APC/MatCapToon 공용). 패스 정의(Stencil · Cull 등)는 각 셰이더에 둔다.
// 넣는 셰이더가 UnityPerMaterial CBUFFER에 _OutlineColor · _OutlineWidth · _OuterColor · _OuterWidth를 선언해야 한다
// (셰이더마다 CBUFFER가 하나여야 SRP Batcher가 묶는다). 안쪽 선 LOD(APC_OUTLINE_INNER_LINE)를 쓰면 _StencilGroup · _InnerLineDistance도.
// 인스턴싱 (2026-12-11): 정점 · 픽셀 모두 인스턴스 ID를 넘긴다. GPU Resident Drawer(BRG)로 그리는 월드 셰이더(APC/MatCapToon)는
//   외곽선 패스마다 multi_compile_instancing + DOTS.hlsl을 넣어야 위치가 맞다 (스킨 메시 APC/Toon은 BRG 대상이 아니라 안 넣음).
// 컷아웃: _WALL_CUTOUT이고 WallCutout.hlsl을 이 파일보다 먼저 넣었으면 픽셀에서 같은 구멍을 뚫는다 — 벽이 뚫렸는데 선만 떠 있지 않게.
// 헐 노멀: uv3(TEXCOORD3)에 부드러운 노멀이 있으면 그걸로 민다 — 각진 모서리에서 선이 벌어지지 않게 (FlatMaterialImport가 소품에 굽는다). 없으면 원래 노멀.
//   uv3 채널이 아예 없는 메시는 0이 아니라 앞 UV가 들어와 걸러지지 않는다 → 그런 메시를 그리는 셰이더는 APC_OUTLINE_NORMAL_WS를 바꾼다 (APC/Toon, 2026-12-30).
#ifndef APC_OUTLINE_INCLUDED
#define APC_OUTLINE_INCLUDED

#include "../CurvedWorld.hlsl"

// 정규화 — 길이가 거의 0 · 너무 크거나 NaN이면 0. SafeNormalize(FLT_MIN 바닥)는 옛 Mali(G71 r20p0)에서 0 벡터에 NaN을 내
// 헐 정점이 화면 끝까지 튀어 거대한 검은 삼각형이 됐다 (2026-12-15 fuffi, Vulkan · GLES 둘 다). 비교는 NaN이면 거짓 → 0.
float3 OutlineDir(float3 v)
{
    float d = dot(v, v);
    return d > 1e-8 && d < 1e8 ? v * rsqrt(d) : float3(0, 0, 0);
}
// uv3 부드러운 노멀이 있으면(길이 ≈ 1) 그것, 아니면 원래 노멀. 비정상 uv3(없는 채널 · 쓰레기 값)는 길이 범위로 거른다
#define APC_OUTLINE_PICK_NORMAL_OS(input) (dot((input).smoothNormalOS, (input).smoothNormalOS) > 0.25 && dot((input).smoothNormalOS, (input).smoothNormalOS) < 4 ? (input).smoothNormalOS : (input).normalOS)

// 월드 위치 손질 (APC/Toon = 지게차 지붕 높이로 누름). 넣는 셰이더가 include 전에 정의하지 않으면 그대로.
#ifndef APC_OUTLINE_WS
#define APC_OUTLINE_WS(p) (p)
#endif

// 헐을 미는 월드 방향. 기본 = uv3 부드러운 노멀, 없으면 원래 노멀. 넣는 셰이더가 include 전에 바꿀 수 있다 (APC/MatCapToon = 피벗 기준 방향 옵션).
// 본 베이킹 (BoneSkin.hlsl을 먼저 넣은 셰이더만)
#ifndef APC_BONE_SKIN
#define APC_BONE_ATTRIBUTES
#define APC_BONE_SKIN(input)
#endif

#ifndef APC_OUTLINE_NORMAL_WS
#define APC_OUTLINE_NORMAL_WS(input) TransformObjectToWorldNormal(APC_OUTLINE_PICK_NORMAL_OS(input), false)
#endif

struct OutlineAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float3 smoothNormalOS : TEXCOORD3;
    APC_BONE_ATTRIBUTES
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct OutlineVaryings
{
    float4 positionCS : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

OutlineVaryings OutlineMaskVert(OutlineAttributes input)
{
    OutlineVaryings output;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    APC_BONE_SKIN(input);
    output.positionCS = CurvedHClip(APC_OUTLINE_WS(TransformObjectToWorld(input.positionOS)));
    return output;
}

#if defined(APC_OUTLINE_INNER_LINE)
// 안쪽 선 LOD (2026-12-10): 카메라가 _InnerLineDistance(m)보다 가까우면 마스크 삼각형을 클립 밖(x = 2w)으로 보내 스텐실을 안 남긴다
// → 헐이 같은 그룹 위(팔 · 머리 경계, 붙은 소품 사이)에도 그려진다. 거리는 렌더러 원점 기준. 관찰(255)은 늘 마스크를 그린다.
OutlineVaryings OutlineInnerLineMaskVert(OutlineAttributes input)
{
    OutlineVaryings output = OutlineMaskVert(input);
    UNITY_SETUP_INSTANCE_ID(input);
    float3 originWS = GetObjectToWorldMatrix()._m03_m13_m23;
    if (_StencilGroup < 128 && distance(originWS, _WorldSpaceCameraPos) < _InnerLineDistance)
        output.positionCS = float4(2, 2, 2, 1);
    return output;
}
#endif

// Width in pixels at 1080p, pushed sideways on screen only so the hull never pokes through the front surface.
OutlineVaryings OutlineHullVertWidth(OutlineAttributes input, float width)
{
    OutlineVaryings output;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    APC_BONE_SKIN(input);
    float3 positionVS = TransformWorldToView(CurvedBend(APC_OUTLINE_WS(TransformObjectToWorld(input.positionOS))));
    float3 normalVS = TransformWorldToViewDir(APC_OUTLINE_NORMAL_WS(input), false);
    normalVS.z = 0;
    float clipW = mul(UNITY_MATRIX_P, float4(positionVS, 1)).w;
    positionVS.xy += OutlineDir(normalVS).xy * width / 540.0 * clipW / abs(UNITY_MATRIX_P[1][1]);
    output.positionCS = TransformWViewToHClip(positionVS);
    return output;
}

OutlineVaryings OutlineHullVert(OutlineAttributes input) { return OutlineHullVertWidth(input, _OutlineWidth); }
OutlineVaryings OutlineOuterVert(OutlineAttributes input) { return OutlineHullVertWidth(input, _OutlineWidth + _OuterWidth); }

void OutlineCutout(OutlineVaryings input)
{
#if defined(_WALL_CUTOUT) && defined(APC_WALL_CUTOUT_INCLUDED)
    UNITY_SETUP_INSTANCE_ID(input); // WallCutoutClip이 픽셀에서 UNITY_MATRIX_M · unity_RenderingLayer를 읽는다
    WallCutoutClipMode(input.positionCS, true); // 헐 = 뒷면: 앞면 구멍 사이로 검게 안 보이게
#endif
}

half4 OutlineFrag(OutlineVaryings input) : SV_Target
{
    OutlineCutout(input);
    return half4(_OutlineColor.rgb, 1);
}

half4 OutlineOuterFrag(OutlineVaryings input) : SV_Target
{
    OutlineCutout(input);
    return half4(_OuterColor.rgb, 1);
}

#endif
