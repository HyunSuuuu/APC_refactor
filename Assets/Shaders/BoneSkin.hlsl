// 본 베이킹 정점 계산 (2026-12-29). 굽는 쪽 = Editor/BoneSkinBaker.cs, 값을 넘기는 쪽 = Visuals/BoneSkin.cs. 쓰는 셰이더: UnityPerMaterial에 float4 _BoneTex_TexelSize,
// 정점을 그리는 모든 패스에 `multi_compile_local_vertex _ _BONE_SKIN` + `multi_compile_instancing`.
// 텍스처 가로 = 뼈 × 3(3 × 4 행렬의 줄), 세로 = 프레임 (클립 끝에 첫 프레임이 한 번 더 있어 세로 보간으로 프레임 사이가 이어진다).
#ifndef APC_BONE_SKIN_INCLUDED
#define APC_BONE_SKIN_INCLUDED

#if defined(_BONE_SKIN)
#define BONE_FPS 30.0
#define BONE_FADE 0.12 // CharacterAnimator.crossFade와 같게

#define APC_BONE_ATTRIBUTES float4 boneIndex : TEXCOORD4; float4 boneWeight : TEXCOORD5;
#define APC_BONE_SKIN(input) BoneSkin(input.positionOS, input.normalOS, input.boneIndex, input.boneWeight)

TEXTURE2D(_BoneTex);
SAMPLER(sampler_BoneTex);

// (지금 클립, 시작 시각, 앞 클립, 시작 시각). 클립 = 첫 줄 × 256 + 프레임 수 + 시작 지점(0 ~ 1)
UNITY_INSTANCING_BUFFER_START(BoneSkinProps)
    UNITY_DEFINE_INSTANCED_PROP(float4, _BonePlay)
UNITY_INSTANCING_BUFFER_END(BoneSkinProps)

float BoneRow(float clip, float started)
{
    float row = floor(clip / 256.0);
    float frames = floor(clip - row * 256.0);
    return (row + fmod(max(_Time.y - started, 0.0) * BONE_FPS + frac(clip) * frames, frames) + 0.5) * _BoneTex_TexelSize.y;
}

float3x4 BoneAt(float bone, float v)
{
    float u = bone * 3.0 + 0.5;
    return float3x4(
        SAMPLE_TEXTURE2D_LOD(_BoneTex, sampler_BoneTex, float2(u * _BoneTex_TexelSize.x, v), 0),
        SAMPLE_TEXTURE2D_LOD(_BoneTex, sampler_BoneTex, float2((u + 1.0) * _BoneTex_TexelSize.x, v), 0),
        SAMPLE_TEXTURE2D_LOD(_BoneTex, sampler_BoneTex, float2((u + 2.0) * _BoneTex_TexelSize.x, v), 0));
}

float3x4 BonePose(float4 index, float4 weight, float v)
{
    float3x4 m = BoneAt(index.x, v) * weight.x;
    if (weight.y > 0.0) m += BoneAt(index.y, v) * weight.y;
    if (weight.z > 0.0) m += BoneAt(index.z, v) * weight.z;
    if (weight.w > 0.0) m += BoneAt(index.w, v) * weight.w;
    return m;
}

// 부르기 전에 UNITY_SETUP_INSTANCE_ID
void BoneSkin(inout float3 positionOS, inout float3 normalOS, float4 index, float4 weight)
{
    float4 play = UNITY_ACCESS_INSTANCED_PROP(BoneSkinProps, _BonePlay);
    float3x4 m = BonePose(index, weight, BoneRow(play.x, play.y));
    float fade = saturate((_Time.y - play.y) / BONE_FADE);
    if (fade < 1.0) m = lerp(BonePose(index, weight, BoneRow(play.z, play.w)), m, fade);
    positionOS = mul(m, float4(positionOS, 1.0));
    normalOS = mul((float3x3)m, normalOS);
}
#else
#define APC_BONE_ATTRIBUTES
#define APC_BONE_SKIN(input)
#endif

#endif
