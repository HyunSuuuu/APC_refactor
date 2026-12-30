// 캐릭터 발밑 원형 그림자 (2026-11-26, 메인 라이트 그림자 대신). 곱하기 합성이라 바닥 색이 어둡게만 된다.
// UV 가운데에서 멀수록 옅어진다 (텍스처 없음). 캐릭터 자식 쿼드(`BlobShadow`)에 쓴다.
// 파산(공장 불 꺼짐, 2026-12-02)이면 공장 안(DayLighting 칸 마스크)에서는 그리지 않는다.
Shader "APC/BlobShadow"
{
    Properties
    {
        _Color ("Shadow", Color) = (0.45, 0.45, 0.5, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        Offset -1, -1
        Blend DstColor Zero

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CurvedWorld.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            TEXTURE2D(_DayInteriorMask);       // DayLighting: 건물 안 칸 = 1
            SAMPLER(sampler_InteriorPointClamp);
            float4 _DayInteriorMaskST;
            half4 _DayInteriorShade;           // 1 - 실내 밝기. 평소 0, 파산이면 > 0

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = CurvedHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half d = length(input.uv - 0.5h) * 2.0h;
                half a = smoothstep(1.0h, 0.2h, d); // 가장자리 부드럽게
                if (_DayInteriorShade.r > 0.001h) // 전역 값이라 모든 픽셀이 같은 쪽
                {
                    float2 cell = float2(input.positionWS.x * _DayInteriorMaskST.x + _DayInteriorMaskST.y, input.positionWS.z * _DayInteriorMaskST.z + _DayInteriorMaskST.w);
                    a *= 1 - SAMPLE_TEXTURE2D(_DayInteriorMask, sampler_InteriorPointClamp, cell).r;
                }
                return half4(lerp(half3(1, 1, 1), _Color.rgb, a), 1);
            }
            ENDHLSL
        }
    }
}
