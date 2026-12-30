#ifndef DECOY_WOBBLE_INCLUDED
#define DECOY_WOBBLE_INCLUDED

// 影の触手とポータルを、蜃気楼のように揺らすための共通の計算。

float DecoyHash(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float DecoyNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(
        lerp(lerp(DecoyHash(i), DecoyHash(i + float3(1, 0, 0)), f.x),
             lerp(DecoyHash(i + float3(0, 1, 0)), DecoyHash(i + float3(1, 1, 0)), f.x), f.y),
        lerp(lerp(DecoyHash(i + float3(0, 0, 1)), DecoyHash(i + float3(1, 0, 1)), f.x),
             lerp(DecoyHash(i + float3(0, 1, 1)), DecoyHash(i + float3(1, 1, 1)), f.x), f.y),
        f.z);
}

// 横に並ぶ帯ごとに左右へずれる揺れ（約 -1〜1）。熱い空気の揺らぎに見えるよう、帯は上へ昇っていく。
// along: 帯が並ぶ向きの位置（m）、seed: 像ごとに揺れをずらす値
float2 DecoyShimmer(float along, float wavelength, float speed, float seed)
{
    float phase = along * (TWO_PI / max(wavelength, 0.01));
    float time = _Time.y * speed * TWO_PI;
    // 周期の違う波を重ね、規則正しい往復に見えないようにする
    return float2(
        sin(phase - time + seed) + 0.5 * sin(phase * 2.3 - time * 1.7 + seed * 2.1),
        cos(phase * 1.2 - time * 0.8 + seed) + 0.5 * sin(phase * 1.9 - time * 1.4 + seed)) / 1.5;
}

#endif
