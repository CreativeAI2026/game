// 体の、攻撃が当たった（通り抜けた）所に広がる、空間が揺らぐ波紋（TBoss の幻影・クラゲのすり抜け）。パーティクルの板に使う。
// 板の下の画面（_CameraOpaqueTexture）を、輪の形にずらして描き直す。輪の広がりは板の大きさ（Size over Lifetime）、
// 揺れの強さは頂点カラーの a（Color over Lifetime）で決める。描き直すのは輪の所だけで（外は透明）、四角い輪郭は見えない。
// 画面のコピーは縮小されていて少しぼけるため、輪の外まで描き直さない。黒い霧などの半透明より先に描く（Transparent-1）。
Shader "CreativeAI/Combat/IllusionHitRipple"
{
    Properties
    {
        _Distortion("ずらす量（画面の幅に対する割合）", Range(0.0, 0.05)) = 0.012
        _RingRadius("輪の位置（板の半径に対する割合）", Range(0.1, 0.95)) = 0.62
        _RingWidth("輪の幅（板の半径に対する割合）", Range(0.05, 0.9)) = 0.32
        _RingWaves("輪の中の波の数", Range(0.5, 6.0)) = 1.5
        _ChromaticSplit("色のずれ（赤と青のずらし方の差）", Range(0.0, 1.0)) = 0.1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-1"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "ForwardUnlit"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Distortion;
                float _RingRadius;
                float _RingWidth;
                float _RingWaves;
                float _ChromaticSplit;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 fromCenter = input.uv * 2.0 - 1.0;
                float radius01 = length(fromCenter);
                float2 direction = radius01 > 1e-4 ? fromCenter / radius01 : float2(0.0, 0.0);

                // 輪の中だけを、外へ押し出す→内へ引き込む波にする（輪の端と板の外周では 0）
                float ringOffset = (radius01 - _RingRadius) / max(_RingWidth, 1e-3);
                float window = saturate(1.0 - abs(ringOffset));
                window *= window * (3.0 - 2.0 * window);
                window *= saturate((1.0 - radius01) * 8.0);
                float wave = sin(ringOffset * PI * _RingWaves);
                float strength = wave * window * input.color.a * _Distortion;

                // 画面の縦横比に合わせ、ずれの向きを板の上の向きに揃える
                float2 offset = direction * strength * float2(1.0, _ScreenParams.x / _ScreenParams.y);
                float2 screenUV = input.screenPos.xy / input.screenPos.w;

                half3 color;
                color.r = SampleSceneColor(screenUV + offset * (1.0 + _ChromaticSplit)).r;
                color.g = SampleSceneColor(screenUV + offset).g;
                color.b = SampleSceneColor(screenUV + offset * (1.0 - _ChromaticSplit)).b;
                return half4(color, window * saturate(input.color.a * 4.0));
            }
            ENDHLSL
        }
    }
}
