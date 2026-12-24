// APC/SoftTone의 장난감 표면 (2026-12-24, 키워드 _TOY_SURFACE). 텍스처 없이 팔레트 색 위에 결 · 광택을 얹는다.
// 종류 _SurfaceKind: 0 매끈한 나무 · 1 플라스틱(레고) · 2 스펀지(퍼즐 바닥과 같은 엮은 무늬) · 3 골판지. 재질 값이라 변형이 늘지 않는다.
// 자리 = 물체 원점 기준 미터(가로는 물체 x축). 물체가 움직이거나 돌아도 무늬가 붙어 있고 배율이 달라도 결 굵기가 같다.
#ifndef APC_SOFT_SURFACE_INCLUDED
#define APC_SOFT_SURFACE_INCLUDED

#include "../Toy/ToySurface.hlsl"

// 월드 벡터 → (물체 x축, 위, 나머지 가로축)
float3 SurfaceSpace(float3 v)
{
    float2 side = TransformObjectToWorldDir(float3(1, 0, 0)).xz;
    side = dot(side, side) > 0.01 ? normalize(side) : float2(1, 0); // x축이 위를 보게 누운 물체
    return float3(dot(v.xz, side), v.y, dot(v.xz, float2(-side.y, side.x)));
}

// 면 위의 자리: x = 결을 가로지르는 쪽, y = 결 방향 (윗면은 물체 x축, 옆면은 세로). 윗면은 높이마다 무늬를 밀어 선반 판끼리 결이 다르다
float2 SurfacePlane(float3 p, float3 n)
{
    float3 a = abs(n);
    return a.y > 0.6 ? p.zx + p.y * 3.7 : a.x > a.z ? p.zy : p.xy;
}

half3 WoodSurface(half3 color, float2 p, float scale, half strength, half3 light, half3 dark)
{
    // 흰색 · 회색 부분은 나무 색으로, 진한 색(색깔 구분용 모서리)은 칠한 나무로 남긴다
    half top = Max3(color.r, color.g, color.b);
    half vivid = (top - min(color.r, min(color.g, color.b))) / max(top, 0.001);
    half3 wood = lerp(dark, light, saturate(sqrt(top)));
    color = lerp(wood, color, smoothstep(0.48, 0.68, vivid));

    float2 q = p / scale;
    float ring = q.x + (ToyNoise(q * float2(0.8, 0.22)) - 0.5) * 2.6;
    float px = max(fwidth(q.x), fwidth(q.y));
    half band = 0.5 + 0.5 * cos(ring * 6.2832);
    half fine = ToyNoise(float2(ring * 9, q.y * 0.7)) - 0.5;
    half grain = band * band * 0.20 * saturate(1.5 - 1.5 * px) + fine * 0.08 * saturate(1.5 - 9 * px); // 멀면 지글거리지 않게 사라진다
    return color * lerp(1, half3(1, 0.93, 0.84), saturate(grain * 4)) * (1 - grain * strength);
}

half3 CardboardSurface(half3 color, float2 p, float3 n, float scale, half strength, half3 kraft)
{
    // 주황 · 노랑만 골판지 색으로 누른다 (빨강 · 파랑 상자는 그대로)
    half orange = smoothstep(0.08, 0.30, (min(color.r, color.g) - color.b) / max(color.r, 0.001));
    color = lerp(color, kraft * sqrt(max(Luminance(color), 0.001)) * 1.45, orange * 0.60 * strength);
    float2 q = p / scale;
    float px = max(fwidth(q.x), fwidth(q.y));
    half flute = abs(n.y) > 0.6 ? 0 : (0.5 + 0.5 * cos(q.x * 6.2832)) * saturate(1.5 - 3 * px); // 옆면의 세로 골
    half fiber = (ToyNoise(q * float2(1.1, 3.7)) - 0.5) * saturate(1.5 - 1.5 * px);
    half stain = ToyNoise(p * 1.7) - 0.5;
    return color * (1 - (flute * 0.10 + fiber * 0.05 + stain * 0.10) * strength);
}

half3 SurfaceColor(half3 color, float3 p, float3 n, float kind, float scale, half strength, half3 light, half3 dark)
{
    float2 plane = SurfacePlane(p, n);
    if (kind < 0.5) color = WoodSurface(color, plane, scale, strength, light, dark);
    else if (kind > 2.5) color = CardboardSurface(color, plane, n, scale, strength, light);
    else if (kind > 1.5) color = ToySponge(color, color, plane, strength);
    return color; // 플라스틱은 무늬 없이 광택만
}

// 광택 (0 ~ 1): 넓고 옅은 빛 + 또렷한 점. 평평한 면은 노멀을 살짝 휘어 매끈하게 칠한 면처럼 빛이 흐른다
half SurfaceGloss(float3 normalWS, float3 toLight, float3 p, float3 n)
{
    float2 q = SurfacePlane(p, n) * 0.9;
    float3 bent = normalWS;
    bent.xz += (float2(ToyNoise(q), ToyNoise(q + 17.3)) - 0.5) * 0.35;
    float3 view = UNITY_MATRIX_V[2].xyz; // 직교 카메라라 어디서나 같다
    half shine = saturate(dot(normalize(bent), normalize(view + toLight)));
    return smoothstep(0.74, 1.0, shine) * 0.28 + smoothstep(0.972, 0.986, shine) * 0.72;
}

#endif
