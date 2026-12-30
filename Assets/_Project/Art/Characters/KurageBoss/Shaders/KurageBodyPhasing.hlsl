#ifndef KURAGE_BODY_PHASING_INCLUDED
#define KURAGE_BODY_PHASING_INCLUDED

// クラゲの体（KurageNoiseGradient）の、的当ての構えで実体を失っている間の見た目。
//   - 体を薄くする（_KurageBodyFade）
//   - 矢が通り抜けた所に、霧のようにふちが崩れた穴を開ける（IllusionBodyHole.hlsl の穴をそのまま使う）
// どちらの値も KurageBossBodyPhasing が MaterialPropertyBlock で渡す。マテリアルには持たせない
// （渡していない間は 0 になり、普段の見た目のまま穴も開かない）。
#include "Assets/_Project/Art/Combat/Shaders/IllusionBodyHole.hlsl"

float _KurageBodyFade; // 体を薄くする割合（0: 普段、1: 見えない）

void KurageBodyPhasing_float(
    float3 PositionWS,
    float3 BaseColor,
    float3 Emission,
    float Alpha,
    out float3 BaseColorOut,
    out float3 EmissionOut,
    out float AlphaOut)
{
    half edge = IllusionHoleClip(PositionWS);
    BaseColorOut = IllusionHoleTintEdge(BaseColor, edge);
    // ふちは光らせる（溜めの光と同じ系統に見せるため、ふちの色を発光にも乗せる）
    EmissionOut = IllusionHoleTintEdge(Emission, edge);
    AlphaOut = Alpha * (1.0 - saturate(_KurageBodyFade));
}

#endif
