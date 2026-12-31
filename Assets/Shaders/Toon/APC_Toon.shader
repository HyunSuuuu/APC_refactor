// 캐릭터 툰 + 스텐실 외곽선 (2026-11-24, Shader Graph APC_Toon을 옮김).
// 색: 텍스처 × _BaseColor. 가상 빛(_APC_ShadeDir, 게임 Light 아님 — 최적화 2차 4.1) N·L을 0.5 ± _ShadowSoftness smoothstep으로 가르고, 그늘 쪽은 채도(_ShadowSaturation) ·
//     명도(_ShadowBrightness) · 텍스처 알파로 섞은 웜/쿨 색을 곱한다. 알파 = 모델러가 칠한 그늘 구역(0 = 따뜻한 그늘 — 얼굴 · 피부는 늘 여기, 1 = 차가운 그늘), 0인 곳은 _WarmShadeStrength만큼만 그늘진다.
//     가장자리 잔털 빛 _Fuzz* (2026-12-31, 0 = 끔 — 캐릭터도 매끈하게 0, 재질에서 켠다). 라이트 색 · 그림자 받기 · 안개는 쓰지 않는다 (그래프와 같음). SSAO는 곱한다. 끝에 시간대 색(APC_DayTint.hlsl).
// 외곽선: APC/OutlineStencil과 같은 3패스(함수는 Outline/APC_Outline.hlsl). Visuals/OutlinePasses.cs가 LightMode로 그린다.
//   안쪽 선 LOD (2026-12-10): 카메라가 _InnerLineDistance(m)보다 가까우면 OutlineMask를 그리지 않아 같은 그룹 위에도 헐이 그려진다(팔 · 머리 경계 등 안쪽 선),
//   멀면 마스크가 같은 그룹 사이 선을 지워 바깥 실루엣만 남는다. 거리는 렌더러 원점 기준이라 한 캐릭터 안에서는 함께 바뀐다. 관찰(255)은 늘 마스크를 그린다.
//   OutlineOuter 패스는 관찰 재질(_StencilGroup 255)에서만 켠다 (Material.SetShaderPassEnabled, CharacterToon · ObserveOutline).
// 가려진 알바 외곽선 (2026-12-30): 맨 아래 OutlineHiddenMask · OutlineHidden. 벽 · 기차 뒤에 있는 구운 알바(_BONE_SKIN)만 흰 테두리를 그린다.
//   캐릭터가 아닌 재질(트럭 · 역)은 두 패스를 꺼 둔다 — 켜 두면 그 모양대로 뒤쪽 알바의 테두리가 지워진다.
// 재질은 런타임에 CharacterToon이 URP Lit 사본으로 만든다 (_BaseMap · _BaseColor 이름 유지).
// 본 베이킹(_BONE_SKIN, 2026-12-29): 구운 알바는 MeshRenderer라 인스턴싱으로 묶는다. 정점 계산은 BoneSkin.hlsl — 패스를 더하면 여기도 같이 넣는다.
Shader "APC/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("BaseMap", 2D) = "white" {}
        [MainColor] _BaseColor("BaseColor", Color) = (1, 1, 1, 1)
        _ShadowSoftness("ShadowSoftness", Float) = 0.142
        _ShadowSaturation("ShadowSaturation", Float) = 2.5
        _ShadowBrightness("ShadowBrightness", Float) = 0.8
        _ShadowWarmColor("ShadowWarmColor (텍스처 알파 0 = 얼굴 · 피부 등)", Color) = (0.9137255, 0.772549, 0.7843137, 1)
        _ShadowCoolColor("ShadowCoolColor (텍스처 알파 1)", Color) = (0.9137255, 0.772549, 0.7843137, 1)
        _WarmShadeStrength("Warm Shade Strength (텍스처 알파 0의 그늘 세기, 1 = 알파 1과 같게)", Range(0, 1)) = 1

        [Header(Felt)]
        _FuzzColor("Fuzz Color (가장자리 잔털 빛)", Color) = (1, 0.96, 0.88, 1)
        _FuzzStrength("Fuzz Strength (0 = 끔)", Range(0, 1)) = 0
        _FuzzPower("Fuzz Power (클수록 얇게)", Range(0.5, 8)) = 2.5

        [Header(Outline)]
        _OutlineColor("OutlineColor", Color) = (0, 0, 0, 1)
        _OutlineWidth("OutlineWidth", Float) = 2
        [IntRange] _StencilGroup("Stencil Group", Range(1, 255)) = 1
        _OuterColor("Outer Color (관찰 전용)", Color) = (0, 0, 0, 1)
        _OuterWidth("Outer Width (관찰 전용, 픽셀)", Float) = 1
        _InnerLineDistance("Inner Line Distance (카메라가 이보다 가까우면 안쪽 선, m)", Float) = 25
        _ClipY("Clip Y (월드 높이, 이 위 꼭짓점은 눌러 숨김 — 지게차 지붕)", Float) = 100000
        [HideInInspector] _BoneTex("BoneTex (BoneSkinBaker가 구움)", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _ShadowSoftness;
            float _ShadowSaturation;
            float _ShadowBrightness;
            half4 _ShadowWarmColor;
            half4 _ShadowCoolColor;
            half4 _FuzzColor;
            float _WarmShadeStrength;
            float _FuzzStrength;
            float _FuzzPower;
            half4 _OutlineColor;
            float _OutlineWidth;
            half4 _OuterColor;
            float _OuterWidth;
            float _ClipY;
            float _InnerLineDistance;
            float _StencilGroup;
            float4 _BoneTex_TexelSize;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // 지게차 탄 알바 (2026-12-10): 지붕 위로 솟은 머리 · 코스튬을 지붕 높이로 눌러 지붕 안에 숨긴다 (CharacterAnimator가 MPB로 넣음, 평소 100000)
        #define APC_OUTLINE_WS(p) float3((p).x, min((p).y, _ClipY), (p).z)
        #define APC_OUTLINE_INNER_LINE
        // 캐릭터 메시에는 uv3(부드러운 노멀)가 없다. 없는 채널은 0이 아니라 앞 UV가 넘어와 선이 한쪽으로 쏠렸다 (2026-12-30) → 뼈를 따라 돈 원래 노멀만 쓴다
        #define APC_OUTLINE_NORMAL_WS(input) TransformObjectToWorldNormal((input).normalOS, false)
        #include "../WallCutout.hlsl" // _WALL_CUTOUT — 플레이어를 가린 동물 트럭 (WallCutout.cs가 재질 사본에 켬, 2026-12-28)
        #include "../BoneSkin.hlsl" // _BONE_SKIN — Outline보다 먼저
        #include "../Outline/APC_Outline.hlsl"

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            APC_BONE_ATTRIBUTES
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float3 positionWS : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            APC_BONE_SKIN(input);
            output.positionWS = APC_OUTLINE_WS(TransformObjectToWorld(input.positionOS));
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.uv = input.uv; // 그래프처럼 _BaseMap_ST(타일링)는 쓰지 않는다
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            return output;
        }

        void Cutout(Varyings input)
        {
        #if defined(_WALL_CUTOUT)
            UNITY_SETUP_INSTANCE_ID(input); // UNITY_MATRIX_M을 읽는다
            WallCutoutClipAt(input.positionWS, input.positionCS.xy, false);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardToon"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma multi_compile_local_vertex _ _BONE_SKIN
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../APC_DayTint.hlsl"

            float4 _APC_ShadeDir; // 빛 쪽 방향 — 게임 Light 대신 CameraRig가 시점 회전과 같이 넣는다 (최적화 2차 4.1)

            half4 Frag(Varyings input) : SV_Target
            {
                Cutout(input);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float3 albedo = tex.rgb * _BaseColor.rgb;

                // 전역이 안 들어온 씬(0)이면 고정 방향
                float3 lightDir = any(_APC_ShadeDir.xyz) ? _APC_ShadeDir.xyz : normalize(float3(0.3, 0.8, -0.5));
                float3 normalWS = normalize(input.normalWS);
                float ndl = saturate(dot(normalWS, lightDir));
                float lit = smoothstep(0.5 - _ShadowSoftness, 0.5 + _ShadowSoftness, ndl);

                float luma = dot(albedo, float3(0.2126729, 0.7151522, 0.0721750));
                float3 shade = (luma + _ShadowSaturation * (albedo - luma)) * _ShadowBrightness
                    * lerp(_ShadowWarmColor.rgb, _ShadowCoolColor.rgb, tex.a);
                float3 color = lerp(albedo, shade, (1 - lit) * lerp(_WarmShadeStrength, 1, tex.a));

                UNITY_BRANCH if (_FuzzStrength > 0)
                {
                    float fuzz = pow(1 - saturate(dot(normalWS, GetWorldSpaceNormalizeViewDir(input.positionWS))), _FuzzPower);
                    color = lerp(color, _FuzzColor.rgb, fuzz * _FuzzStrength * Max3(albedo.r, albedo.g, albedo.b)); // 검은 옷은 하얗게 뜨지 않게
                }

                #if defined(_SCREEN_SPACE_OCCLUSION)
                color *= GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS)).directAmbientOcclusion;
                #endif
                return half4(ApplyDayTint(color, input.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Back
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma multi_compile_local_vertex _ _BONE_SKIN
            #pragma multi_compile_instancing
            #pragma vertex ShadowVert
            #pragma fragment DepthFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            // URP ShadowCasterPass.hlsl GetShadowPositionHClip과 같다
            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                APC_BONE_SKIN(input);
                float3 positionWS = APC_OUTLINE_WS(TransformObjectToWorld(input.positionOS));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirectionWS = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
            }

            half4 DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma multi_compile_local_vertex _ _BONE_SKIN
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma fragment DepthOnlyFrag
            half DepthOnlyFrag(Varyings input) : SV_Target { Cutout(input); return input.positionCS.z; }
            ENDHLSL
        }

        // SSAO(PC_Renderer)의 깊이 · 노멀 프리패스. Deferred가 아니라 _GBUFFER_NORMALS_OCT 인코딩은 넣지 않는다.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma multi_compile_local_vertex _ _BONE_SKIN
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma fragment DepthNormalsFrag
            half4 DepthNormalsFrag(Varyings input) : SV_Target { Cutout(input); return half4(NormalizeNormalPerPixel(input.normalWS), 0); }
            ENDHLSL
        }

        // 아래 3개는 APC/OutlineStencil과 같다(Mask 정점만 안쪽 선 LOD, Outer만 양면) — 스텐실 규칙을 바꾸면 둘 다 고친다.
        Pass
        {
            Name "OutlineMask"
            Tags { "LightMode" = "OutlineMask" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            ColorMask 0
            Stencil { Ref [_StencilGroup] Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma multi_compile_local_vertex _ _BONE_SKIN
            #pragma multi_compile_instancing
            #pragma vertex OutlineInnerLineMaskVert // 안쪽 선 LOD (APC_Outline.hlsl)
            #pragma fragment OutlineFrag
            #pragma multi_compile_local _ _WALL_CUTOUT
            ENDHLSL
        }

        Pass
        {
            Name "OutlineHull"
            Tags { "LightMode" = "OutlineHull" }
            Cull Front
            ZWrite On
            ZTest LEqual
            Stencil { Ref [_StencilGroup] ReadMask 127 WriteMask 128 Comp NotEqual Pass Replace }

            HLSLPROGRAM
            #pragma multi_compile_local_vertex _ _BONE_SKIN
            #pragma multi_compile_instancing
            #pragma vertex OutlineHullVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_local _ _WALL_CUTOUT
            ENDHLSL
        }

        Pass
        {
            Name "OutlineOuter"
            Tags { "LightMode" = "OutlineOuter" }
            Cull Off // 치마 밑단처럼 뚫린 메시는 뒷면만으로 선이 안 나온다. 몸 위는 Mask(255)가 막는다
            ZWrite On
            ZTest LEqual
            Stencil { Ref 128 ReadMask 128 Comp NotEqual }

            HLSLPROGRAM
            #pragma multi_compile_local_vertex _ _BONE_SKIN
            #pragma multi_compile_instancing
            #pragma vertex OutlineOuterVert
            #pragma fragment OutlineOuterFrag
            #pragma multi_compile_local _ _WALL_CUTOUT
            ENDHLSL
        }

        // 가려졌든 아니든 캐릭터 몸 위에는 가려진 외곽선을 안 그린다. 비트 128은 Outer가 끝난 뒤라 다시 쓴다.
        Pass
        {
            Name "OutlineHiddenMask"
            Tags { "LightMode" = "OutlineHiddenMask" }
            Cull Back
            ZWrite Off
            ZTest Always
            ColorMask 0
            Stencil { Ref 128 WriteMask 128 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma multi_compile_local_vertex _ _BONE_SKIN
            #pragma multi_compile_instancing
            #pragma vertex OutlineMaskVert
            #pragma fragment OutlineFrag
            ENDHLSL
        }

        Pass
        {
            Name "OutlineHidden"
            Tags { "LightMode" = "OutlineHidden" }
            Cull Off
            ZWrite Off
            ZTest Greater
            Stencil { Ref 128 ReadMask 128 Comp NotEqual }

            HLSLPROGRAM
            #pragma multi_compile_local_vertex _ _BONE_SKIN
            #pragma multi_compile_instancing
            #pragma vertex HiddenVert
            #pragma fragment HiddenFrag

            #define HIDDEN_GAP 1.0 // 임시: 이만큼(m)보다 가까이서 가리는 것은 무시 — 발밑 바닥 · 든 상자에 선이 안 생기게
            #define HIDDEN_GAP_RIDING 2.5 // 임시: 지게차 탄 동안 — 제 지게차 차체 · 지붕

            OutlineVaryings HiddenVert(OutlineAttributes input)
            {
                OutlineVaryings output = OutlineOuterVert(input);
            #if defined(_BONE_SKIN)
                // 화면 자리는 그대로 두고 깊이만 카메라 쪽으로 당긴다
                float gap = _ClipY < 99999.0 ? HIDDEN_GAP_RIDING : HIDDEN_GAP;
                float2 pull = output.positionCS.zw + float2(UNITY_MATRIX_P[2].z, UNITY_MATRIX_P[3].z) * gap;
                output.positionCS.z = pull.x / max(pull.y, 0.01) * output.positionCS.w;
            #else
                output.positionCS = float4(2, 2, 2, 1); // 플레이어 등 굽지 않은 캐릭터는 그리지 않는다
            #endif
                return output;
            }

            half4 HiddenFrag(OutlineVaryings input) : SV_Target { return 1; }
            ENDHLSL
        }
    }
}
