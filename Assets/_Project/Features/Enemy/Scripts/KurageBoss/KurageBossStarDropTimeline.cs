using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>的当てに失敗した時の大技（光の弾を落とす）の段階。</summary>
    public enum KurageBossStarDropPhase
    {
        /// <summary>残った的がボスの頭上へ集まる。</summary>
        Gather,

        /// <summary>集まった所できらっと光る。</summary>
        Flash,

        /// <summary>光の弾がマップ中央の上空へ移り、少し待つ。</summary>
        Hover,

        /// <summary>落ちる前に、光の弾が点滅する。</summary>
        Flicker,

        /// <summary>点滅したまま、ゆっくり落ちる。</summary>
        Fall,

        /// <summary>着地して爆発した（終わり）。</summary>
        Exploded,
    }

    /// <summary>
    /// 光の弾を落とす大技の、段階ごとの長さと、経過時間からの段階の求め方。
    /// 演出の中身は <see cref="KurageBossStarDrop"/> の担当。
    /// </summary>
    [Serializable]
    public sealed class KurageBossStarDropTimeline
    {
        [Tooltip("残った的がボスの頭上へ集まるまで（秒）")]
        [SerializeField, Min(0.01f)]
        private float _gatherSeconds = 0.35f;

        [Tooltip("集まってきらっと光る長さ（秒）")]
        [SerializeField, Min(0.01f)]
        private float _flashSeconds = 0.25f;

        [Tooltip("マップ中央の上空へ移ってから点滅を始めるまで（秒）")]
        [SerializeField, Min(0.01f)]
        private float _hoverSeconds = 0.6f;

        [Tooltip("落ち始める前に点滅する長さ（秒）")]
        [SerializeField, Min(0.01f)]
        private float _flickerSeconds = 1.2f;

        [Tooltip("落ち始めてから着地するまで（秒）")]
        [SerializeField, Min(0.01f)]
        private float _fallSeconds = 2.5f;

        public KurageBossStarDropTimeline() { }

        public KurageBossStarDropTimeline(
            float gatherSeconds,
            float flashSeconds,
            float hoverSeconds,
            float flickerSeconds,
            float fallSeconds
        )
        {
            _gatherSeconds = gatherSeconds;
            _flashSeconds = flashSeconds;
            _hoverSeconds = hoverSeconds;
            _flickerSeconds = flickerSeconds;
            _fallSeconds = fallSeconds;
        }

        /// <summary>始めてから爆発するまでの長さ（秒）。</summary>
        public float TotalSeconds =>
            _gatherSeconds + _flashSeconds + _hoverSeconds + _flickerSeconds + _fallSeconds;

        /// <summary>始めてから elapsed 秒後の段階と、その段階の中の進み具合（0〜1）。</summary>
        public KurageBossStarDropPhase PhaseAt(float elapsed, out float progress)
        {
            float start = 0f;
            if (IsIn(elapsed, ref start, _gatherSeconds, out progress))
                return KurageBossStarDropPhase.Gather;
            if (IsIn(elapsed, ref start, _flashSeconds, out progress))
                return KurageBossStarDropPhase.Flash;
            if (IsIn(elapsed, ref start, _hoverSeconds, out progress))
                return KurageBossStarDropPhase.Hover;
            if (IsIn(elapsed, ref start, _flickerSeconds, out progress))
                return KurageBossStarDropPhase.Flicker;
            if (IsIn(elapsed, ref start, _fallSeconds, out progress))
                return KurageBossStarDropPhase.Fall;
            progress = 1f;
            return KurageBossStarDropPhase.Exploded;
        }

        /// <summary>elapsed が start から duration の間にあるか。あれば進み具合を返す。なければ start を次の段階の始まりへ進める。</summary>
        private static bool IsIn(float elapsed, ref float start, float duration, out float progress)
        {
            if (elapsed < start + duration)
            {
                progress = Mathf.Clamp01((elapsed - start) / duration);
                return true;
            }
            start += duration;
            progress = 0f;
            return false;
        }

        /// <summary>
        /// 点滅の強さ（0〜1）。流れ星のまたたきのように、規則的でない明滅にするためノイズで決める。
        /// </summary>
        /// <param name="time">点滅を始めてからの時間（秒）</param>
        /// <param name="frequency">1秒あたりのまたたきの目安の回数</param>
        public static float Twinkle(float time, float frequency)
        {
            // ノイズの2つ目の座標は、0 や整数だと値が平らになりやすいので、半端な値にする
            const float NoiseRow = 0.37f;
            return Mathf.Clamp01(Mathf.PerlinNoise(time * frequency, NoiseRow));
        }
    }
}
