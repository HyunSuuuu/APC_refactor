// 빛 없는 월드 셰이더 (최적화 2차 4.1, 2026-12-05). 색 = _BaseMap(팔레트) × _BaseColor → (고정 빛) → 시간대 색(APC_DayTint.hlsl).
// 게임 Light를 읽지 않는다. 옛 URP Lit · Unlit · APC/WallCutout · fbx 내장 3ds Max 재질을 이것으로 바꿨다 (속성 이름 _BaseMap · _BaseColor ·
// _SrcBlend · _DstBlend · _ZWrite · _Cull이 URP와 같아 재질 셰이더만 바꾸면 값이 그대로 옮겨진다).
//   _LAMBERT      — 옛 URP Lit 모습: 주변광(SH, 씬 환경광) + 카메라와 같이 도는 가상 빛(_APC_ShadeDir · _APC_LightColor, CameraRig가 넣음)의 N·L.
//                   Lit의 정반사 · 환경 반사는 평균 상수(LIT_SHEEN)로만 남겼다. 팔레트 셰이딩 소품(옛 M_PropUnlit)은 끈다.
//   _WALL_CUTOUT  — 플레이어를 가린 벽 픽셀 버리기 (WallCutout.hlsl). 런타임에 WallCutout.CutoutCopy가 켜므로 multi_compile.
//   _VERTEX_COLOR — 정점 색을 곱한다 (DecalBatch 알바 역할 원판, M_RoleRing — 원판마다 다른 색을 메시 하나로, D3).
//   _WALL_GRADIENT — 부지 벽 안쪽 면 세로 그라데이션 (M_Wall). 합친 벽(SiteWalls.Merge, D1)은 조각 피벗 높이 · 원래 노멀 y를 uv1로 받는다.
// 반투명은 _SrcBlend · _DstBlend · _ZWrite 값으로만 (변형 없음).
// 인스턴싱 (M41-5, 2026-12-07): GPU Resident Drawer용 DOTS_INSTANCING_ON + 일반 인스턴싱. 컷아웃 · 벽 그라데이션이 UNITY_MATRIX_M을 읽어 픽셀에서도 인스턴스 ID를 세운다.
Shader "APC/Flat"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [Toggle(_LAMBERT)] _Lambert("Fixed Light (옛 Lit 모습)", Float) = 0
        [Toggle(_WALL_GRADIENT)] _WallGradient("Wall Gradient (M_Wall)", Float) = 0
        [Toggle(_VERTEX_COLOR)] _VertexColor("Vertex Color (M_RoleRing)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Dst Blend", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        #include "WallCutout.hlsl"
        ENDHLSL

        Pass
        {
            Name "Flat"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _LAMBERT
            #pragma shader_feature_local _WALL_GRADIENT
            #pragma shader_feature_local _VERTEX_COLOR
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "APC_DayTint.hlsl"


            // 옛 Lit(거칠기 약 0.8)의 정반사 · 환경 반사가 평평한 윗면에 더하던 몫 (선형). 2026-12-05 캡처 — 어두운 길이 52 → 41로 어두워졌던 것
            #define LIT_SHEEN 0.012h
            float4 _APC_ShadeDir;   // 빛 쪽 방향 (월드, 정규화). CameraRig가 시점 회전과 같이 돌린다
            half4 _APC_LightColor;  // 옛 방향광 색 × 세기 (선형)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            #if defined(_VERTEX_COLOR)
                half4 color : COLOR;
            #endif
            #if defined(_WALL_GRADIENT)
                float2 wall : TEXCOORD1; // 합친 벽만: x = 조각 피벗에서 잰 높이, y = 2 + 원래 물체 공간 노멀 y (없으면 0)
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            #if defined(_LAMBERT)
                half3 ambient : TEXCOORD2;
                half3 normalWS : TEXCOORD4;
            #endif
            #if defined(_WALL_GRADIENT)
                float2 wall : TEXCOORD3; // x = 조각 피벗에서 잰 높이, y = 물체 공간 노멀 y
            #endif
            #if defined(_VERTEX_COLOR)
                half3 color : TEXCOORD5;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = CurvedHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            #if defined(_VERTEX_COLOR)
                output.color = input.color.rgb;
            #endif
            #if defined(_LAMBERT)
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.ambient = SampleSH(output.normalWS); // 주변광은 천천히 변해 정점에서
            #endif
            #if defined(_WALL_GRADIENT)
                output.wall = input.wall.y > 0.5 ? float2(input.wall.x, input.wall.y - 2) // 합친 벽
                                                 : float2(output.positionWS.y - UNITY_MATRIX_M._m13, input.normalOS.y); // 조각 하나 (반투명을 켜 안 합침)
            #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
            #if defined(_WALL_CUTOUT)
                WallCutoutClipAt(input.positionWS, input.positionCS.xy, false);
            #endif
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 color = tex.rgb * _BaseColor.rgb;
            #if defined(_VERTEX_COLOR)
                color *= input.color;
            #endif
            #if defined(_WALL_GRADIENT)
                color = WallGradientAlbedo(color, input.uv, input.wall.x, input.wall.y);
            #endif
            #if defined(_LAMBERT)
                // URP Lit(금속 0) 확산 = 알베도 × 0.96 × (주변광 + N·L × 빛). N·L은 픽셀에서 — 둥근 모델(나무)을 정점에서 재면 그늘 쪽이 밝아졌다
                half ndl = saturate(dot(normalize(input.normalWS), _APC_ShadeDir.xyz));
                color = color * 0.96h * (input.ambient + ndl * _APC_LightColor.rgb) + LIT_SHEEN;
            #endif
                return half4(ApplyDayTint(color, input.positionWS), tex.a * _BaseColor.a);
            }
            ENDHLSL
        }

        // 실시간 그림자 (SunShadows, 2026-12-24)
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex CasterVert
            #pragma fragment CasterFrag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "ShadowCaster.hlsl"
            ENDHLSL
        }

        // 깊이 텍스처를 쓰는 렌더러(PC)용. 컷아웃 구멍도 같이 뚫는다
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = CurvedHClip(TransformObjectToWorld(input.positionOS.xyz));
                return output;
            }

            half DepthFrag(DepthVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
            #if defined(_WALL_CUTOUT)
                WallCutoutClip(input.positionCS);
            #endif
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
