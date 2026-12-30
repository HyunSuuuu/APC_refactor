// 손그림 외곽선 (2026-12-21, 브랜치 TA): 깊이가 갑자기 멀어지는 곳(윤곽)과 바닥에 닿는 곳에 얇은 선을 곱한다. 화면 전체 1드로.
// 선은 끊기지 않고 진하기도 고르다 — 손그림처럼 끊기는 것은 내부 구분선(CreaseLine.hlsl)이다.
// 넣는 곳: Mobile · PC_Renderer의 Full Screen Pass 피처(투명 그리기 전, Depth 요구). 정사영 카메라와 곡면 시험의 원근 카메라(`_CurvedAxis.w`)에서만 그린다.
Shader "APC/SketchOutline"
{
    Properties
    {
        _LineColor("선 색 (곱함)", Color) = (0.55, 0.42, 0.55, 1)
        _LineWidth("선 폭 (세로 화면 폭 1080 기준 픽셀)", Range(0.5, 4)) = 1.5
        _MinDepth("윤곽으로 볼 깊이 차 (m)", Range(0.02, 1)) = 0.12
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "SketchOutline"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend DstColor Zero, Zero One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LineColor;
                float _LineWidth;
                float _MinDepth;
            CBUFFER_END

            float4 _CurvedAxis; // Visuals/CurvedWorld.cs

            float EyeDepth(int2 p)
            {
                p = clamp(p, 0, int2(_CameraDepthTexture_TexelSize.zw) - 1);
                float raw = LoadSceneDepth(p);
                return unity_OrthoParams.w < 0.5 ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (unity_OrthoParams.w < 0.5 && _CurvedAxis.w < 0.5) return 1;
                float2 size = _CameraDepthTexture_TexelSize.zw;
                int2 p = int2(input.texcoord * size);
                int w = max(1, (int)round(_LineWidth * min(size.x, size.y) / 1080.0));
                if (any(p <= w) || any(p >= int2(size) - w - 1)) return 1; // 화면 끝은 이웃이 없어 헛선이 생긴다

                float d = EyeDepth(p);
                float4 n = float4(EyeDepth(p + int2(w, 0)), EyeDepth(p - int2(w, 0)), EyeDepth(p + int2(0, w)), EyeDepth(p - int2(0, w)));
                float4 far = n - d;
                float2 bend = far.xz + far.yw; // 평평한 면은 기울어도 0

                float meters = w * 2.0 * (unity_OrthoParams.w < 0.5 ? d / abs(unity_CameraProjection._m11) : unity_OrthoParams.y) / size.y;
                float edge = max(_MinDepth, meters * 5.0);
                // 윤곽: 한쪽만 멀다. 양쪽 다 멀면 컷아웃 디더 점 · 아주 가는 물체라 뺀다
                bool2 outline = bend > edge && min(far.xz, far.yw) < edge * 0.5;
                if (any(outline))
                {
                    // 한두 픽셀 더 바깥이 다시 가까우면 컷아웃 디더 구멍 — 윤곽이 아니다
                    float4 far2 = far;
                    [unroll] for (int k = 1; k <= 2; k++)
                    {
                        int o = w + k;
                        far2 = min(far2, float4(EyeDepth(p + int2(o, 0)), EyeDepth(p - int2(o, 0)), EyeDepth(p + int2(0, o)), EyeDepth(p - int2(0, o))) - d);
                    }
                    outline = outline && max(far2.xz, far2.yw) > edge * 0.5;
                }
                // 바닥 · 벽에 닿는 안쪽 모서리
                bool2 contact = -bend > meters * 0.9 && -bend < edge * 0.9 && max(abs(far.xz), abs(far.yw)) < edge;
                if (any(contact))
                {
                    // 양쪽이 다 가깝고 더 멀리 봐도 그대로면 바닥 타일 틈 같은 좁은 홈 — 뺀다. 진짜 모서리는 멀리 볼수록 깊이 차가 커지고, 얕은 단차는 한쪽만 가깝다
                    int o = w * 2, q = w * 3;
                    float4 near2 = float4(EyeDepth(p + int2(o, 0)), EyeDepth(p - int2(o, 0)), EyeDepth(p + int2(0, o)), EyeDepth(p - int2(0, o))) - d;
                    float4 near3 = float4(EyeDepth(p + int2(q, 0)), EyeDepth(p - int2(q, 0)), EyeDepth(p + int2(0, q)), EyeDepth(p - int2(0, q))) - d;
                    bool2 groove = max(near2.xz, near2.yw) < 0 && near3.xz + near3.yw > near2.xz + near2.yw - meters * 0.5;
                    contact = contact && !groove;
                }
                if (!any(outline) && !any(contact)) return 1;

                return half4(lerp(half3(1, 1, 1), _LineColor.rgb, _LineColor.a), 1);
            }
            ENDHLSL
        }
    }
}
