// 벽 컷아웃: 카메라와 대상(플레이어 · 주차한 트럭 등) 사이에 있고, 카메라 방향 원기둥(대상마다 반지름 R) 안에 드는 벽 픽셀을 버린다.
// 값은 전역이며 WallCutout.cs가 매 프레임 넣는다. 대상이 0개면(꺼짐) 아무것도 버리지 않는다.
// APC/Flat이 `_WALL_CUTOUT`이면 프래그먼트 첫 줄에서 WallCutoutClip을 부르고, `_WALL_GRADIENT`면 WallGradientAlbedo로 벽 안쪽 면 색을 바꾼다 (최적화 2차 4.1, 2026-12-05).
#ifndef APC_WALL_CUTOUT_INCLUDED
#define APC_WALL_CUTOUT_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
#include "CurvedWorld.hlsl"

#define WALL_CUTOUT_MAX 8 // WallCutout.cs MaxTargets와 같아야 한다
#define WALL_CUTOUT_WHOLE_BIT (1u << 7) // WallCutout.cs WholeLayerBit와 같아야 한다 — 기둥: 물체 피벗 하나로 앞뒤를 정함
#define WALL_CUTOUT_KEEP_BIT (1u << 6)  // WallCutout.cs KeepLayerBit와 같아야 한다 — 이 물체는 뚫지 않음 (북쪽 벽, 2026-12-02)
#define WALL_CUTOUT_FORCE_BIT (1u << 5) // WallCutout.cs ForceLayerBit와 같아야 한다 — 앞뒤 판정 없이 원기둥 안을 뚫음 (가린다고 정한 사무실 방 변, M41-3)
#define WALL_CUTOUT_CORNER_BIT (1u << 4) // WallCutout.cs CornerLayerBit와 같아야 한다 — 강제 뚫기 중 모서리 조각: 두 변이 섞여 면마다 서 · 북쪽을 건너뜀
#define WALL_CUTOUT_SHELF_BIT (1u << 8)  // WallCutout.cs ShelfLayerBit와 같아야 한다 — 선반 · 올라간 상자: 픽셀마다 수평 앞뒤, 반지름은 _WallCutoutShelf (2026-12-13)

float4 _WallCutoutCenters[WALL_CUTOUT_MAX]; // xyz: 대상 월드 위치, w: 구멍 반지름(m)
float _WallCutoutCount;                     // 쓰는 대상 수 (0 = 꺼짐)
float4 _WallCutoutShelf;                    // 선반용 — x: 플레이어 구멍 반지름(m), y: 가장자리 폭(m), z: 앞뒤 경계 디더 폭(m) / w: 모든 구조물에 남기는 밑동 높이(m, 바닥 y = 0에서)
#define SHELF_HULL_MARGIN 1.0               // 선반 외곽선 뒷면은 이만큼(m) 뒤까지 지운다 — 잘린 기둥 속으로 검은 뒷면이 보이지 않게
float4 _WallCutoutParams;                   // x: 3단계 사이 그라데이션 폭(0~1), y: 가장자리 폭(m), z: 대상보다 이만큼(m) 앞부터 버림, w: 앞뒤 경계 디더 폭(m)

// hull: 외곽선 헐 패스(벽 뒷면을 검정으로 그림). 앞면이 뚫린 자리로 뒷면이 보이므로 대상보다 카메라 쪽이면 앞뒤 디더 없이 다 지운다 —
// 벽에 붙으면 뒷면이 디더 폭 안에 걸려 반만 지워져 구멍 안이 검게 보였다 (2026-12-12 사용자)
// positionWS · pixel을 이미 아는 쪽(셰이더 그래프 APC/Matte, Capsule/CapsuleCutout.hlsl)은 이것을 바로 부른다 (2026-12-18)
void WallCutoutClipAt(float3 positionWS, float2 pixel, bool hull)
{
    int count = (int)_WallCutoutCount;
    if (count <= 0) return;
    if ((asuint(unity_RenderingLayer.x) & WALL_CUTOUT_KEEP_BIT) != 0) return;

    // 밑동은 남겨 무엇에 막혔는지 보이게 (2026-12-14 사용자). 외곽선 헐은 안 남긴다 — 잘린 윗구멍으로 뒷면이 검게 보인다
    if (!hull && positionWS.y < _WallCutoutShelf.w) return;
    float3 normal = cross(ddy(positionWS), ddx(positionWS));
    bool ortho = unity_OrthoParams.w > 0.5;
    // normal: 이 픽셀 면의 기하 노멀(부호 · 길이 무관) — 아래 뒤쪽 건너뛰기가 축만 본다
    // 기둥은 면마다 재면 안쪽 옆면 · 밑둥 윗면은 '뒤', 높은 기둥 윗면은 '앞'으로 갈렸다 (2026-12-01) → 피벗(바닥 가운데)의 수평 앞뒤 하나로
    bool whole = (asuint(unity_RenderingLayer.x) & WALL_CUTOUT_WHOLE_BIT) != 0;
    bool force = (asuint(unity_RenderingLayer.x) & WALL_CUTOUT_FORCE_BIT) != 0;
    bool shelf = (asuint(unity_RenderingLayer.x) & WALL_CUTOUT_SHELF_BIT) != 0;
    float2 pivot = UNITY_MATRIX_M._m03_m23;

    float inside = 0;
    [loop] for (int i = 0; i < WALL_CUTOUT_MAX; i++)
    {
        if (i >= count) break;
        float4 center = _WallCutoutCenters[i];

        // 직교 카메라는 카메라 앞 방향, 원근은 카메라 → 대상 방향을 원기둥 축으로 쓴다
        float3 axis = ortho ? -UNITY_MATRIX_V[2].xyz : normalize(center.xyz - _WorldSpaceCameraPos);
        float3 offset = positionWS - center.xyz;
        float along = dot(offset, axis);
        // 원기둥 밖이면 아래 판정과 상관없이 안 뚫린다 — 대부분의 픽셀이 여기서 끝난다 (2026-12-18)
        float distance = length(offset - axis * along);
        float radius = shelf && i == 0 ? _WallCutoutShelf.x : center.w;
        if (distance >= radius) continue;
        // 대상 뒤쪽(카메라가 보는 쪽 — 기본 시점 북 · 서)에 있는 벽은 대상을 안 가리므로 안 뚫음 (2026-12-02 사용자). 기둥은 피벗으로.
        // 세운 면은 그 면이 마주 보는 축으로만 잰다 — 픽셀 위치로 재면 동쪽 벽의 대상보다 북쪽 부분 · 남쪽 벽의 서쪽 부분까지 안 뚫렸다 (2026-12-06 사용자)
        float2 behind = (whole ? pivot - center.xz : offset.xz) * sign(axis.xz); // > 0 = 그 축으로 대상 뒤 (시점 회전을 따름)
        float3 n = abs(normal);
        bool skip = whole ? (behind.x > 0 || behind.y > 0)
                  : n.y >= max(n.x, n.z) ? (behind.x > 0 && behind.y > 0) // 윗면: 대상 뒤 사분면만
                  : (n.x > n.z ? behind.x > 0 : behind.y > 0);
        // 사무실 방 모서리 조각(force + corner)은 면마다 서 · 북쪽을 건너뜀 (2026-12-12 사용자) — 안 그러면 모서리의 두 변(예: 동 + 북)이 다 뚫려 북쪽 벽에도 구멍.
        // 직선 조각(변 · cap · 문)은 변 전체가 앞이라고 CPU가 정했으므로 안 건너뜀 — 면 축으로 재면 남쪽 변 문틀 옆면(x 면)이 '뒤'로 남아 세로 조각이 떴다 (2026-12-12 사용자)
        bool corner = (asuint(unity_RenderingLayer.x) & WALL_CUTOUT_CORNER_BIT) != 0;
        if (skip && !shelf && (!force || corner)) continue;

        // 이 픽셀이 있는 면(평면)이 대상 → 카메라 축과 만나는 지점으로 앞뒤를 정한다.
        // 픽셀마다 앞뒤를 재면 비스듬한 벽 위에서 판정이 갈려 구멍이 직선으로 잘린다.
        // 축과 거의 나란한 면(옆 벽 · 기둥 옆면)은 평면 교점이 멀리 튀어 가리지 않는 면까지 지웠다 → 픽셀 자신의 앞뒤로 (2026-11-27)
        float facing = dot(axis, normal) * rsqrt(max(dot(normal, normal), 1e-12));
        float hit = abs(facing) > 0.25 ? dot(offset, normal) / dot(axis, normal) : along;
        // 대상보다 뒤에 있는 면은 그대로. 앞뒤 경계도 w(m)만큼 디더로 이어 준다 — 끊으면 대상 옆 기둥이 경계를 넘는 순간 통째로 사라졌다 (2026-11-30)
        float depth = saturate((-_WallCutoutParams.z - hit) / max(_WallCutoutParams.w, 1e-4));
        if (hull && !whole) depth = hit < 0 ? 1 : 0;
        if (force) depth = 1; // 가린다고 이미 정한 변 (CPU 선분 판정) — 남 · 동쪽 면만 여기까지 온다
        else if (shelf)
        {
            // 서 있는 대상을 가리는 점은 높이와 상관없이 늘 대상보다 x · z 두 축 모두 카메라 쪽이다 → 면이 아니라 픽셀의 수평 위치로.
            // 면 평면으로 재면(벽 방식) 판 · 옆판 · 상자마다 판정이 갈려 조각이 남고, 화면 앞뒤 하나로 재면 판이 대각선으로 잘려 톱니가 된다. 축마다 재면 선반 축에 맞춰 곧게 잘린다
            float back = max(behind.x, behind.y);
            depth = hull ? step(back, SHELF_HULL_MARGIN) : saturate(1 - back / max(_WallCutoutShelf.z, 1e-4));
        }
        else if (whole)
        {
            // 피벗이 대상보다 카메라 쪽이면 기둥 전체가 앞. 0 ~ w/2(m) 앞까지 디더로 이음 (붙어 선 대상은 피벗이 약 0.67m 앞 · 뒤)
            float2 axisH = axis.xz * rsqrt(max(dot(axis.xz, axis.xz), 1e-6)); // 위에서 내려다보면 0 → 안 뚫음
            depth = saturate(-dot(pivot - center.xz, axisH) * 2 / max(_WallCutoutParams.w, 1e-4));
        }
        if (depth <= 0) continue;

        inside = max(inside, depth * saturate((radius - distance) / max(shelf ? _WallCutoutShelf.y : _WallCutoutParams.y, 1e-4)));
    }
    if (inside <= 0) return;
    // 가장자리는 디더로 점점 비운다 (inside 1 = 전부 버림, 0 = 전부 남김)
    // 툰: 세기를 3단계(1/3 · 2/3 · 1)로 반올림하고, 단계 경계만 x(단계 한 칸 비율) 폭으로 부드럽게 잇는다 (2026-12-01)
    float steps = inside * 3;
    float halfBlend = _WallCutoutParams.x * 0.5;
    inside = (floor(steps) + smoothstep(0.5 - halfBlend - 1e-4, 0.5 + halfBlend + 1e-4, frac(steps))) / 3;
    // 4x4 바이어 고정: 규칙적이라 노이즈보다 빈칸이 고르게 촘촘하다 (2026-11-30, 2026-12-01 노이즈 삭제)
    uint2 p = uint2(pixel) & 3;
    const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
    clip((bayer[p.y * 4 + p.x] + 0.5) / 16.0 - inside);
}

void WallCutoutClipMode(float4 positionCS, bool hull)
{
    WallCutoutClipAt(CurvedFlatten(ComputeWorldSpacePosition(GetNormalizedScreenSpaceUV(positionCS), positionCS.z, UNITY_MATRIX_I_VP)), positionCS.xy, hull);
}

void WallCutoutClip(float4 positionCS) { WallCutoutClipMode(positionCS, false); }

#if defined(_WALL_GRADIENT)
// 부지 벽 안쪽 면 그라데이션. 값은 전역이며 SiteWalls.cs가 넣는다 (색은 SiteWalls가 선형으로 바꿔 넣음).
half4 _WallGradientBottom;  // 바닥 쪽 색
half4 _WallGradientTop;     // 위쪽 색
float _WallGradientStart;   // 조각 피벗(바닥)에서 잰 월드 높이(m) — 이 아래는 전부 아래 색
float _WallGradientEnd;     // 이 위는 전부 위 색. 사이는 높이에 비례 (참고 이미지가 직선 그라데이션)
// 위쪽 갈색 띠는 높이 대신 UV로 가린다 (M22, 2026-11-26): 새 wall_outside_L · _S는 띠 높이가 달라(3.696 · 1.552m × 배율 2) 높이 하나로 못 맞춤.
// 안쪽 면 = 팔레트 u ≈ 0.05, 띠 = u ≈ 0.30 (Prop/color_pallet.png). 모델 UV가 바뀌면 다시 잴 것
#define WALL_FACE_UV_MAX 0.2

// wall_L · wall_S (Z-up fbx): 로컬 +y = 부지 안쪽을 보는 큰 면, 로컬 z = 높이. SiteWalls가 로컬 +z(회전 후)를 바깥으로 세운다.
// height = 조각 피벗에서 잰 월드 높이, faceY = 그 면의 물체 공간 노멀 y (APC/Flat 정점 셰이더가 넘김)
half3 WallGradientAlbedo(half3 albedo, float2 uv, float height, float faceY)
{
    if (faceY <= 0.5 || uv.x >= WALL_FACE_UV_MAX) return albedo;
    float t = saturate((height - _WallGradientStart) / max(_WallGradientEnd - _WallGradientStart, 1e-3));
    return lerp(_WallGradientBottom.rgb, _WallGradientTop.rgb, t);
}
#endif

#endif
