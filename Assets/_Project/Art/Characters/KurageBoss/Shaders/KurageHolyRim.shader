// クラゲボスの「神々しい光」を球などの立体メッシュに描く加算合成のシェーダー。的当ての的(KurageShootingTarget)が使う。
// 視線と面の向きの角度から明るさを決める:
//   縁の光   … 視線に対して斜めの面ほど明るい。輪郭だけが光り、正面は透けて中が見える「殻」になる
//   中心の光 … 視線に正対する面ほど明るい。輪郭へ向かって薄れる、立体の光の玉になる
// 両方の量をマテリアルで決めるので、殻(縁だけ)と芯(中心だけ)を同じシェーダーで作り分けられる。
// 「粒の色を掛ける」をオンにすると、パーティクルのメッシュ描画で粒ごとの色と透明度（消え方）が効く。
// 既定の Volume はブルーム無し・トーンマッピング無しなので、HDR で光らせる前提にしない。
// 「描く面」を裏だけ・両面にすると、カメラが包まれる大きな球（爆発のドーム・白飛び）を内側からも見せられる。
// 裏面では視線と面の向きが逆になるので、正対の度合いは 0（縁の光だけが一様に乗る）として扱う。
// 「奥行きの比べ方」を Always にすると床や壁に隠れず画面全体に乗る（爆発の白飛び用）。
// 「UV で薄れさせる」をオンにすると、メッシュの UV の v が 1 の所ほど明るく、0 へ向かって薄れる（光の幕の上端を溶かす等）。
// パーティクルでは頂点ストリームに UV を入れる。メッシュの頂点色はパーティクルでは粒の色と混ざって正しく効かないため UV を使う。
Shader "CreativeAI/KurageHolyRim"
{
    Properties
    {
        _Color ("色", Color) = (1, 0.96, 0.9, 1)
        _Intensity ("強度", Float) = 1

        [Header(Rim)]
        _RimAmount ("縁の光の強さ", Float) = 0.6
        _RimPower ("縁の絞り（大きいほど輪郭だけが光る）", Float) = 3

        [Header(Center)]
        _CenterAmount ("中心の光の強さ", Float) = 0
        _CenterPower ("中心の絞り（大きいほど中心へ小さくまとまる）", Float) = 2

        [Header(Particle)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("描く面（Back=表だけ / Front=裏だけ / Off=両面）", Float) = 2
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("奥行きの比べ方（LessEqual=隠れる / Always=常に手前）", Float) = 4
        [Toggle(_USE_VERTEX_COLOR)] _UseVertexColor ("粒の色を掛ける（パーティクルの頂点ストリームに Color を入れる）", Float) = 0
        [Toggle(_UV_FADE)] _UseUvFade ("UV で薄れさせる（v=1 が最も明るい）", Float) = 0
        _UvFadePower ("UV の薄れ方の絞り（大きいほど v=1 の近くだけが明るい）", Float) = 1
        _UvFadeMin ("UV で薄れた先の明るさ（0〜1）", Float) = 0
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
            Name "HolyRim"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _USE_VERTEX_COLOR
            #pragma shader_feature_local _UV_FADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _RimAmount;
                half _RimPower;
                half _CenterAmount;
                half _CenterPower;
                half _UvFadePower;
                half _UvFadeMin;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            #if defined(_USE_VERTEX_COLOR)
                half4 color : COLOR;
            #endif
            #if defined(_UV_FADE)
                float2 uv : TEXCOORD0;
            #endif
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
            #if defined(_UV_FADE)
                half fade : TEXCOORD2;
            #endif
            #if defined(_USE_VERTEX_COLOR)
                half4 color : COLOR;
            #endif
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(positionWS);
            #if defined(_USE_VERTEX_COLOR)
                output.color = input.color;
            #endif
            #if defined(_UV_FADE)
                output.fade = lerp(_UvFadeMin, 1.0, pow(saturate(input.uv.y), _UvFadePower));
            #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half facing = saturate(dot(normalize(input.normalWS), normalize(input.viewDirWS)));
                half rim = pow(1.0 - facing, _RimPower) * _RimAmount;
                half center = pow(facing, _CenterPower) * _CenterAmount;
                half3 rgb = _Color.rgb * (_Intensity * (rim + center));
            #if defined(_USE_VERTEX_COLOR)
                // 加算合成なので、透明度は明るさに掛けて消えていく形にする
                rgb *= input.color.rgb * input.color.a;
            #endif
            #if defined(_UV_FADE)
                rgb *= input.fade;
            #endif
                return half4(rgb, 0.0);
            }
            ENDHLSL
        }
    }
}
