#ifndef ILLUSION_BODY_HOLE_INCLUDED
#define ILLUSION_BODY_HOLE_INCLUDED

// 体の、攻撃が当たった（通り抜けた）所に開く、霧のようにふちが崩れた穴。
// 穴の中心と半径は、体を動かす側（TBossSmokeFade・KurageBossBodyPhasing）が描画ごとに MaterialPropertyBlock で渡す（半径 0 なら穴なし）。
// LitInput.hlsl の UnityPerMaterial に足せないため、穴の値は CBUFFER の外に置く（SRP Batcher の対象外になるが、穴を開ける体は数体だけなので許容）。
float4 _IllusionHole;      // xyz: 穴の中心（ワールド）、w: 画面から見た穴の半径（m）
float _HoleNoiseScale;     // ふちの崩れの細かさ（1m あたりの模様の数）
float _HoleNoiseAmount;    // ふちの崩れの深さ（m）。穴が小さくなると、崩れが穴より大きくなって霧の粒のように散って閉じる
float _HoleRiseSpeed;      // 崩れの模様が立ちのぼる速さ（m/秒）。霧が流れるように見せる
float _HoleEdgeWidth;      // ふちを霧の色に染める幅（m）
half4 _HoleEdgeColor;      // ふちの霧の色（a: 染める強さ）

float IllusionHoleHash(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float IllusionHoleValueNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * (3.0 - 2.0 * f);
    return lerp(
        lerp(
            lerp(IllusionHoleHash(i + float3(0, 0, 0)), IllusionHoleHash(i + float3(1, 0, 0)), u.x),
            lerp(IllusionHoleHash(i + float3(0, 1, 0)), IllusionHoleHash(i + float3(1, 1, 0)), u.x),
            u.y),
        lerp(
            lerp(IllusionHoleHash(i + float3(0, 0, 1)), IllusionHoleHash(i + float3(1, 0, 1)), u.x),
            lerp(IllusionHoleHash(i + float3(0, 1, 1)), IllusionHoleHash(i + float3(1, 1, 1)), u.x),
            u.y),
        u.z);
}

// 大小の模様を重ねて、ちぎれた霧のような形にする（0〜1）
float IllusionHoleFbm(float3 p)
{
    float value = IllusionHoleValueNoise(p) * 0.5;
    value += IllusionHoleValueNoise(p * 2.03 + 17.1) * 0.3;
    value += IllusionHoleValueNoise(p * 4.11 + 31.7) * 0.2;
    return value;
}

// 穴の中を描かない（clip）。戻り値はふちからの離れ具合（0 = ふちぎりぎり、1 = 穴の影響なし）
// 穴は「カメラから穴の中心を通る筒」にする。当たった位置は当たり判定（体より太いカプセル）の表面で、
// 体の表面から離れていることがあるため、球だと体に届かない。筒なら、どこから殴っても画面上で丸く向こうが透ける。
half IllusionHoleClip(float3 positionWS)
{
    if (_IllusionHole.w <= 0.0)
        return 1.0;

    float3 axis = normalize(_IllusionHole.xyz - _WorldSpaceCameraPos);
    float3 fromCenter = positionWS - _IllusionHole.xyz;
    float distanceFromAxis = length(fromCenter - axis * dot(fromCenter, axis));
    float3 noisePosition = positionWS * _HoleNoiseScale + float3(0.0, -_Time.y * _HoleRiseSpeed * _HoleNoiseScale, 0.0);
    float shape = distanceFromAxis - _IllusionHole.w + (IllusionHoleFbm(noisePosition) - 0.5) * 2.0 * _HoleNoiseAmount;
    clip(shape);
    return saturate(shape / max(_HoleEdgeWidth, 1e-3));
}

// ふちを霧の色へ寄せる
half3 IllusionHoleTintEdge(half3 color, half edge)
{
    return lerp(color, _HoleEdgeColor.rgb, (1.0 - edge) * _HoleEdgeColor.a);
}

#endif
