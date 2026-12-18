#ifndef KURAGE_ENERGY_SURFACE_INCLUDED
#define KURAGE_ENERGY_SURFACE_INCLUDED

// クラゲのバリアの球とエネルギーボールの表面。球メッシュ（原点が中心）に貼る前提。
// 表面を、ゆがませたノイズの等高線でできた細い光の縞が流れてうごめく。縁はやわらかい光と細く鋭い光の2層で光らせる。
// 正面は縞だけが光るので、球の中（クラゲ本体・弾）が透けて見える。芯の光（CoreAmount）を上げると弾のように中まで光る。
// ノイズは Blender の移植（BlenderNoiseGradient.hlsl）を使い回す。
#include "Assets/_Project/Art/Characters/KurageBoss/Shaders/BlenderNoiseGradient.hlsl"

// 流れのゆがみに使う fBM のオクターブ数。3 で縞の曲がりに十分な細かさが出る。増やすと負荷だけが増える。
#define KURAGE_ENERGY_OCTAVES 3

float KurageEnergyFbm(float3 p)
{
    float sum = 0.0;
    float amp = 1.0;
    float maxamp = 0.0;
    [unroll]
    for (int i = 0; i < KURAGE_ENERGY_OCTAVES; i++)
    {
        sum += BlenderSignedNoise(p) * amp;
        maxamp += amp;
        amp *= 0.5;
        p *= 2.0;
    }
    return sum / maxamp;
}

// ObjectPosition: 頂点の位置（オブジェクト空間）。球の向き＝法線として使う。
void KurageEnergySurface_float(float3 ObjectPosition, float Time,
    float FlowScale, float FlowSpeed, float WarpStrength, float BandFrequency, float BandSharpness,
    float BandIntensity, float SoftRimPower, float SoftRimIntensity, float SharpRimPower, float SharpRimIntensity,
    float CoreAmount, float Flicker,
    float4 BandColor, float4 SoftRimColor, float4 SharpRimColor,
    out float3 Color, out float Alpha)
{
    float3 positionWS = TransformObjectToWorld(ObjectPosition);
    float3 normalWS = normalize(TransformObjectToWorldDir(ObjectPosition));
    float3 viewWS = normalize(_WorldSpaceCameraPos - positionWS);
    float facing = saturate(abs(dot(normalWS, viewWS)));
    float edge = 1.0 - facing;

    // 縞の元になる値を、時間で動く2段のゆがみで曲げる（流体がうねるように見せる）
    float3 p = normalize(ObjectPosition) * FlowScale;
    float t = Time * FlowSpeed;
    float3 warp1 = float3(
        KurageEnergyFbm(p + float3(0.0, t, 1.7)),
        KurageEnergyFbm(p + float3(5.2, 1.3, -t)),
        KurageEnergyFbm(p + float3(t, 9.2, 2.8)));
    float3 q = p + warp1 * WarpStrength;
    float3 warp2 = float3(
        KurageEnergyFbm(q + float3(1.7, -t * 0.7, 9.2)),
        KurageEnergyFbm(q + float3(8.3, 2.8, t * 0.7)),
        KurageEnergyFbm(q + float3(-t * 0.7, 4.1, 3.3)));
    float field = KurageEnergyFbm(q + warp2 * WarpStrength);

    // 等高線を細い光の線にする。sin の山だけを鋭くする
    float band = pow(saturate(0.5 + 0.5 * sin(field * BandFrequency * 6.2831853)), BandSharpness);
    // 縞の濃淡にむらを付け、全面が同じ明るさの網目に見えないようにする
    float patch = saturate(0.55 + 0.9 * KurageEnergyFbm(p * 0.6 + float3(t * 0.3, -t * 0.2, 0.0)));

    float softRim = pow(edge, SoftRimPower) * SoftRimIntensity;
    float sharpRim = pow(edge, SharpRimPower) * SharpRimIntensity;
    float core = pow(facing, 1.5) * CoreAmount;
    // 縞は縁に近いほど重なって見えるので少し強め、正面は弱めにして中を透かす
    float bandAmount = band * patch * BandIntensity * (0.45 + 0.8 * edge + core);

    // ちらつき。2つの速さの sin を重ねて、規則的な点滅に見えないようにする
    float flicker = 1.0 + Flicker * (0.6 * sin(Time * 37.0) + 0.4 * sin(Time * 23.0 + 1.3));

    float3 rgb = BandColor.rgb * (bandAmount + core)
        + SoftRimColor.rgb * softRim
        + SharpRimColor.rgb * sharpRim;
    Color = rgb * flicker;
    // 加算で描くので Alpha は 1 のまま（明るさは Color が持つ）
    Alpha = 1.0;
}

#endif
