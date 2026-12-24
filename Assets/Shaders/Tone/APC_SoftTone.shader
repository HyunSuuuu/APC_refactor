// 소품 · 건물 · 바닥용 언릿 부드러운 톤 셰이더 (2026-12-23). Light를 읽지 않는다.
// 색 = _BaseMap(팔레트) × _BaseColor × 부드러운 명암(그늘 색 ~ 밝은 색) × 바닥 그라데이션 + 림 → 채도 → 시간대 색(APC_DayTint.hlsl).
// 명암 폭(_RampStart ~ _RampEnd)은 화면에 보이는 상자 세 면(윗면 0.88 · 왼쪽 0.78 · 오른쪽 0.66, Half-Lambert)이 서로 다른 밝기가 되게 잡았다 — 0.6 아래로 끝내면 세 면이 한 색이 된다.
// 바닥 그라데이션은 월드 높이 · 옆면만: 모델마다 원점 · 배율이 달라 오브젝트 높이를 쓰지 않는다.
// 모서리 밝은 선 = uv2(CreaseEdges가 구운 모서리 거리), AO = 정점 색 A(1 = 트임, 정점 색이 없는 메시도 1). 데이터가 없는 메시에는 아무 변화가 없다.
// 장난감 표면(나무 · 플라스틱 · 스펀지 · 골판지) = 키워드 _TOY_SURFACE + _SurfaceKind (SoftSurface.hlsl, 2026-12-24). 끈 재질에는 비용이 없다.
// 빛 방향 · 컷아웃 · 깊이 패스 규칙은 APC/PropTone과 같다 — WallCutout.cs 셰이더 이름 목록에 있어야 한다.
Shader "APC/SoftTone"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [Header(Tone)]
        _LitColor("Lit Color", Color) = (1, 0.995, 0.975, 1)
        _ShadowColor("Shadow Color", Color) = (0.60, 0.58, 0.78, 1)
        _RampStart("Ramp Start (Half-Lambert)", Range(0, 1)) = 0.54
        _RampEnd("Ramp End (Half-Lambert)", Range(0, 1)) = 0.90
        _Saturation("Saturation", Range(0, 2)) = 1.06
        [Header(Ground gradient on side faces)]
        _GroundColor("Ground Color", Color) = (0.72, 0.68, 0.82, 1)
        _GroundHeight("Ground Height (m)", Range(0.01, 10)) = 1.2
        [Header(Rim for round models)]
        _RimColor("Rim Color", Color) = (1, 0.95, 0.85, 1)
        _RimPower("Rim Power", Range(0.5, 10)) = 4
        _RimIntensity("Rim Intensity (0 = off)", Range(0, 1)) = 0
        [Header(Bevel highlight and baked AO)]
        _EdgeColor("Edge Color", Color) = (1, 0.97, 0.90, 1)
        _EdgeStrength("Edge Strength (0 = off)", Range(0, 1)) = 0.5
        _EdgeWidth("Edge Width (mesh units)", Range(0.005, 0.2)) = 0.03
        _AoColor("AO Color", Color) = (0.45, 0.38, 0.62, 1)
        _AoStrength("AO Strength (0 = off)", Range(0, 1)) = 0.9
        [Header(Toy surface)]
        [Toggle(_TOY_SURFACE)] _ToySurface("Toy Surface", Float) = 0
        [Enum(Wood, 0, Plastic, 1, Sponge, 2, Cardboard, 3)] _SurfaceKind("Kind", Float) = 0
        _SurfaceScale("Pattern Size (m)", Range(0.02, 2)) = 0.18
        _SurfaceStrength("Pattern Strength", Range(0, 1)) = 1
        _SurfaceLight("Light Color (Wood, Cardboard)", Color) = (0.96, 0.78, 0.55, 1)
        _SurfaceDark("Dark Color (Wood)", Color) = (0.45, 0.28, 0.18, 1)
        _Gloss("Gloss (0 = matte)", Range(0, 1)) = 0.3
        _LightDir("Light Direction (toward the light, edit mode only)", Vector) = (0.32, 0.77, -0.56, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _LightDir;
            half4 _BaseColor, _LitColor, _ShadowColor, _GroundColor, _RimColor, _EdgeColor, _AoColor, _SurfaceLight, _SurfaceDark;
            half _RampStart, _RampEnd, _Saturation, _RimPower, _RimIntensity, _EdgeStrength, _AoStrength, _SurfaceStrength, _Gloss;
            float _GroundHeight, _EdgeWidth, _SurfaceKind, _SurfaceScale;
        CBUFFER_END

        #include "../WallCutout.hlsl"

        // APC/Matte와 같게: 컷아웃 사본은 양면이라 뒷면은 남긴 밑동 안에서만 그린다
        void PropCutout(float3 positionWS, float2 pixel, bool front)
        {
        #if defined(_WALL_CUTOUT)
            if (front) WallCutoutClipAt(positionWS, pixel, false);
            else clip(_WallCutoutCount > 0 && positionWS.y < _WallCutoutShelf.w ? 1 : -1);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "SoftTone"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _TOY_SURFACE
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "../APC_DayTint.hlsl"
            #include "SoftSurface.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float4 _APC_ShadeDir; // 빛 쪽 방향 (월드). CameraRig가 넣는다

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float3 edge : TEXCOORD2; // 1 - 모서리까지 거리 (세 변), 모서리가 아니면 0 이하
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 edgeOpen : TEXCOORD3; // xyz = edge, w = AO (1 = 트임)
            #if defined(_TOY_SURFACE)
                float3 surfacePos : TEXCOORD4;
                float3 surfaceNormal : TEXCOORD5;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.edgeOpen = float4(input.edge, input.color.a);
            #if defined(_TOY_SURFACE)
                output.surfacePos = SurfaceSpace(output.positionWS - TransformObjectToWorld(float3(0, 0, 0)));
                output.surfaceNormal = SurfaceSpace(output.normalWS);
            #endif
                return output;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                PropCutout(input.positionWS, input.positionCS.xy, front);

                float3 toLight = dot(_APC_ShadeDir.xyz, _APC_ShadeDir.xyz) > 0.01 ? _APC_ShadeDir.xyz : _LightDir.xyz;
                float3 normalWS = normalize(input.normalWS);
                half halfLambert = dot(normalWS, normalize(toLight)) * 0.5 + 0.5;
                half lit = smoothstep(_RampStart, max(_RampEnd, _RampStart + 0.001), halfLambert);

                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
            #if defined(_TOY_SURFACE)
                color = SurfaceColor(color, input.surfacePos, input.surfaceNormal, _SurfaceKind, _SurfaceScale, _SurfaceStrength, _SurfaceLight.rgb, _SurfaceDark.rgb);
            #endif
                color *= lerp(_ShadowColor.rgb, _LitColor.rgb, lit);

                half open = saturate(input.edgeOpen.w);
                color *= lerp(1, _AoColor.rgb, (1 - open) * _AoStrength);

                float3 edge = input.edgeOpen.y > 1.5 ? 0 : input.edgeOpen.xyz; // uv2가 없으면 uv1(벽 그라데이션, 2 이상)이 넘어온다 (CreaseLine.hlsl과 같게)
                float edgeDistance = 1 - max(edge.x, max(edge.y, edge.z));
                float edgePixel = max(fwidth(edgeDistance), 1e-6);
                half bevel = saturate(1 - edgeDistance / max(_EdgeWidth, edgePixel)) * saturate(_EdgeWidth / edgePixel); // 멀어져 한 픽셀보다 가늘면 옅어진다
                bevel *= lit * smoothstep(0.55, 0.85, open); // 그늘과 안쪽으로 꺾인 구석(AO가 어두운 곳)은 빛나지 않게
                color = lerp(color, _EdgeColor.rgb, bevel * _EdgeStrength * Max3(color.r, color.g, color.b)); // 어두운 색(타이어)은 하얗게 뜨지 않게

            #if defined(_TOY_SURFACE)
                color = lerp(color, 1, SurfaceGloss(normalWS, normalize(toLight), input.surfacePos, input.surfaceNormal) * _Gloss * open);
            #endif

                half ground = saturate(1 - input.positionWS.y / _GroundHeight) * (1 - saturate(normalWS.y)); // 윗면 · 바닥은 빼고 옆면만
                color *= lerp(1, _GroundColor.rgb, ground * ground);

                half rim = 1 - saturate(dot(normalWS, GetWorldSpaceNormalizeViewDir(input.positionWS)));
                color += _RimColor.rgb * (pow(rim, _RimPower) * _RimIntensity * lit);

                color = max(0, lerp(Luminance(color).xxx, color, _Saturation));
                return half4(ApplyDayTint(color, input.positionWS), 1);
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
            #include "../ShadowCaster.hlsl"
            ENDHLSL
        }

        // 깊이 텍스처를 쓰는 렌더러(PC)용. 컷아웃 구멍도 같이 뚫는다
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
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
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half DepthFrag(DepthVaryings input, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                PropCutout(input.positionWS, input.positionCS.xy, front);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // PC 렌더러(SSAO)는 깊이를 이 패스로 만든다 — 없으면 손그림 외곽선(SketchOutline)이 이 물체를 못 본다
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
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
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthFrag(DepthVaryings input, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                PropCutout(input.positionWS, input.positionCS.xy, front);
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
