// APC/ToyTone용 월드 좌표 장난감 무늬 (전체 맵, 2026-12-22). 텍스처 없이 색에 곱한다. 퍼즐 매트 · 원목은 사용자가 준 사진을 따랐다.
// 무늬 종류는 재질 값 _ToyKind: 0 스펀지(퍼즐 매트) · 1 나무 · 2 레고 · 3 클레이. 키워드로 나누지 않아 변형이 늘지 않는다.
#ifndef APC_TOY_SURFACE_INCLUDED
#define APC_TOY_SURFACE_INCLUDED

float ToyHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

// 부드러운 덩어리 무늬 (0 ~ 1)
float ToyNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(ToyHash(i), ToyHash(i + float2(1, 0)), f.x), lerp(ToyHash(i + float2(0, 1)), ToyHash(i + 1), f.x), f.y);
}

// 경계까지 거리 d(m), 픽셀 폭 px(m)로 홈: d는 톱니에서 끊겨 fwidth(d)로 재면 가짜 줄이 생긴다. 안쪽은 어둡고 바로 옆은 살짝 밝다(눌린 모서리). 멀어지면 픽셀 폭만큼 넓혀 지글거리지 않게
float ToyGroove(float d, float px, float width, float dark, float light)
{
    float seam = 1 - smoothstep(width, width + max(px, width * 0.8), d);
    float lip = 1 - smoothstep(width * 2, width * 4 + px, d);
    return 1 + lip * light - seam * (dark + light);
}

float ToyPixel(float2 p) { return max(length(ddx(p)), length(ddy(p))); }

// tint = 퍼즐 조각 색 (모델이 정한 조각마다 재질 색 하나)
float3 ToySponge(float3 color, float3 tint, float2 p, float strength)
{
    // 엮은 천 같은 겉면: 가로 · 세로 올이 번갈아. 한 올이 픽셀보다 작아지면 사라진다
    float2 w = p / 0.09;
    float2 f = frac(w) - 0.5;
    float2 strand = fmod(abs(floor(w.x) + floor(w.y)), 2) < 0.5 ? f : f.yx;
    float weave = 1 - smoothstep(0.22, 0.42, abs(strand.y)) * 0.75;
    float fade = saturate(1.6 - 4 * ToyPixel(w));
    float surface = 1 + (weave - 0.62) * 0.20 * fade;
    return lerp(color, tint * surface, strength); // 매트 색을 그대로 — 바닥 팔레트가 탁해 곱하면 물이 빠진다
}

float3 ToyWood(float3 color, float2 p, float scale, float strength)
{
    // 나무토막마다 색이 다르다: 밝은 단풍나무 ~ 진한 호두나무
    float2 plank = p / float2(scale * 6, scale * 2.5);
    plank.x += 0.5 * fmod(abs(floor(plank.y)), 2);
    float2 id = floor(plank);
    float3 tone = lerp(float3(0.62, 0.36, 0.20), float3(1.02, 0.80, 0.52), ToyHash(id));

    // 휘어진 나이테: 넓은 띠 위에 가는 결
    float wave = ToyNoise(float2(p.x * 0.9, p.y * 2.2) + id * 7.3) * 2.4;
    float ring = p.y / scale + wave;
    float band = abs(frac(ring) - 0.5) * 2;
    float line_ = smoothstep(0.55, 0.95, abs(frac(ring * 3) - 0.5) * 2);
    float px = ToyPixel(p) / scale;
    float grain = 1 - band * 0.10 * saturate(1.5 - 2 * px) - line_ * 0.16 * saturate(1.5 - 6 * px);
    return color * lerp(1, tone * grain, strength);
}

float3 ToyLego(float3 color, float3 positionWS, float3 n, float2 p, float scale, float strength)
{
    // 넓고 부드러운 플라스틱 광 — 위 모서리로 갈수록 밝게
    float3 view = UNITY_MATRIX_V[2].xyz;
    float3 halfway = normalize(view + normalize(float3(-0.4, 0.9, -0.2)));
    float shine = smoothstep(0.55, 1, saturate(dot(n, halfway)));
    color = lerp(color, 1, shine * 0.16 * strength);
    if (abs(n.y) > 0.5) return color;
    // 블록 이음매: 세운 면만, 한 단씩 반 칸 엇갈림
    float row = floor(positionWS.y / scale);
    float2 block = float2(p.x / (scale * 2) + 0.5 * fmod(abs(row), 2), positionWS.y / scale);
    float2 d = abs(frac(block + 0.5) - 0.5) * float2(scale * 2, scale);
    return color * lerp(1, ToyGroove(min(d.x, d.y), ToyPixel(p), 0.014, 0.12, 0.04), strength);
}

float3 ToyClay(float3 color, float3 positionWS, float2 p, float scale, float strength)
{
    // 손으로 누른 듯한 낮은 굴곡, 광택 없음
    float lump = ToyNoise(p / scale) * 0.65 + ToyNoise(p * 2.3 / scale + 7) * 0.35;
    return color * (1 + (lump - 0.5) * 0.16 * strength);
}

void ToySurface_float(float3 Color, float3 PuzzleTint, float3 PositionWS, float3 NormalWS, float Kind, float Scale, float Strength, out float3 Out)
{
    float3 a = abs(NormalWS);
    // 면이 보는 축을 뺀 두 축 (가로, 세로)
    float2 p = a.y > 0.5 ? PositionWS.xz : a.x > a.z ? PositionWS.zy : PositionWS.xy;
    if (Kind < 0.5) Out = ToySponge(Color, PuzzleTint, p, Strength);
    else if (Kind < 1.5) Out = ToyWood(Color, p, Scale, Strength);
    else if (Kind < 2.5) Out = ToyLego(Color, PositionWS, NormalWS, p, Scale, Strength);
    else Out = ToyClay(Color, PositionWS, p, Scale, Strength);
}

#endif
