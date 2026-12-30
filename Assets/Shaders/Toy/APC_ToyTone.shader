// 전체 맵 장난감 재질: APC/PropTone과 같은 언릿 3톤에 월드 좌표 무늬(ToySurface.hlsl — 퍼즐 매트 · 원목 · 레고 · 클레이)를 얹는다.
// 톤 · 컷아웃 규칙은 APC/PropTone을 따른다. 고치면 두 파일을 같이 고친다. WallCutout.cs 셰이더 이름 목록에 있어야 한다.
Shader "APC/ToyTone"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [Header(Toy)]
        [Enum(Sponge, 0, Wood, 1, Lego, 2, Clay, 3)] _ToyKind("Kind", Float) = 0
        _ToyScale("Scale (m, Sponge = piece size)", Float) = 1
        _ToyStrength("Strength", Range(0, 1)) = 1
        [Header(Puzzle floor (Sponge))]
        _PieceA("Piece A (random)", Color) = (0.647, 0.722, 0.286, 1)
        _PieceB("Piece B (random)", Color) = (0.471, 0.631, 0.361, 1)
        _PieceC("Piece C (random)", Color) = (0.643, 0.729, 0.306, 1)
        [NoScaleOffset] _PieceMap("Piece Map (far)", 2D) = "black" {}
        [Header(Tone)]
        _TopTint("Lit Tint", Color) = (1, 1, 1, 1)
        _SideTint("Side Tint", Color) = (0.92, 0.88, 0.87, 1)
        _DarkTint("Dark Tint", Color) = (0.73, 0.69, 0.76, 1)
        _TopThreshold("Lit Threshold", Range(-1, 1)) = 0.68
        _DarkThreshold("Dark Threshold", Range(-1, 1)) = 0.44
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
            half4 _BaseColor, _TopTint, _SideTint, _DarkTint;
            half4 _PieceA, _PieceB, _PieceC;
            half _TopThreshold, _DarkThreshold;
            float _ToyKind, _ToyScale, _ToyStrength;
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
            Name "ToyTone"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _WALL_CUTOUT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "../APC_DayTint.hlsl"
            #include "ToySurface.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_PieceMap);
            SAMPLER(sampler_PieceMap);
            float4 _APC_ShadeDir; // 빛 쪽 방향 (월드). CameraRig가 넣는다

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half4 piece : TEXCOORD3; // 퍼즐 바닥: RGBA 중 하나만 1 = 한 벌(2 × 2)의 몇 번째 조각인지, 모두 0 = 멀리용 판이라 _PieceMap에서 읽는다
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = CurvedHClip(output.positionWS);
                // 퍼즐 받침 판(네 색이 모두 0.2)은 윗면 1mm 아래라, 휘면 정점 간격 차이만큼 위로 비친다 → 그만큼 뒤로 (m = 세기 × 3, 정점 간격 2.2m 기준)
                if (_ToyKind < 0.5 && min(min(input.color.r, input.color.g), min(input.color.b, input.color.a)) > 0.1 && input.color.r < 0.5)
                    output.positionCS = CurvedPushBack(output.positionCS, output.positionWS, _CurvedCenter.w * 3);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.piece = input.color;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            // 한 벌(2 × 2)의 slot번째 조각 가운데 이 자리에서 가장 가까운 것의 색 — 돌기가 옆 칸으로 나가도 같은 조각은 같은 색
            half3 PieceColor(float2 puzzleUV, float2 slot)
            {
                float2 cell = slot + 2 * round((puzzleUV - slot - 0.5) * 0.5);
                float pick = ToyHash(cell) * 3;
                return pick < 1 ? _PieceA.rgb : pick < 2 ? _PieceB.rgb : _PieceC.rgb;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                PropCutout(input.positionWS, input.positionCS.xy, front);

                float3 toLight = dot(_APC_ShadeDir.xyz, _APC_ShadeDir.xyz) > 0.01 ? _APC_ShadeDir.xyz : _LightDir.xyz;
                float3 normalWS = normalize(input.normalWS);
                half4 piece = input.piece;
                half filled = dot(piece, 1);
                if (_ToyKind < 0.5 && filled > 0.01 && filled < 0.9) // 퍼즐 홈(폭 = 퍼즐의 2%): 한 픽셀보다 가늘어지면 점선처럼 깜빡여 서서히 지운다
                {
                    half show = (half)saturate(2 - ToyPixel(input.positionWS.xz) / (0.01 * _ToyScale));
                    piece *= lerp(1 / filled, 1, show);
                    normalWS = normalize(lerp(float3(0, 1, 0), normalWS, show));
                }
                float facing = dot(normalWS, normalize(toLight));
                float pixel = max(fwidth(facing), 1e-4); // 경계 1픽셀만 부드럽게 (MSAA가 꺼져 있어 계단 방지)
                half3 tone = lerp(_DarkTint.rgb, _SideTint.rgb, (half)saturate((facing - _DarkThreshold) / pixel + 0.5));
                tone = lerp(tone, _TopTint.rgb, (half)saturate((facing - _TopThreshold) / pixel + 0.5));

                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                float2 puzzleUV = (input.positionWS.xz + 18) / _ToyScale; // 1 = 퍼즐 하나. 경계 = 6m + 8m × n, 가장 큰 땅 모서리에서 시작한다 (PuzzleFloorBuilder와 같게)
                float2 mapDx = ddx(puzzleUV) * 0.5, mapDy = ddy(puzzleUV) * 0.5;
                half3 puzzle = 0;
                if (_ToyKind < 0.5)
                {
                    if (filled <= 0.01) piece = SAMPLE_TEXTURE2D_GRAD(_PieceMap, sampler_PieceMap, puzzleUV * 0.5, mapDx, mapDy);
                    puzzle = piece.r * PieceColor(puzzleUV, float2(0, 0)) + piece.g * PieceColor(puzzleUV, float2(1, 0))
                           + piece.b * PieceColor(puzzleUV, float2(0, 1)) + piece.a * PieceColor(puzzleUV, float2(1, 1));
                }
                float3 toy;
                ToySurface_float(color, puzzle, input.positionWS, normalWS, _ToyKind, _ToyScale, _ToyStrength, toy);
                color = (half3)toy * tone;
                return half4(ApplyDayTint(color, input.positionWS), 1);
            }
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
                output.positionCS = CurvedHClip(output.positionWS);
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
                output.positionCS = CurvedHClip(output.positionWS);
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
