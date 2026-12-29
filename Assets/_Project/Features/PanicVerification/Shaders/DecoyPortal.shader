// 焦り度検証用の、影の触手が出てくるポータル。本物（GalaxyPortal）と同じ渦を、黒っぽく透けた影にして蜃気楼のように揺らす。
// 突き出す前の予告の間に見分けられるよう、触手だけでなくポータルも同じ見た目にする。
Shader "CreativeAI/PanicVerification/DecoyPortal"
{
    Properties
    {
        _ArmCount("ArmCount", Float) = 1
        _Twist("Twist", Float) = 1
        _RotationSpeed("RotationSpeed", Float) = 1
        _NebulaScale("NebulaScale", Float) = 1
        _StarDensity("StarDensity", Float) = 1
        _CoreSize("CoreSize", Float) = 1
        _RimWidth("RimWidth", Float) = 1
        _EdgeSoftness("EdgeSoftness", Float) = 1
        _SpaceColor("SpaceColor", Color) = (1,1,1,1)
        [HDR] _NebulaColor("NebulaColor", Color) = (1,1,1,1)
        [HDR] _ArmColor("ArmColor", Color) = (1,1,1,1)
        [HDR] _CoreColor("CoreColor", Color) = (1,1,1,1)
        [HDR] _StarColor("StarColor", Color) = (1,1,1,1)
        [HDR] _RimColor("RimColor", Color) = (1,1,1,1)

        [Header(Shadow)]
        _Darken("渦の明るさ（本物を 1 とした割合）", Range(0.0, 1.0)) = 0.28
        _Opacity("濃さ", Range(0.0, 1.0)) = 0.95
        _EdgeFade("縁のぼけの幅（円の半径に対する割合）", Range(0.01, 1.0)) = 0.16
        _FadeAmount("所々が薄れる量", Range(0.0, 1.0)) = 0.3

        [Header(Mirage)]
        _PortalWobble("揺れの大きさ（円の半径に対する割合）", Range(0.0, 0.4)) = 0.09
        _PortalWobbleSpeed("揺れる速さ（回/秒）", Range(0.0, 4.0)) = 0.8
        _GhostOffset("ぶれた像のずれ（円の半径に対する割合）", Range(0.0, 0.5)) = 0.14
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

        Pass
        {
            Name "ForwardUnlit"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex Vertex
            #pragma fragment Fragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/Art/Characters/KurageBoss/Shaders/GalaxyPortal.hlsl"
            #include "DecoyWobble.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _ArmCount;
                float _Twist;
                float _RotationSpeed;
                float _NebulaScale;
                float _StarDensity;
                float _CoreSize;
                float _RimWidth;
                float _EdgeSoftness;
                float4 _SpaceColor;
                float4 _NebulaColor;
                float4 _ArmColor;
                float4 _CoreColor;
                float4 _StarColor;
                float4 _RimColor;
                float _Darken;
                float _Opacity;
                float _EdgeFade;
                float _FadeAmount;
                float _PortalWobble;
                float _PortalWobbleSpeed;
                float _GhostOffset;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // 揺れた像1つぶんの色（rgb）と濃さ（a）
            float4 MirageImage(float2 p, float seed)
            {
                p += DecoyShimmer(p.y, 0.9, _PortalWobbleSpeed, seed) * _PortalWobble;

                float3 color;
                float alpha;
                GalaxyPortal_float(p * 0.5 + 0.5, _Time.y,
                    _ArmCount, _Twist, _RotationSpeed, _NebulaScale, _StarDensity,
                    _CoreSize, _RimWidth, _EdgeSoftness,
                    _SpaceColor, _NebulaColor, _ArmColor, _CoreColor, _StarColor, _RimColor,
                    color, alpha);
                return float4(color, alpha * smoothstep(0.0, _EdgeFade, 1.0 - length(p)));
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // 揺れた像が円盤の端で切れないよう、揺れとずれのぶんだけ全体を内側へ縮めておく
                float2 p = (input.uv * 2.0 - 1.0) * (1.0 + _PortalWobble + _GhostOffset);
                float drift = _Time.y * _PortalWobbleSpeed;
                float2 ghost = float2(cos(drift), sin(drift * 1.3)) * _GhostOffset;
                float4 a = MirageImage(p, 0.0);
                float4 b = MirageImage(p + ghost, 2.4);

                // 2つの像を重ね、ぶれて見えるようにする
                float weight = a.a * 0.65 + b.a * 0.35;
                float3 color = (a.rgb * a.a * 0.65 + b.rgb * b.a * 0.35) / max(weight, 1e-3);
                float noise = DecoyNoise(float3(p * 2.5, _Time.y * 0.8));
                float alpha = weight * _Opacity * (1.0 - _FadeAmount * smoothstep(0.35, 0.75, noise));
                return half4(MixFog(color * _Darken, input.fogFactor), alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
