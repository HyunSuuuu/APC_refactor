// 셰이더 그래프 APC/APCFur의 Custom Function용. 노멀 방향으로 선 털. APCClay의 잔털 결 · APCPlush의 솜털도 같은 가닥을 쓴다.
#ifndef APC_PROP_FUR_INCLUDED
#define APC_PROP_FUR_INCLUDED
#include "PropCommon.hlsl"

#if !defined(SHADERGRAPH_PREVIEW)
#define FUR_STEPS 8 // 가닥이 지나는 칸을 찾는 횟수의 최대. 길이가 굵기의 6배를 넘으면 가닥이 빠지기 시작한다

// 픽셀을 덮는 맨 위 털 가닥. 가닥은 노멀 쪽으로 서고 Droop만큼 아래로 눕는 원뿔이라, 픽셀을 덮을 수 있는 칸을 훑으며 원뿔과 만나는 높이를 풀어 가장 높은 것을 쓴다 (셸 털을 한 번에 그리는 셈).
// 반환 x = 가닥에서의 높이(0 뿌리 ~ 1 끝), y = 가닥마다 다른 값(0 ~ 1). shift = 픽셀에서 뿌리까지(m, 화면 평면). fringe = 윤곽을 털 모양으로 깎는 폭(털 길이 배율, 0 = 안 깎음)
float2 FurStrand(float3 positionWS, float3 n, float length_, float width, float droop, float fringe, out float2 shift)
{
    float3 p = positionWS - TransformObjectToWorld(float3(0, 0, 0));
    float2 q = float2(dot(p, UNITY_MATRIX_V[0].xyz), dot(p, UNITY_MATRIX_V[1].xyz));
    float3 lie = n + droop * (float3(0, -1, 0) + n * n.y);
    float2 s = float2(dot(lie, UNITY_MATRIX_V[0].xyz), dot(lie, UNITY_MATRIX_V[1].xyz)) * length_;

    // 윤곽까지 거리(m): 둥근 면은 (노멀 · 시선)²이 윤곽에서 거리에 비례한다. 평평한 면은 변화가 없어 깎이지 않는다
    float pixel = max(length(ddx(q)), 1e-5), low = 0;
    if (fringe > 0)
    {
        float facing = saturate(dot(n, PROP_VIEW)), f = facing * facing;
        float slope = max(length(float2(ddx(f), ddy(f))) / pixel, 1e-3);
        float band = min(length_ * fringe, 0.5 * sqrt(1 - f) / slope); // 눈 · 코처럼 작은 부분은 반지름의 1/4까지만
        float flat = abs(dot(normalize(cross(ddy(positionWS), ddx(positionWS))), PROP_VIEW)); // 실제 면이 이쪽을 보면 윤곽이 아니다
        low = (1 - saturate(f / slope / max(band, 1e-4))) * saturate(2 - 4 * (flat - facing));
    }

    float2 hit = 0, lean = s / width;
    float best = -1, a = max(dot(lean, lean), 1e-3), steps = min(ceil(sqrt(a) * 1.3) + 1, FUR_STEPS); // 짧게 보이는 곳은 적게
    UNITY_LOOP for (int k = 0; k < (int)steps; k++)
    {
        float h = (k + 0.5) / steps;
        float2 r = q / width - lean * h;
        float row = frac(floor(r.y) * 0.5); // 한 줄 걸러 반 칸
        float2 cell = floor(float2(r.x + row, r.y));
        float2 rnd = frac(sin(dot(cell, float2(127.1, 311.7))) * float2(43758.5453, 22578.1459));
        float tall = lerp(0.6, 1, rnd.x);
        float2 d = r + lean * h - (cell + 0.5 + (rnd.yx - 0.5) * 0.4 - float2(row, 0)); // 뿌리에서 픽셀까지 (칸)
        // |d - lean × h|² = 0.42 × (1 - h ÷ tall)의 큰 근 = 가닥이 이 픽셀을 덮는 가장 높은 곳
        float b = 0.21 / tall - dot(d, lean), root = b * b - a * (dot(d, d) - 0.42);
        h = root > 0 ? (sqrt(root) - b) / a : -1;
        if (h > max(best, low) && h < tall)
        {
            best = h;
            hit = float2(h / tall, rnd.y);
        }
    }
    clip(best >= 0 || low <= 0 ? 1 : -1);
    shift = -s * max(best, 0);
    return lerp(float2(0.4, 0.5), hit, saturate(2 - 2 * pixel / width)); // 가닥이 픽셀보다 가늘어지면 매끈하게
}
#endif

// 무늬를 털 뿌리에서 읽어 무늬 경계가 가닥 모양으로 갈라지게 한다. Strand = 다음 단계(PropFur)로 넘기는 가닥.
// Alpha는 늘 1: 그래프의 Alpha에 꽂아 두어야 깊이 · 노멀 패스도 이 함수를 불러 같은 모양으로 깎인다 (안 그러면 외곽선 · SSAO가 깎기 전 윤곽에 남는다)
void PropFurRoot_float(float2 UV, float3 PositionWS, float3 NormalWS, float Length, float Width, float Droop, float Fringe, float Bleed, out float2 RootUV, out float2 Strand, out float Alpha)
{
    RootUV = UV;
    Strand = float2(0.4, 0.5);
    Alpha = 1;
#if !defined(SHADERGRAPH_PREVIEW)
#if defined(SHADERPASS_SHADOWCASTER) && SHADERPASS == SHADERPASS_SHADOWCASTER
    Fringe = 0; // 그림자는 빛에서 본 윤곽이라 깎지 않는다
#endif
    float2 shift;
    float3 n = normalize(NormalWS);
    Strand = FurStrand(PositionWS, n, max(Length, 0.001), max(Width, 0.001), Droop, Fringe, shift);
    // 화면 평면 이동(m) → 픽셀 → UV
    float2 px = float2(ddx(dot(PositionWS, UNITY_MATRIX_V[0].xyz)), ddy(dot(PositionWS, UNITY_MATRIX_V[1].xyz)));
    px = abs(px) > 1e-6 ? shift / px : 0;
    RootUV += (ddx(UV) * px.x + ddy(UV) * px.y) * Bleed * saturate(dot(n, PROP_VIEW));
#endif
}

// 뿌리는 어둡고 끝은 밝은 털 + 빛이 비쳐 환한 가장자리
void PropFur_float(float3 Color, float2 Strand, float3 NormalWS, float3 TipColor, float Strength, out float3 Out)
{
    Out = Color;
#if !defined(SHADERGRAPH_PREVIEW)
    float edge = 1 - saturate(dot(normalize(NormalWS), PROP_VIEW));
    float top = Max3(Color.r, Color.g, Color.b);
    float3 tip = lerp(Color / max(top, 0.001), TipColor, 0.4) * lerp(top, 1, 0.5); // 제 색을 띤 밝은 털끝
    float tone = (Strand.x - 0.4) * 0.45 + (Strand.y - 0.5) * 0.14;
    Out = Color * (1 + tone * Strength);
    Out = lerp(Out, tip, saturate(Strand.x * Strand.x * 0.35 + edge * edge * 0.4) * Strength * top); // 검은 눈 · 코는 그대로
#endif
}

// 잔털 결 (APCClay): 0 = 매끈
void PropGrain_float(float3 Color, float3 PositionWS, float3 NormalWS, float Length, float Width, float Strength, out float3 Out)
{
    Out = Color;
#if !defined(SHADERGRAPH_PREVIEW)
    UNITY_BRANCH if (Strength > 0)
    {
        float2 shift;
        float2 strand = FurStrand(PositionWS, normalize(NormalWS), max(Length, 0.001), max(Width, 0.001), 0.6, 0, shift);
        Out = Color * (1 + ((strand.x - 0.4) + (strand.y - 0.5) * 0.3) * Strength);
    }
#endif
}

#endif
