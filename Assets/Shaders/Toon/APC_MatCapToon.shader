// 오브젝트 MatCap + 툰 + 외곽선 (2026-12-11). 소품(M_Prop) · P4 벽(M_P4Wall, 외곽선 패스 끔)용. 캐릭터는 APC/Toon, 바닥은 APC/ToonFloor.
// 색 순서:
//   1) MatCap — APC/MatCap과 같은 식: 알베도 × lerp(1, MatCap × 2, _MatCapStrength × 마스크 R).
//   2) 양자화 — MatCap이 알베도를 몇 배로 바꿨는지(0~2, 밝기)를 _ToonSteps 단계로 반올림하고 단계 경계만 _ToonStepSoftness로 잇는다. 색조는 그대로.
//      가장 어두운 0단계는 완전 검정 대신 반 단계 밝기(2026-12-12). _ToonSteps 0 = 끔. 짝수면 회색(0.5) MatCap = 1배가 단계 한가운데라 띠가 안 생긴다.
//   3) 툰 음영 — APC/Toon과 같은 식(가상 빛 _APC_ShadeDir N·L smoothstep 2톤, 그늘 = 채도 · 명도 · 텍스처 알파 웜/쿨)을 _ToonStrength만큼 섞는다.
//   4) 털 림 — (1 - 뷰 공간 노멀 z)^_RimPower × 마스크 G × _RimColor. _ToonStrength만큼 툰 경계(smoothstep)로 끊는다.
//   5) SSAO 곱 → 시간대 색(APC_DayTint.hlsl).
//   털 층 (_FUR, M50-10, 2026-12-14) — 4)의 림만으로는 매끈해서, 얇은 털 층을 여러 겹 겹친 메시(Editor/FurShellBuilder)용 옵션. 켠 재질(M_SofaFur)만 변형이 늘고 나머지는 그대로.
//      메시: uv1 = 털 무늬 UV(m), uv3 = 부드러운 노멀, 정점 색 G = 털 길이 배율, A = 층 높이(0 뿌리 ~ 1 끝). _FurMap R(털 높이)이 층 높이보다 낮은 픽셀은 버린다(반투명 아님) —
//      앞 패스 · 깊이 · 스텐실 마스크가 같은 모양으로 버리고, 헐은 바깥 층 하나를 털 길이 _FurOutlineHeight 지점에 그려 털 끝이 선 밖으로 나온다. _WALL_GRADIENT와 같이 못 쓴다(uv1).
//   마스크 = 정점 색 (R 광택 · G 털, B 예약). 소품은 FlatMaterialImport가 기본 R1 G0 + 팔레트 칸 규칙으로 칠한다. _VERTEX_COLOR(정점 색 = 알베도)면 마스크 흰색.
// 게임 Light · 그림자 받기 · 안개는 쓰지 않는다 (APC/MatCap · APC/Toon과 같음). ShadowCaster 패스도 없다 (APC/MatCap과 같음).
// 속성 이름(_BaseMap · _BaseColor · _Cull · _WallGradient · _VertexColor · _MatCap · 그늘 · 외곽선)이 APC/MatCap · APC/Toon과 같아 재질 셰이더만 바꾸면 값이 옮겨진다.
// _WALL_CUTOUT · _WALL_GRADIENT — APC/MatCap과 같은 뜻. 컷아웃은 외곽선 패스에도 적용 (WallCutout.cs가 이 셰이더도 사본을 만든다).
// 외곽선: APC/Toon과 같은 3패스 + 안쪽 선 LOD (Outline/APC_Outline.hlsl). 외곽선이 필요 없는 재질은 패스를 끈다
//   (Material.SetShaderPassEnabled OutlineMask · OutlineHull · OutlineOuter — 변형이 늘지 않음, M_P4Wall). 스텐실 그룹: 캐릭터 1, 소품 2 (APC/OutlineStencil 규칙).
// GPU Resident Drawer(BRG)로 묶이도록 모든 패스에 multi_compile_instancing + DOTS.hlsl (TechStack 5절).
Shader "APC/MatCapToon"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _MatCap("MatCap", 2D) = "gray" {}
        _MatCapStrength("Metal Strength (정점 색 R만큼)", Range(0, 1)) = 1
        [HDR] _RimColor("Fur Rim Color (정점 색 G만큼)", Color) = (0, 0, 0, 1)
        _RimPower("Fur Rim Power", Range(0.5, 8)) = 3

        [Header(Toon)]
        _ToonStrength("Toon Strength (툰 음영 · 림 끊기를 섞는 양)", Range(0, 1)) = 0.5
        [IntRange] _ToonSteps("MatCap Steps (0 = 양자화 끔, 짝수 권장)", Range(0, 8)) = 4
        _ToonStepSoftness("MatCap Step Softness", Range(0, 0.5)) = 0.1
        _ShadowSoftness("ShadowSoftness", Float) = 0.142
        _ShadowSaturation("ShadowSaturation", Float) = 2.5
        _ShadowBrightness("ShadowBrightness", Float) = 0.8
        _ShadowWarmColor("ShadowWarmColor (텍스처 알파 0)", Color) = (0.9137255, 0.772549, 0.7843137, 1)
        _ShadowCoolColor("ShadowCoolColor (텍스처 알파 1)", Color) = (0.9137255, 0.772549, 0.7843137, 1)

        [Header(Outline)]
        _OutlineColor("OutlineColor", Color) = (0, 0, 0, 1)
        _OutlineWidth("OutlineWidth", Float) = 0
        [IntRange] _StencilGroup("Stencil Group", Range(1, 255)) = 2
        _OuterColor("Outer Color (관찰 전용)", Color) = (0, 0, 0, 1)
        _OuterWidth("Outer Width (관찰 전용, 픽셀)", Float) = 1
        _InnerLineDistance("Inner Line Distance (카메라가 이보다 가까우면 안쪽 선, m)", Float) = 25
        [Toggle] _OutlineCenterNormal("Outline From Pivot (uv3 없는 가운데 피벗 메시 = 기본 큐브)", Float) = 0

        [Header(Crease Line)]
        _CreaseColor("Crease Color (내부 구분선, 제 색에 곱함)", Color) = (0.62, 0.55, 0.62, 1)
        _CreaseWidth("Crease Width (모서리 한쪽, 1080 기준 픽셀, 0 = 끔)", Range(0, 4)) = 1.2

        [Header(Fur)]
        [Toggle(_FUR)] _Fur("Fur Shells (털 층 메시 전용 — APC/Art/Build Fur Shells)", Float) = 0
        [NoScaleOffset] _FurMap("Fur Map (R 높이, G 밝기)", 2D) = "white" {}
        _FurLength("Fur Length (m)", Range(0, 0.3)) = 0.11
        _FurTile("Fur Tile (1m에 무늬 몇 번, 작을수록 굵은 송이)", Range(0.5, 8)) = 1.15
        _FurDroop("Fur Droop (끝이 처지는 양)", Range(0, 1)) = 0.25
        _FurRootColor("Fur Root Color (뿌리 색 배율)", Color) = (0.77, 0.66, 0.82, 1)
        _FurTipColor("Fur Tip Color (끝 색 배율)", Color) = (1.07, 1.055, 1.07, 1)
        _FurVariation("Fur Variation (털마다 밝기 차이)", Range(0, 0.5)) = 0.06
        _FurOutlineHeight("Fur Outline Height (털 길이의 어디에 선)", Range(0, 1)) = 0.7

        [Header(World)]
        [Toggle(_WALL_GRADIENT)] _WallGradient("Wall Gradient (M_Wall)", Float) = 0
        [Toggle(_VERTEX_COLOR)] _VertexColor("Vertex Color (정점 색 = 알베도)", Float) = 0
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
            half _ToonStrength;
            half _ToonSteps;
            half _ToonStepSoftness;
            float _ShadowSoftness;
            float _ShadowSaturation;
            float _ShadowBrightness;
            half4 _ShadowWarmColor;
            half4 _ShadowCoolColor;
            half4 _OutlineColor;
            float _OutlineWidth;
            half4 _OuterColor;
            float _OuterWidth;
            float _InnerLineDistance;
            float _StencilGroup;
            float _OutlineCenterNormal;
            float _FurLength;
            float _FurTile;
            float _FurDroop;
            half4 _FurRootColor;
            half4 _FurTipColor;
            half _FurVariation;
            float _FurOutlineHeight;
            half4 _CreaseColor;
            float _CreaseWidth;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_MatCap);
        SAMPLER(sampler_MatCap);

        #include "../WallCutout.hlsl"
        #define APC_OUTLINE_INNER_LINE
        // uv3가 없고 _OutlineCenterNormal이면 피벗 → 정점 방향(물체 행렬로 돌림)으로 헐을 민다 — Unity 기본 큐브(피벗 가운데)는 이게 모서리 부드러운 노멀이고,
        // 납작하게 늘린 벨트 큐브도 바깥을 향한다 (2026-12-11 사용자 '모든 오브젝트에도 동일하게'). 런타임 CreatePrimitive 큐브에는 uv3를 구울 수 없다.
        // shortcut: 피벗이 가운데가 아닌 메시에 켜면 헐이 한쪽으로 쏠림, 그런 메시는 uv3를 굽는다(SmoothNormals)
        // 정규화는 APC_Outline.hlsl의 OutlineHullVertWidth가 OutlineDir로 한 번만 (SafeNormalize는 옛 Mali에서 0 벡터에 NaN, 2026-12-15)
        #define APC_OUTLINE_NORMAL_WS(input) (dot((input).smoothNormalOS, (input).smoothNormalOS) > 0.25 && dot((input).smoothNormalOS, (input).smoothNormalOS) < 4 \
            ? TransformObjectToWorldNormal((input).smoothNormalOS, false) \
            : _OutlineCenterNormal > 0.5 ? TransformObjectToWorldDir((input).positionOS, false) : TransformObjectToWorldNormal((input).normalOS, false))
        #include "../Outline/APC_Outline.hlsl"

        struct DepthAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        #if defined(_FUR)
            float2 furUV : TEXCOORD1;
            float3 smoothNormalOS : TEXCOORD3;
            half4 color : COLOR;
        #endif
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct DepthVaryings
        {
            float4 positionCS : SV_POSITION;
            half3 normalWS : TEXCOORD0;
        #if defined(_FUR)
            float3 fur : TEXCOORD1; // xy 털 무늬 UV, z 층 높이
        #endif
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        #if defined(_FUR)
        TEXTURE2D(_FurMap);
        SAMPLER(sampler_FurMap);

        // 층 높이 height(0~1)만큼 부드러운 노멀 쪽으로 밀고, 끝으로 갈수록 아래로 처진다. 2mm = 뿌리 층이 몸체 면과 겹쳐 깜빡이지 않게
        float3 FurPositionWS(float3 positionOS, float3 smoothNormalOS, float lengthScale, float height)
        {
            float len = _FurLength * lengthScale;
            return TransformObjectToWorld(positionOS) + TransformObjectToWorldNormal(smoothNormalOS) * (height * len + 0.002) - float3(0, _FurDroop * height * height * len, 0);
        }

        // 뿌리 층(높이 0)은 안 버려진다 — 몸체를 빈틈없이 덮어 검은 선이 털 사이로 비치지 않게
        half2 FurClip(float3 fur)
        {
            half2 map = SAMPLE_TEXTURE2D(_FurMap, sampler_FurMap, fur.xy).rg;
            clip(map.r - fur.z);
            return map;
        }
        #endif

        DepthVaryings DepthVert(DepthAttributes input)
        {
            DepthVaryings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
        #if defined(_FUR)
            output.positionCS = TransformWorldToHClip(FurPositionWS(input.positionOS.xyz, input.smoothNormalOS, input.color.g, input.color.a));
            output.fur = float3(input.furUV * _FurTile, input.color.a);
        #endif
            return output;
        }

        void DepthCutout(DepthVaryings input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
        #if defined(_WALL_CUTOUT)
            WallCutoutClip(input.positionCS);
        #endif
        #if defined(_FUR)
            FurClip(input.fur);
        #endif
        }

        // 외곽선 마스크 · 헐 — 털이 아니면 공용 함수 그대로
        #if defined(_FUR)
        DepthVaryings MaskVert(DepthAttributes input) { return DepthVert(input); } // 안쪽 선 LOD 없음: 가까워도 털 사이에 선을 안 그린다
        half4 MaskFrag(DepthVaryings input) : SV_Target { DepthCutout(input); return 0; }

        OutlineVaryings HullVert(DepthAttributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            OutlineAttributes hull;
            UNITY_TRANSFER_INSTANCE_ID(input, hull);
            hull.positionOS = TransformWorldToObject(FurPositionWS(input.positionOS.xyz, input.smoothNormalOS, input.color.g, _FurOutlineHeight));
            hull.normalOS = input.normalOS;
            hull.smoothNormalOS = input.smoothNormalOS;
            OutlineVaryings output = OutlineHullVert(hull);
            if (input.color.a < 0.999) output.positionCS = float4(2, 2, 2, 1); // 맨 바깥 층 하나만
            return output;
        }
        #else
        OutlineVaryings MaskVert(OutlineAttributes input) { return OutlineInnerLineMaskVert(input); }
        half4 MaskFrag(OutlineVaryings input) : SV_Target { return OutlineFrag(input); }
        OutlineVaryings HullVert(OutlineAttributes input) { return OutlineHullVert(input); }
        #endif
        ENDHLSL

        Pass
        {
            Name "ForwardMatCapToon"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _WALL_GRADIENT
            #pragma shader_feature_local _VERTEX_COLOR
            #pragma shader_feature_local _FUR
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../APC_DayTint.hlsl"
            #include "../CreaseLine.hlsl"

            float4 _APC_ShadeDir; // 빛 쪽 방향 — 게임 Light 대신 CameraRig가 넣는다 (APC/Toon과 같음)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float3 crease : TEXCOORD2; // CreaseLine.hlsl
                half4 color : COLOR; // _VERTEX_COLOR면 알베도, 아니면 마스크
            #if defined(_WALL_GRADIENT)
                float2 wall : TEXCOORD1; // APC/MatCap과 같음
            #elif defined(_FUR)
                float2 furUV : TEXCOORD1;
                float3 smoothNormalOS : TEXCOORD3;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalVS : TEXCOORD2;
                half3 normalWS : TEXCOORD3;
            #if defined(_WALL_GRADIENT)
                float2 wall : TEXCOORD4;
            #elif defined(_FUR)
                float3 fur : TEXCOORD4; // xy 털 무늬 UV, z 층 높이
            #endif
                half3 color : TEXCOORD5;
                float3 crease : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if defined(_FUR) && !defined(_WALL_GRADIENT)
                output.positionWS = FurPositionWS(input.positionOS.xyz, input.smoothNormalOS, input.color.g, input.color.a);
                output.normalWS = SafeNormalize(output.normalWS + TransformObjectToWorldNormal(input.smoothNormalOS)); // 부드러운 노멀만 쓰면 등받이 · 앉는 자리 구분이 흐려진다
                output.fur = float3(input.furUV * _FurTile, input.color.a);
            #endif
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalVS = TransformWorldToViewDir(output.normalWS);
                output.color = input.color.rgb;
                output.crease = input.crease;
            #if defined(_WALL_GRADIENT)
                output.wall = input.wall.y > 0.5 ? float2(input.wall.x, input.wall.y - 2) // 합친 벽
                                                 : float2(output.positionWS.y - UNITY_MATRIX_M._m13, input.normalOS.y); // 조각 하나
            #endif
                return output;
            }

            // x(0~1)를 steps 단계로 반올림, 단계 경계만 softness 폭으로 잇는다 (WallCutout.hlsl 3단계 디더와 같은 식)
            half ToonQuantize(half x, half steps, half softness)
            {
                half s = x * steps;
                return (floor(s) + smoothstep(0.5h - softness - 1e-3h, 0.5h + softness + 1e-3h, frac(s))) / steps;
            }

            half Luma(half3 c) { return dot(c, half3(0.2126729h, 0.7151522h, 0.0721750h)); }

            half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
            #if defined(_WALL_CUTOUT)
                // 컷아웃 사본은 양면(WallCutout이 _Cull Off) — 뒷면은 남긴 밑동 높이 안에서만 그려 잘린 단면이 속 빈 껍데기로 안 보이게 채운다 (2026-12-15 사용자)
                if (!IS_FRONT_VFACE(face, true, false))
                {
                    clip(_WallCutoutCount > 0 && input.positionWS.y < _WallCutoutShelf.w ? 1 : -1);
                    input.normalWS = -input.normalWS;
                    input.normalVS = -input.normalVS;
                }
                WallCutoutClipAt(input.positionWS, input.positionCS.xy, false);
            #endif
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = tex.rgb * _BaseColor.rgb;
            #if defined(_VERTEX_COLOR)
                albedo *= input.color;
                half3 mask = 1.0h;
            #else
                half3 mask = input.color;
            #endif
            #if defined(_WALL_GRADIENT)
                albedo = WallGradientAlbedo(albedo, input.uv, input.wall.x, input.wall.y);
            #elif defined(_FUR)
                half2 fur = FurClip(input.fur);
                albedo *= lerp(_FurRootColor.rgb, _FurTipColor.rgb, input.fur.z) * (1.0h + (fur.g - 0.5h) * 2.0h * _FurVariation);
                mask.g *= input.fur.z; // 림은 털 끝에만
            #endif

                // 1) MatCap (노멀은 픽셀에서 정규화 — APC/MatCap과 같음)
                half3 nVS = normalize(input.normalVS);
                half3 cap = SAMPLE_TEXTURE2D(_MatCap, sampler_MatCap, nVS.xy * 0.5h + 0.5h).rgb * 2.0h;
                half3 color = albedo * lerp(1.0h, cap, _MatCapStrength * mask.r);

                // 2) MatCap 밝기 배율(0~2)을 툰 단계로
                if (_ToonSteps > 0.5h)
                {
                    half k = Luma(color) / max(Luma(albedo), 1e-3h);
                    color *= max(ToonQuantize(saturate(k * 0.5h), _ToonSteps, _ToonStepSoftness), 0.5h / _ToonSteps) * 2.0h / max(k, 1e-3h); // 0단계 = 반 단계 밝기 (0이면 어두운 틈이 완전 검정)
                }

                // 3) 툰 음영 (APC/Toon과 같은 식, 전역이 안 들어온 씬이면 고정 방향)
                float3 lightDir = any(_APC_ShadeDir.xyz) ? _APC_ShadeDir.xyz : normalize(float3(0.3, 0.8, -0.5));
                float nl = saturate(dot(normalize(input.normalWS), lightDir));
            #if defined(_FUR) && !defined(_WALL_GRADIENT)
                nl += (fur.g - 0.5h) * 0.25h; // 그늘 경계가 털 송이를 따라 갈라지게
            #endif
                half lit = smoothstep(0.5 - _ShadowSoftness, 0.5 + _ShadowSoftness, nl);
                half luma = Luma(color);
                half3 shade = (luma + _ShadowSaturation * (color - luma)) * _ShadowBrightness
                    * lerp(_ShadowWarmColor.rgb, _ShadowCoolColor.rgb, tex.a);
                color = lerp(color, lerp(shade, color, lit), _ToonStrength);

                // 4) 털 림
                half rim = PositivePow(1.0h - saturate(nVS.z), _RimPower);
                rim = lerp(rim, smoothstep(0.5h - _ShadowSoftness, 0.5h + _ShadowSoftness, rim), _ToonStrength);
                color += rim * mask.g * _RimColor.rgb;

                color = ApplyCreaseLine(color, input.crease, _CreaseColor.rgb, _CreaseWidth);

                #if defined(_SCREEN_SPACE_OCCLUSION)
                color *= GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS)).directAmbientOcclusion;
                #endif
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
            #include "../ShadowCaster.hlsl"
            ENDHLSL
        }

        // 깊이 텍스처를 쓰는 렌더러(PC)용. 컷아웃 구멍도 같이 뚫는다 (APC/MatCap과 같음)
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
            #pragma shader_feature_local _FUR
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            half DepthFrag(DepthVaryings input) : SV_Target { DepthCutout(input); return input.positionCS.z; }
            ENDHLSL
        }

        // SSAO(PC_Renderer)의 깊이 · 노멀 프리패스 (APC/Toon과 같음). 이 패스가 없으면 SSAO 노멀에서 빠진다.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthNormalsFrag
            #pragma shader_feature_local _FUR
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            half4 DepthNormalsFrag(DepthVaryings input) : SV_Target { DepthCutout(input); return half4(NormalizeNormalPerPixel(input.normalWS), 0); }
            ENDHLSL
        }

        // 아래 3개는 APC/Toon과 같다 (스텐실 규칙을 바꾸면 APC/OutlineStencil · APC/Toon도 고친다). 인스턴싱 · 컷아웃만 더함.
        Pass
        {
            Name "OutlineMask"
            Tags { "LightMode" = "OutlineMask" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            ColorMask 0
            Stencil { Ref [_StencilGroup] WriteMask 223 Comp Always Pass Replace } // 비트 32 = 캐릭터 몸 (APC/Toon ForwardToon)

            HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment MaskFrag
            #pragma shader_feature_local _FUR
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "OutlineHull"
            Tags { "LightMode" = "OutlineHull" }
            Cull Front
            ZWrite On
            ZTest LEqual
            Stencil { Ref [_StencilGroup] ReadMask 95 WriteMask 128 Comp NotEqual Pass Replace }

            HLSLPROGRAM
            #pragma vertex HullVert
            #pragma fragment OutlineFrag
            #pragma shader_feature_local _FUR
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "OutlineOuter"
            Tags { "LightMode" = "OutlineOuter" }
            Cull Front
            ZWrite On
            ZTest LEqual
            Stencil { Ref 128 ReadMask 128 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex OutlineOuterVert
            #pragma fragment OutlineOuterFrag
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            ENDHLSL
        }
    }
}
