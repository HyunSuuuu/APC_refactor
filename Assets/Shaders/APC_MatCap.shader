// MatCap 셰이더 (2026-12-09). 빛 없이 MatCap 텍스처 한 장으로 음영 · 반사를 낸다 — 게임 Light를 읽지 않는 APC/Flat과 같은 저비용 길.
// 색 = _BaseMap × _BaseColor × lerp(1, MatCap × 2, _MatCapStrength × 마스크 R) + 림 × 마스크 G → 시간대 색(APC_DayTint.hlsl).
//   MatCap UV = 뷰 공간 노멀 xy × 0.5 + 0.5. 회색(0.5) MatCap이면 원래 색 그대로, 밝은 곳은 밝게 · 어두운 곳은 어둡게.
//   마스크 = 정점 색 RGB (오브젝트용): R = 메탈 세기(MatCap 적용량), G = 털(림 라이트), B = 예약(아직 안 읽음).
//   정점 색 없는 메시는 Unity가 흰색을 넣어 MatCap 다 적용 · 림 다 적용(_RimColor 기본 검정이라 림은 안 보임). 캐릭터는 이 셰이더를 쓰지 않는다.
//   _VERTEX_COLOR(M_RoleRing)는 정점 색이 알베도라 마스크를 흰색으로 둔다.
//   림 = (1 - 뷰 공간 노멀 z)^_RimPower × _RimColor — 뷰 공간 z를 N·V로 쓴다(MatCap과 같은 근사, 뷰 방향 계산 없음).
//   _WALL_CUTOUT · _WALL_GRADIENT · _VERTEX_COLOR — APC/Flat과 같은 뜻 (컷아웃 · 벽 안쪽 면 그라데이션 · 정점 색).
// 속성 이름 _BaseMap · _BaseColor · _Cull이 APC/Flat과 같아 재질 셰이더만 바꾸면 값이 옮겨진다.
// 캐릭터 · 반투명을 뺀 월드 재질 전부가 이 셰이더 (2026-12-09). 기본 MatCap(Art/Textures/MatCap_Default)은 옛 APC/Flat _LAMBERT 빛을 구운 것 —
//   _LAMBERT의 가상 빛은 카메라와 같이 돌아 뷰 공간에선 고정이라 MatCap 한 장에 담긴다.
Shader "APC/MatCap"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _MatCap("MatCap", 2D) = "gray" {}
        _MatCapStrength("Metal Strength", Range(0, 1)) = 1
        [HDR] _RimColor("Fur Rim Color", Color) = (0, 0, 0, 1)
        _RimPower("Fur Rim Power", Range(0.5, 8)) = 3
        [Toggle(_WALL_GRADIENT)] _WallGradient("Wall Gradient (M_Wall)", Float) = 0
        [Toggle(_VERTEX_COLOR)] _VertexColor("Vertex Color (M_RoleRing)", Float) = 0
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
            half _MatCapStrength;
            half4 _RimColor;
            half _RimPower;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_MatCap);
        SAMPLER(sampler_MatCap);

        #include "WallCutout.hlsl"
        ENDHLSL

        Pass
        {
            Name "MatCap"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _WALL_GRADIENT
            #pragma shader_feature_local _VERTEX_COLOR
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "APC_DayTint.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR; // _VERTEX_COLOR면 알베도, 아니면 마스크
            #if defined(_WALL_GRADIENT)
                float2 wall : TEXCOORD1; // APC/Flat과 같음: 합친 벽만 x = 조각 피벗에서 잰 높이, y = 2 + 원래 노멀 y (없으면 0)
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalVS : TEXCOORD2;
            #if defined(_WALL_GRADIENT)
                float2 wall : TEXCOORD3;
            #endif
                half3 color : TEXCOORD4;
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
                output.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(input.normalOS));
                output.color = input.color.rgb;
            #if defined(_WALL_GRADIENT)
                output.wall = input.wall.y > 0.5 ? float2(input.wall.x, input.wall.y - 2) // 합친 벽
                                                 : float2(output.positionWS.y - UNITY_MATRIX_M._m13, input.normalOS.y); // 조각 하나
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
                // 노멀은 픽셀에서 정규화 — 보간으로 짧아지면 MatCap 가장자리가 안쪽으로 당겨진다
                half3 n = normalize(input.normalVS);
                half3 cap = SAMPLE_TEXTURE2D(_MatCap, sampler_MatCap, n.xy * 0.5h + 0.5h).rgb;
                half3 color = tex.rgb * _BaseColor.rgb;
            #if defined(_VERTEX_COLOR)
                color *= input.color;
                half3 mask = 1.0h;
            #else
                half3 mask = input.color; // B는 예약
            #endif
            #if defined(_WALL_GRADIENT)
                color = WallGradientAlbedo(color, input.uv, input.wall.x, input.wall.y);
            #endif
                color *= lerp(1.0h, cap * 2.0h, _MatCapStrength * mask.r);
                color += PositivePow(1.0h - saturate(n.z), _RimPower) * mask.g * _RimColor.rgb;
                return half4(ApplyDayTint(color, input.positionWS), 1.0h);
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

        // 깊이 텍스처를 쓰는 렌더러(PC)용. 컷아웃 구멍도 같이 뚫는다 (APC/Flat과 같음)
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
