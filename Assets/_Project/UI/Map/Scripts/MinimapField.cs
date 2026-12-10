using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// ミニマップの距離フィールドテクスチャの決まり事(焼き込みとシェーダーで揃える値)。
    /// R = 床と階段、G = 壁、A = 階段の符号付き距離(内側が正)、B = 線の芯までの距離。
    /// 角が丸まらないよう、距離はチェビシェフ距離で測る。
    /// </summary>
    public static class MinimapField
    {
        /// <summary>線の種類。ID 画像の値と同じ。</summary>
        public enum LineKind : byte
        {
            /// <summary>線が無い。</summary>
            None = 0,

            /// <summary>壁が床に面する縁。</summary>
            WallEdge = 1,

            /// <summary>柵。</summary>
            Fence = 2,

            /// <summary>ガラス・格子。</summary>
            Glass = 3,

            /// <summary>扉。</summary>
            Door = 4,
        }

        /// <summary>距離を保てる範囲(u)。これ以上遠い所は端に丸める。</summary>
        public const float Spread = 2f;

        /// <summary>焼き込みの解像度(1u あたりのテクセル数)。</summary>
        public const float TexelsPerUnit = 2.5f;

        /// <summary>線の太さ(u)。</summary>
        public static float LineWidth(LineKind kind) =>
            kind switch
            {
                LineKind.WallEdge => 0.6f,
                LineKind.Fence => 0.5f,
                LineKind.Glass => 0.7f,
                LineKind.Door => 1.4f,
                _ => 0f,
            };

        /// <summary>図形のある範囲に縁取りの余白を足した、テクスチャが覆う範囲。</summary>
        public static Rect FieldRect(Rect bounds) =>
            new(
                bounds.xMin - Spread,
                bounds.yMin - Spread,
                bounds.width + Spread * 2f,
                bounds.height + Spread * 2f
            );

        /// <summary>符号付き距離(u。内側が正)を 8 ビットにする。0 は 128 前後。</summary>
        public static byte EncodeSigned(float distance) =>
            (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f + distance / (2f * Spread)) * 255f);

        /// <summary>符号なしの距離(u)を 8 ビットにする。</summary>
        public static byte EncodeUnsigned(float distance) =>
            (byte)Mathf.RoundToInt(Mathf.Clamp01(distance / Spread) * 255f);

        /// <summary><see cref="EncodeSigned"/> の逆(シェーダーの読み方と同じ)。</summary>
        public static float DecodeSigned(byte value) => (value / 255f - 0.5f) * 2f * Spread;

        /// <summary><see cref="EncodeUnsigned"/> の逆(シェーダーの読み方と同じ)。</summary>
        public static float DecodeUnsigned(byte value) => value / 255f * Spread;
    }
}
