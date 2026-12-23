// 내부 구분선 (2026-12-18): 면이 꺾이는 모서리에 제 색보다 어두운 가는 선. 추가 패스 없이 본 패스에서 그린다 (APC/MatCapToon · 셰이더 그래프 APC/Matte 공용).
// uv2 = 삼각형의 세 변마다 1 - (그 변까지 거리, 메시 단위). 선이 없는 변 · uv2가 없는 메시는 0 → 거리 1이라 선이 안 생긴다. 굽기는 Scripts/Visuals/CreaseEdges.cs.
#ifndef APC_CREASE_LINE_INCLUDED
#define APC_CREASE_LINE_INCLUDED

#define APC_CREASE_MAX 0.04 // 선 한쪽의 최대 폭(메시 단위) — 멀어지면 선이 물체를 덮지 않고 옅어진다
#define APC_CREASE_BREAK_SCALE 3.0  // 끊김 간격 (1m에 몇 번, 클수록 자주) `임시`
#define APC_CREASE_BREAK_AMOUNT 0.37 // 끊김 정도 (0 = 안 끊김, 0.5 = 절반) `임시`

// width = 모서리 한쪽 폭 (세로 1080 기준 픽셀)
float3 ApplyCreaseLine(float3 color, float3 edge, float3 lineColor, float width)
{
    float3 d = 1.0 - edge;
    float3 pixel = max(fwidth(d), 1e-6);
    float3 w = min(width * _ScreenParams.y / 1080.0 * pixel, APC_CREASE_MAX);
    float3 l = saturate((w - d) / pixel + 0.5) * saturate(w / pixel);
    return color * lerp(1.0, lineColor, max(l.x, max(l.y, l.z)));
}

float CreaseHash(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float CreaseNoise(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float4 a = float4(CreaseHash(i), CreaseHash(i + float3(1, 0, 0)), CreaseHash(i + float3(0, 1, 0)), CreaseHash(i + float3(1, 1, 0)));
    float4 b = float4(CreaseHash(i + float3(0, 0, 1)), CreaseHash(i + float3(1, 0, 1)), CreaseHash(i + float3(0, 1, 1)), CreaseHash(i + float3(1, 1, 1)));
    float4 z = lerp(a, b, f.z);
    float2 y = float2(lerp(z.x, z.y, f.x), lerp(z.z, z.w, f.x));
    return lerp(y.x, y.y, f.y);
}

// 손그림 선: 군데군데 끊기고 필압이 다르다. 물체 좌표(크기는 월드 m) 노이즈라 물체가 움직이거나 돌아도 끊긴 자리가 그대로다.
float CreaseStroke(float3 positionOS)
{
    float4x4 m = UNITY_MATRIX_M;
    float3 p = positionOS * float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22)) * APC_CREASE_BREAK_SCALE;
    float gap = smoothstep(APC_CREASE_BREAK_AMOUNT - 0.04, APC_CREASE_BREAK_AMOUNT + 0.06, CreaseNoise(p));
    return gap * lerp(0.6, 1.0, CreaseNoise(p * 2.7 + 17.0));
}

void CreaseLine_float(float3 Color, float4 Edge, float3 LineColor, float Width, float3 PositionOS, out float3 Out)
{
#if defined(SHADERGRAPH_PREVIEW)
    Out = Color;
#else
    float stroke = 0.0;
    if (Edge.y > 1.5) Edge = 0; // 구운 값은 약 1 이하(모서리 끝 픽셀은 보간으로 조금 넘는다) — 2 이상이면 uv2가 없어 uv1(벽 그라데이션)이 넘어온 메시다
    if (any(Edge.xyz > 1.0 - APC_CREASE_MAX * 2.0)) stroke = CreaseStroke(PositionOS); // 선 근처에서만 노이즈를 계산한다
    LineColor = lerp(1.0, LineColor, stroke);
    Out = ApplyCreaseLine(Color, Edge.xyz, LineColor, Width);
#endif
}

#endif
