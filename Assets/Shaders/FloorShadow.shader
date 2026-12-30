// 실시간 방향광 그림자를 바닥 높이의 큰 판 하나가 받아 곱하기로 어둡게 한다 (2026-12-24, 옛 `APC/BakedShadow` = 구운 마스크). SunShadows가 판을 만든다.
// 물체 셰이더는 언릿이라 그림자를 받지 않는다 — 그림자는 바닥에만 생긴다. 파산(공장 불 꺼짐)이면 공장 안에는 안 깐다.
Shader "APC/FloorShadow"
{
    Properties
    {
        _Color ("Shadow", Color) = (0.66, 0.64, 0.78, 1)
        _Softness ("Edge Softness (m)", Range(0, 0.3)) = 0.07
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        Offset -1, -1
        Blend DstColor Zero

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "CurvedWorld.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            TEXTURE2D(_DayInteriorMask);       // DayLighting: 건물 안 칸 = 1
            SAMPLER(sampler_InteriorPointClamp);
            float4 _DayInteriorMaskST;         // u = x * ST.x + ST.y, v = z * ST.z + ST.w
            half4 _DayInteriorShade;           // 1 - 실내 밝기. 평소 0, 파산(불 꺼짐)이면 > 0

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Softness;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = CurvedHClip(output.positionWS);
                return output;
            }

            half Lit(float3 positionWS)
            {
                float4 coord = TransformWorldToShadowCoord(positionWS);
                if (any(coord.xyz <= 0) || any(coord.xyz >= 1)) return 1; // 그림자 지도 밖
                return MainLightRealtimeShadow(coord);
            }

            half4 frag(Varyings input) : SV_Target
            {
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                float3 p = input.positionWS;
                float s = _Softness;
                // 바닥에서 9점 평균 — URP 부드러운 그림자 대신 (세기를 m로 정할 수 있고 변형이 늘지 않는다)
                half lit = Lit(p) * 2;
                lit += Lit(p + float3(s, 0, 0)) + Lit(p - float3(s, 0, 0)) + Lit(p + float3(0, 0, s)) + Lit(p - float3(0, 0, s));
                s *= 1.4;
                lit += Lit(p + float3(s, 0, s)) + Lit(p - float3(s, 0, s)) + Lit(p + float3(s, 0, -s)) + Lit(p + float3(-s, 0, s));
                half shadow = 1 - lit / 10;
                float2 cell = float2(p.x * _DayInteriorMaskST.x + _DayInteriorMaskST.y, p.z * _DayInteriorMaskST.z + _DayInteriorMaskST.w);
                half lightsOff = _DayInteriorShade.r > 0.001h ? 1.0h : 0.0h;
                shadow *= 1 - SAMPLE_TEXTURE2D(_DayInteriorMask, sampler_InteriorPointClamp, cell).r * lightsOff;
                return half4(lerp(half3(1, 1, 1), _Color.rgb, shadow), 1);
            #else
                return 1;
            #endif
            }
            ENDHLSL
        }
    }
}
