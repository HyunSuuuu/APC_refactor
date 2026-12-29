// 여러 모델을 한 덩어리로 보고 바깥 윤곽에만 두르는 선 (고장 난 선반, UI 문서 16). 셰이더 하나를 재질 둘이 상태만 바꿔 쓴다:
//   덮개(M_Outline_BrokenMask, 큐 2001) = 몸통 · 속 채움 상자 자리에 스텐실 64만 남긴다 → 선(M_Outline_Broken, 큐 2002) = 64가 없는 곳에만 그린다.
// Visuals/OutlinePasses.cs의 OutlineOuter 패스에서 큐 순서로 그려지므로 모든 덮개가 모든 선보다 먼저다. 관찰 테두리는 비트 128이라 겹치지 않는다.
Shader "APC/OutlineGroup"
{
    Properties
    {
        [HideInInspector] _OutlineColor("", Color) = (0, 0, 0, 1)
        [HideInInspector] _OutlineWidth("", Float) = 0
        _OuterColor("선 색", Color) = (1, 0.2, 0.15, 1)
        _OuterWidth("선 굵기 (1080 기준 픽셀, 덮개는 0)", Float) = 5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull (덮개 Back · 선 Front)", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp("Stencil Comp (덮개 Always · 선 NotEqual)", Float) = 6
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass("Stencil Pass (덮개 Replace · 선 Keep)", Float) = 0
        _ColorMask("Color Mask (덮개 0 · 선 15)", Float) = 15
        _Pull("카메라 쪽으로 당기는 거리 (m) — 덮개는 몸통과 깊이가 겹쳐 얼룩지지 않게, 선은 바닥에 묻히지 않게", Float) = 0.25
        [Toggle] _ZWrite("ZWrite (선만)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "OutlineOuter"
            Tags { "LightMode" = "OutlineOuter" }
            Cull [_Cull]
            ZWrite [_ZWrite]
            ZTest LEqual
            ColorMask [_ColorMask]
            Stencil { Ref 64 ReadMask 64 WriteMask 64 Comp [_StencilComp] Pass [_StencilPass] }

            HLSLPROGRAM
            #pragma multi_compile_instancing
            #pragma vertex GroupVert
            #pragma fragment OutlineOuterFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineWidth;
                half4 _OuterColor;
                float _OuterWidth;
                float _Pull;
            CBUFFER_END

            #include "APC_Outline.hlsl"

            OutlineVaryings GroupVert(OutlineAttributes input)
            {
                OutlineVaryings output = OutlineOuterVert(input);
                output.positionCS.z += UNITY_MATRIX_P[2][2] * _Pull;
                return output;
            }
            ENDHLSL
        }
    }
}
