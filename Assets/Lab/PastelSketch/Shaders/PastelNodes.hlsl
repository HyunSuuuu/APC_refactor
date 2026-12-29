// 파스텔 손그림 셰이더 그래프(APC/Pastel/*)의 Custom Function 노드 모음. 노드 하나 = 함수 하나.
// 색은 PastelBase가 제곱근 공간(대략 감마)으로 바꾸고 PastelFinish가 되돌린다 — 그 사이 노드는 모두 제곱근 공간 색을 주고받는다.
// 팔레트 · 그림자 · 선 색은 곱하지 않는다: HueToward가 색상만 목표 쪽으로 돌리고 밝기는 숫자 하나로만 바꾼다 → 어두운 곳이 검고 탁해지지 않는다.
// Sketch = T_PastelSketch 한 장: R 종이 결 · G 색연필 빗금 · B 구름 · A 반짝이 별
#ifndef APC_PASTEL_NODES_INCLUDED
#define APC_PASTEL_NODES_INCLUDED

float4 _APC_ShadeDir; // 빛 쪽 방향(월드). 게임에서는 CameraRig가 넣고, 없으면 아래 기본 방향

float3 PastelLight() { return any(_APC_ShadeDir.xyz) ? _APC_ShadeDir.xyz : float3(0.319, 0.767, -0.557); }

half PastelMean(half3 c) { return (c.r + c.g + c.b) * 0.33333h; }

// 색상을 target 쪽으로 amount(0 ~ 1)만큼 돌린다. 채도 · 밝기는 그대로. minChroma = 흰색 · 회색에 입힐 최소 색기 — 색기가 이보다 옅으면 거의 target 색상이 된다(흰 벽 그늘이 누렇게 뜨지 않게)
half3 HueChroma(half3 chroma, half size, half3 target, half amount, half minChroma)
{
    half3 goal = target - PastelMean(target);
    goal *= rsqrt(max(dot(goal, goal), 1e-3h));
    half3 dir = lerp(chroma * rcp(max(size, minChroma * 2.5h + 1e-3h)), goal, amount);
    return dir * (rsqrt(max(dot(dir, dir), 1e-3h)) * max(size, minChroma));
}

half3 HueToward(half3 c, half3 target, half amount, half minChroma)
{
    half m = PastelMean(c);
    half3 chroma = c - m;
    return m + HueChroma(chroma, length(chroma), target, amount, minChroma);
}

// ── 공통 ──────────────────────────────────────────────

// 종이 · 빗금 자리. 물체 원점 기준 월드 m라 배율이 달라도 굵기가 같다. Boil = 1초에 5번 살짝 어긋나는 손그림 떨림(m)
float2 PastelPlane(float3 p, float3 n, float scale, float boil)
{
    float3 a = abs(n);
    float2 plane = a.y > 0.6 ? p.xz : a.x > a.z ? p.zy : p.xy;
    float frame = floor(_TimeParameters.x * 5);
    return (plane + frac(frame * float2(0.618, 0.381)) * boil) / max(scale, 0.01);
}

void PastelSketchUV_float(float3 PositionWS, float3 NormalWS, float Scale, float Boil, out float2 UV)
{
    UV = PastelPlane(PositionWS - UNITY_MATRIX_M._m03_m13_m23, NormalWS, Scale, Boil);
}

// 도는 물체(캐릭터)용: 물체 좌표를 받는다
void PastelSketchUVObject_float(float3 PositionOS, float3 NormalOS, float Scale, float Boil, out float2 UV)
{
    UV = PastelPlane(PositionOS, NormalOS, Scale, Boil);
}

// 팔레트: Tint는 색상 · 채도로만 섞고, Palette 쪽으로 Hue Shift. Lift = 밝게(파스텔), Chroma = 채도 배율
void PastelBase_float(float3 Base, float4 Tint, float4 Palette, float Shift, float Lift, float Chroma, out float3 Out)
{
    half3 c = sqrt(saturate(Base)), t = sqrt(saturate(Tint.rgb));
    half m = PastelMean(c), tm = PastelMean(t);
    half3 a = c - m, b = t - tm, d = a + b;
    half size = sqrt(max(dot(a, a), dot(b, b)));
    d *= rsqrt(max(dot(d, d), 1e-4h)) * size;
    Out = lerp(m * tm, 1, Lift) + HueChroma(d, size, Palette.rgb, Shift, Shift * 0.10) * Chroma;
}

// 그림자: 명암 · AO · 바닥 그늘 · 드리운 그림자(CastShadow)를 하나로 모아 색상을 ShadowColor 쪽으로 돌린다. 밝은 면은 LitColor 쪽으로.
void PastelShade_float(float3 Color, float3 NormalWS, float3 PositionWS, float AO, float4 Sketch, float4 LitColor, float4 ShadowColor,
    float ShadowHue, float ShadowValue, float2 Ramp, float Hatch, float Paper, float GroundHeight, float CastShadow, out float3 Out)
{
    float3 n = normalize(NormalWS);
    half stroke = (half)Sketch.g - 0.5h;
    half lit = smoothstep(Ramp.x, Ramp.y, dot(n, PastelLight()) * 0.5 + 0.5 + stroke * Hatch * 0.25); // 경계가 색연필처럼 거칠다
    half ground = saturate(1 - PositionWS.y / max(GroundHeight, 0.01)) * (1 - saturate(n.y));
    half shadow = 1 - lit * lerp(1, saturate(AO), 0.85h) * (1 - ground * ground * 0.6h) * (1 - saturate(CastShadow + CastShadow * stroke * Hatch));
    half value = lerp(1.03h, ShadowValue, shadow) - (0.5h - stroke) * shadow * Hatch * 0.22h + ((half)Sketch.r - 0.5h) * Paper;
    Out = HueToward(Color * value, lerp(LitColor.rgb, ShadowColor.rgb, shadow), lerp(0.10h, ShadowHue, shadow), shadow * 0.11h);
}

// 색연필 선: uv2에 구운 모서리(CreaseEdges)에 군데군데 끊긴 선. 데이터가 없는 메시는 선이 없다
void PastelLine_float(float3 Color, float4 Edge, float4 Sketch, float4 LineColor, float Width, out float3 Out)
{
    float3 e = Edge.y > 1.5 ? 0 : Edge.xyz; // uv2가 없으면 uv1(2 이상)이 넘어온다 (CreaseLine.hlsl과 같게)
    float d = 1 - max(e.x, max(e.y, e.z));
    float px = max(fwidth(d), 1e-6);
    float w = min(Width * _ScreenParams.y / 1080 * px, 0.05);
    half l = saturate((w - d) / px + 0.5) * saturate(w / px);
    l *= smoothstep(0.32, 0.50, Sketch.r) * lerp(0.6h, 1.0h, (half)Sketch.g) * (half)LineColor.a;
    Out = HueToward(Color * (1 - 0.40h * l), LineColor.rgb, 0.6h * l, 0.14h * l);
}

void PastelFinish_float(float3 Color, out float3 Out)
{
    half3 c = max(0, Color);
    c /= max(1, max(c.r, max(c.g, c.b))); // 채널마다 자르면 색상이 틀어져 통째로 나눈다
    Out = c * c;
}

// ── 물체별 ────────────────────────────────────────────

// 풀 · 꽃 · 나무(정점): 잔바람 + 가끔 지나가는 센 바람. 뿌리(물체 원점 높이)는 안 움직인다
void PastelSway_float(float3 PositionOS, float Amount, float Speed, out float3 Out)
{
    float3 p = TransformObjectToWorld(PositionOS);
    float t = _TimeParameters.x * Speed;
    float height = max(p.y - UNITY_MATRIX_M._m13, 0);
    float gust = saturate(sin(t * 0.45 - dot(p.xz, float2(0.06, 0.04))) * 2 - 1); // 밭 위로 물결처럼 지나간다
    float bend = sin(t * 1.7 + dot(p.xz, float2(0.5, 0.3))) * (0.35 + gust) + gust * 0.8;
    p.xz += float2(0.8, 0.45) * bend * Amount * height;
    Out = TransformWorldToObject(p);
}

// 풀 · 꽃 · 나무: 위로 갈수록 햇빛 색, 크레용 결
void PastelLeaf_float(float3 Color, float3 PositionWS, float4 Sketch, float4 TipColor, float Height, out float3 Out)
{
    half h = saturate(PositionWS.y / max(Height, 0.01));
    Out = HueToward(Color, TipColor.rgb, h * 0.35h, 0) * (1 - (1 - (half)Sketch.g) * 0.12h) + h * 0.05h;
}

// 바닥: 흘러가는 구름 그늘 자리(uv). 텍스처 B를 읽어 PastelCloudShadow로
void PastelCloudUV_float(float3 PositionWS, float Size, float Speed, out float2 UV)
{
    UV = PositionWS.xz / max(Size, 1) + _TimeParameters.x * Speed * float2(0.010, 0.006);
}

void PastelCloudShadow_float(float Cloud, float Strength, float CastShadow, out float Shadow)
{
    Shadow = max(CastShadow, smoothstep(0.52, 0.66, Cloud) * Strength);
}

// 퍼즐 바닥(전체 맵): APC/ToyTone의 퍼즐과 같은 규칙 — 1 = 퍼즐 하나, 경계 = 6m + 8m × n (PuzzleFloorBuilder와 같게). 멀리용 판은 조각 모양을 _PieceMap에서 읽는다
void PastelPuzzleUV_float(float3 PositionWS, float Size, out float2 UV)
{
    UV = (PositionWS.xz + 18) / max(Size, 0.01) * 0.5;
}

// 한 벌(2 × 2)의 slot번째 조각 가운데 가장 가까운 것의 색 — 돌기가 옆 칸으로 나가도 같은 조각은 같은 색
half3 PastelPiece(float2 uv, float2 slot, half3 a, half3 b, half3 c)
{
    float2 cell = slot + 2 * round((uv - slot - 0.5) * 0.5);
    float pick = frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453) * 3;
    return pick < 1 ? a : pick < 2 ? b : c;
}

// Piece = 정점 색: RGBA 중 하나만 1 = 몇 번째 조각, 그 사이 값 = 홈, 모두 0 = 멀리용 판(FarPiece를 쓴다)
void PastelPuzzle_float(float3 PositionWS, float3 NormalWS, float4 Piece, float4 FarPiece, float4 ColorA, float4 ColorB, float4 ColorC, float Size, out float3 Out, out float3 Normal)
{
    float2 uv = (PositionWS.xz + 18) / max(Size, 0.01);
    float filled = dot(Piece, 1);
    float px = max(length(ddx(PositionWS.xz)), length(ddy(PositionWS.xz)));
    float show = filled > 0.01 && filled < 0.9 ? saturate(2 - px / (0.01 * max(Size, 0.01))) : 0; // 홈이 한 픽셀보다 가늘어지면 서서히 지운다
    float4 piece = filled > 0.01 ? Piece / filled : FarPiece;
    half3 c = piece.r * PastelPiece(uv, float2(0, 0), ColorA.rgb, ColorB.rgb, ColorC.rgb) + piece.g * PastelPiece(uv, float2(1, 0), ColorA.rgb, ColorB.rgb, ColorC.rgb)
            + piece.b * PastelPiece(uv, float2(0, 1), ColorA.rgb, ColorB.rgb, ColorC.rgb) + piece.a * PastelPiece(uv, float2(1, 1), ColorA.rgb, ColorB.rgb, ColorC.rgb);
    Out = c * (1 - 0.45 * show * (1 - filled));
    Normal = normalize(lerp(float3(0, 1, 0), NormalWS, filled > 0.01 && filled < 0.9 ? show : 1));
}

// 나무: 흰색 · 회색 칸은 나무 색으로, 진한 칸은 칠한 나무로 남기고 나뭇결을 색연필로 긋는다
void PastelWood_float(float3 Color, float2 UV, float4 Sketch, float4 WoodColor, float Strength, out float3 Out)
{
    half3 c = Color;
    half plain = 1 - smoothstep(0.10, 0.28, length(c - PastelMean(c)));
    c = HueToward(c * (1 - plain * 0.12h), WoodColor.rgb, plain * 0.9h, plain * 0.30h);
    float ring = UV.x * 5 + Sketch.b * 2.4;
    half grain = smoothstep(0.62, 0.95, abs(frac(ring) - 0.5) * 2) * smoothstep(0.25, 0.55, Sketch.r) * saturate(1.5 - 3 * fwidth(ring));
    Out = HueToward(c * (1 - grain * 0.18h * Strength), WoodColor.rgb, grain * 0.4h * Strength, 0);
}

// 종이 상자: 옆면 세로 골 + 크라프트지 얼룩
void PastelCardboard_float(float3 Color, float3 NormalWS, float2 UV, float4 Sketch, float4 KraftColor, float Strength, out float3 Out)
{
    float q = UV.x * 9;
    half flute = abs(NormalWS.y) > 0.6 ? 0 : (0.5 + 0.5 * cos(q * 6.2832)) * saturate(1.5 - 3 * fwidth(q));
    half stain = (half)Sketch.b - 0.5h;
    Out = HueToward(Color * (1 - (flute * 0.07h + stain * 0.10h) * Strength), KraftColor.rgb, 0.18h * Strength, 0.05h);
}

// 플라스틱 · 차체: 손으로 찍은 듯한 흰 하이라이트 + 가끔 훑고 지나가는 빛줄기
void PastelGloss_float(float3 Color, float3 NormalWS, float3 PositionWS, float4 Sketch, float Gloss, float Sweep, float SweepSpeed, out float3 Out)
{
    float s = dot(normalize(NormalWS), normalize(PastelLight() + UNITY_MATRIX_V[2].xyz)); // 직교 카메라라 보는 방향이 어디서나 같다
    half spot = smoothstep(0.955, 0.975, s + (Sketch.g - 0.5) * 0.03) * 0.75h + smoothstep(0.70, 1.0, s) * 0.22h;
    float f = frac(dot(PositionWS, float3(0.055, 0.09, 0.03)) - _TimeParameters.x * SweepSpeed);
    half band = smoothstep(0.0, 0.02, f) * (1 - smoothstep(0.05, 0.07, f)) + smoothstep(0.085, 0.09, f) * (1 - smoothstep(0.10, 0.105, f));
    Out = lerp(Color, 1, saturate(spot * Gloss + band * Sweep));
}

// 성 · 랜드마크: 위로 갈수록 하늘빛 + 별이 가끔 반짝
void PastelSparkle_float(float3 Color, float3 PositionWS, float2 UV, float4 Sketch, float4 SkyColor, float Height, float Sparkle, out float3 Out)
{
    half h = saturate(PositionWS.y / max(Height, 0.01));
    float2 cell = floor(UV * 2); // 텍스처 한 장에 별 2 × 2개
    float phase = frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453);
    half twinkle = saturate(sin(_TimeParameters.x * 1.6 + phase * 6.2832) * 4 - 3);
    half3 c = HueToward(Color, SkyColor.rgb, h * 0.28h, h * 0.05h) + h * 0.04h;
    Out = lerp(c, 1, saturate(Sketch.a * twinkle * Sparkle));
}

// 캐릭터: 가장자리에 볼터치 같은 빛
void PastelBlush_float(float3 Color, float3 NormalWS, float4 BlushColor, float Strength, out float3 Out)
{
    half rim = smoothstep(0.50, 0.90, 1 - saturate(dot(normalize(NormalWS), UNITY_MATRIX_V[2].xyz))) * Strength;
    Out = HueToward(Color, BlushColor.rgb, rim * 0.5h, rim * 0.12h) + rim * 0.08h;
}

#endif
