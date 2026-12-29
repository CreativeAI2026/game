// 焦り度検証用の、当たり判定のない影の触手の見た目。黒っぽく透けた影が、蜃気楼のように揺らいで見える。
//   - 体ごしに見える奥の景色を、昇っていく熱気のように歪ませる（_CameraOpaqueTexture を読む）
//   - 輪郭をぼかし、所々を薄れさせる
//   - 少しずれて揺れる薄い像をもう1つ重ね、像がぶれて見えるようにする
// 実体がないものに見せるため、地面へ影は落とさない。
Shader "CreativeAI/PanicVerification/DecoyTentacle"
{
    Properties
    {
        [Header(Shadow Body)]
        _ShadowColor("影の色", Color) = (0.16, 0.14, 0.2, 1)
        _Opacity("影の濃さ", Range(0.0, 1.0)) = 0.9
        _EdgeFade("輪郭のぼけ（大きいほど内側までぼける）", Range(0.1, 4.0)) = 0.6
        _FadeAmount("所々が薄れる量", Range(0.0, 1.0)) = 0.3

        [Header(Mirage)]
        _WobbleAmplitude("形の揺れの大きさ（m）", Range(0.0, 1.5)) = 0.22
        _WobbleWavelength("揺れの帯の長さ（m）", Range(1.0, 12.0)) = 3
        _WobbleSpeed("揺れる速さ（回/秒）", Range(0.0, 4.0)) = 0.8
        _HazeStrength("奥の景色の歪み（m）", Range(0.0, 1.0)) = 0.12
        _GhostOffset("ぶれた像のずれ（m）", Range(0.0, 1.5)) = 0.22
        _GhostOpacity("ぶれた像の濃さ", Range(0.0, 1.0)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #pragma target 3.5
        #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
        #include "DecoyWobble.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _ShadowColor;
            float _Opacity;
            float _EdgeFade;
            float _FadeAmount;
            float _WobbleAmplitude;
            float _WobbleWavelength;
            float _WobbleSpeed;
            float _HazeStrength;
            float _GhostOffset;
            float _GhostOpacity;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float fogFactor : TEXCOORD2;
        };

        // 触手が倒れている時も体に沿って帯が並ぶよう、高さだけでなく横の位置も混ぜる
        float Along(float3 positionWS)
        {
            return positionWS.y + 0.6 * (positionWS.x + positionWS.z);
        }

        Varyings MirageVertex(Attributes input, float amplitude, float seed)
        {
            Varyings output;
            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
            float2 shimmer = DecoyShimmer(Along(positionWS), _WobbleWavelength, _WobbleSpeed, seed);
            positionWS.xz += shimmer * amplitude;
            output.positionWS = positionWS;
            output.positionCS = TransformWorldToHClip(positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.fogFactor = ComputeFogFactor(output.positionCS.z);
            return output;
        }

        // 輪郭ほど薄くなる割合（0〜1）
        half EdgeAlpha(Varyings input)
        {
            float3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            float facing = saturate(abs(dot(normalize(input.normalWS), viewWS)));
            return smoothstep(0.0, 0.6, pow(facing, _EdgeFade));
        }

        // 昇っていくむらで所々が薄い、影の濃さ（0〜1）
        half Density(Varyings input)
        {
            float3 p = input.positionWS;
            p.y -= _Time.y * 1.5;
            float noise = DecoyNoise(p * 1.4) * 0.65 + DecoyNoise(p * 3.7) * 0.35;
            return 1.0 - _FadeAmount * smoothstep(0.35, 0.75, noise);
        }

        // 立体に見える程度にだけ光を受けた影の色
        half3 ShadowBody(Varyings input)
        {
            float3 normalWS = normalize(input.normalWS);
            Light mainLight = GetMainLight();
            half3 lighting = SampleSH(normalWS)
                + mainLight.color * (0.5 * dot(normalWS, mainLight.direction) + 0.5);
            return MixFog(_ShadowColor.rgb * lighting, input.fogFactor);
        }
        ENDHLSL

        // ぶれた像。本体より先に、薄く描く
        Pass
        {
            Name "MirageGhost"
            Tags
            {
                "LightMode" = "SRPDefaultUnlit"
            }

            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex GhostVertex
            #pragma fragment GhostFragment

            Varyings GhostVertex(Attributes input)
            {
                return MirageVertex(input, _WobbleAmplitude + _GhostOffset, 2.4);
            }

            half4 GhostFragment(Varyings input) : SV_Target
            {
                return half4(ShadowBody(input), EdgeAlpha(input) * Density(input) * _GhostOpacity);
            }
            ENDHLSL
        }

        Pass
        {
            Name "MirageBody"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex BodyVertex
            #pragma fragment BodyFragment

            Varyings BodyVertex(Attributes input)
            {
                return MirageVertex(input, _WobbleAmplitude, 0.0);
            }

            half4 BodyFragment(Varyings input) : SV_Target
            {
                // 奥の景色のずれを m で決め、画面上の大きさへ直す（遠くの触手ほど歪みも小さく見えるように）
                float2 shimmer = DecoyShimmer(Along(input.positionWS), 0.9, _WobbleSpeed * 1.5, 1.3);
                float depth = max(LinearEyeDepth(input.positionWS, UNITY_MATRIX_V), 0.1);
                float2 metersToUV = 0.5 * abs(float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11)) / depth;
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS)
                    + shimmer * _HazeStrength * metersToUV;
                half3 background = SampleSceneColor(uv);

                half3 color = lerp(background, ShadowBody(input), Density(input) * _Opacity);
                // 歪んだ景色も輪郭へ向けて元の景色へなじませ、切り抜いた板に見えないようにする
                return half4(color, EdgeAlpha(input));
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
