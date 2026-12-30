// クラゲの頭上のわっかが、光の粒にほどけて溶けるように消える／粒から形づくられる時の見た目。
// 消えていない所は URP Lit（Kurage_Halo と同じ半透明・スペキュラを残す合成）と同じ計算で描き、
// 立ちのぼる模様のノイズで少しずつ欠けさせ、欠ける縁だけをわっかの色で光らせる。
// 消える・現れる間だけ KurageBossHaloDissolveLook がわっかのマテリアルをこれに差し替え、_Dissolve を動かす。
// 影は落とさない（欠ける形を影に映すより、消える間だけ影が無い方が目立たないため）。
Shader "CreativeAI/KurageBoss/HaloDissolve"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        [HDR] _EmissionColor("Emission Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}
        _Cull("Cull", Float) = 2.0

        [Header(Dissolve)]
        _Dissolve("消えた割合（0: 全部ある, 1: 全部消えた）", Range(0.0, 1.0)) = 0
        _DissolveNoiseScale("欠け方の模様の細かさ（1m あたり）", Float) = 2.5
        _DissolveRiseSpeed("模様が立ちのぼる速さ（m/秒）", Float) = 0.6
        _DissolveEdgeWidth("光る縁の幅（ノイズの値の幅）", Range(0.01, 0.4)) = 0.12
        [HDR] _DissolveEdgeColor("光る縁の色", Color) = (1, 0.78, 0.82, 1)

        // URP Lit の半透明（スペキュラを残す）と同じ合成
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 10.0
        [HideInInspector] _ZWrite("__zw", Float) = 0.0
        [HideInInspector] _Surface("__surface", Float) = 1.0

        // URP Lit の処理が参照するが、このわっかでは変えない値
        [HideInInspector] _WorkflowMode("WorkflowMode", Float) = 1.0
        [HideInInspector] _Cutoff("Alpha Cutoff", Float) = 0.5
        [HideInInspector] _BumpScale("Normal Scale", Float) = 1.0
        [HideInInspector] _BumpMap("Normal Map", 2D) = "bump" {}
        [HideInInspector] _OcclusionStrength("Occlusion Strength", Float) = 1.0
        [HideInInspector] _OcclusionMap("Occlusion", 2D) = "white" {}
        [HideInInspector] _MetallicGlossMap("Metallic", 2D) = "white" {}
        [HideInInspector] _SpecGlossMap("Specular", 2D) = "white" {}
        [HideInInspector] _Parallax("Parallax", Float) = 0.005
        [HideInInspector] _ParallaxMap("Height Map", 2D) = "black" {}
        [HideInInspector] _DetailMask("Detail Mask", 2D) = "white" {}
        [HideInInspector] _DetailAlbedoMapScale("Detail Albedo Scale", Float) = 1.0
        [HideInInspector] _DetailAlbedoMap("Detail Albedo x2", 2D) = "linearGrey" {}
        [HideInInspector] _DetailNormalMapScale("Detail Normal Scale", Float) = 1.0
        [HideInInspector] _DetailNormalMap("Detail Normal Map", 2D) = "bump" {}
        [HideInInspector] _ClearCoatMask("_ClearCoatMask", Float) = 0.0
        [HideInInspector] _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Blend[_SrcBlend][_DstBlend]
            ZWrite[_ZWrite]
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0

            #pragma vertex LitPassVertex
            #pragma fragment HaloDissolveFragment

            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _ALPHAPREMULTIPLY_ON
            #pragma shader_feature_local_fragment _EMISSION

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            float _Dissolve;
            float _DissolveNoiseScale;
            float _DissolveRiseSpeed;
            float _DissolveEdgeWidth;
            half4 _DissolveEdgeColor;

            float HaloHash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float HaloValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(lerp(HaloHash(i), HaloHash(i + float3(1, 0, 0)), f.x),
                         lerp(HaloHash(i + float3(0, 1, 0)), HaloHash(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(HaloHash(i + float3(0, 0, 1)), HaloHash(i + float3(1, 0, 1)), f.x),
                         lerp(HaloHash(i + float3(0, 1, 1)), HaloHash(i + float3(1, 1, 1)), f.x), f.y),
                    f.z);
            }

            // 0〜1 の模様。わっかと一緒に動くよう、わっかの原点からの位置で取る（わっかは動きながら消えることがある）
            float HaloDissolvePattern(float3 positionWS)
            {
                float3 origin = UNITY_MATRIX_M._m03_m13_m23;
                float3 p = (positionWS - origin) * _DissolveNoiseScale;
                p.y -= _Time.y * _DissolveRiseSpeed * _DissolveNoiseScale;
                return HaloValueNoise(p) * 0.65 + HaloValueNoise(p * 2.3 + 7.1) * 0.35;
            }

            void HaloDissolveFragment(
                Varyings input
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // 縁の幅のぶん余らせ、_Dissolve が 0 で全部残り、1 で縁まで全部消えるようにする
                float threshold = _Dissolve * (1.0 + _DissolveEdgeWidth);
                float remain = HaloDissolvePattern(input.positionWS) - threshold;
                clip(remain);
                half edge = _Dissolve > 0.0001 ? 1.0 - saturate(remain / _DissolveEdgeWidth) : 0.0;

                SurfaceData surfaceData;
                InitializeStandardLitSurfaceData(input.uv, surfaceData);

                InputData inputData;
                InitializeInputData(input, surfaceData.normalTS, inputData);
                SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));
                InitializeBakedGIData(input, inputData);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                // 欠ける縁は、わっか自身の色の光が粒へほどけていく所なので不透明寄りに光らせる
                half glow = edge * edge;
                color.rgb += _DissolveEdgeColor.rgb * glow;
                color.a = saturate(color.a + glow * _DissolveEdgeColor.a);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent(_Surface));

                outColor = color;
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
