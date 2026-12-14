using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 立体音の、距離による小さくなり方（減衰のカーブ）を決める。どの立体音も同じカーブにする。
    /// Unity 標準の対数減衰は「最大音量の距離 ÷ 距離」で下がるため、最大音量の距離のすぐ外で急に小さくなり、
    /// 少し離れた敵の音がほとんど聞こえなくなる。そこで、最大音量の距離までは最大音量のまま、
    /// 最大距離に向けてまっすぐ下げ、最大距離より遠くでも下限の音量を残す。
    /// </summary>
    public static class SoundRolloff
    {
        // 最大距離より遠くで残す音量（0〜1）。遠くの敵の音も「遠い」と分かる大きさで聞こえるようにするため 0 にしない。
        // 聞こえ方の調整はここで行う（SoundCue ごとには持たせない）
        private const float MinimumVolume = 0.25f;

        // 前回作ったカーブと、その時の「最大音量の距離 ÷ 最大距離」。鳴らすたびにカーブを作らないよう使い回す
        private static AnimationCurve _curve;
        private static float _curveFullVolumeRatio = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _curve = null;
            _curveFullVolumeRatio = -1f;
        }

        /// <summary>
        /// <paramref name="source"/> の減衰をこのカーブにする。
        /// </summary>
        /// <param name="source">設定する AudioSource</param>
        /// <param name="fullVolumeRatio">最大音量で聞こえる距離 ÷ 最大距離（0〜1）。カーブの横軸は最大距離を 1 とした距離のため</param>
        public static void ApplyTo(AudioSource source, float fullVolumeRatio)
        {
            source.rolloffMode = AudioRolloffMode.Custom;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, CurveFor(fullVolumeRatio));
        }

        private static AnimationCurve CurveFor(float fullVolumeRatio)
        {
            fullVolumeRatio = Mathf.Clamp01(fullVolumeRatio);
            if (_curve == null || !Mathf.Approximately(_curveFullVolumeRatio, fullVolumeRatio))
            {
                _curve = CreateCurve(fullVolumeRatio);
                _curveFullVolumeRatio = fullVolumeRatio;
            }
            return _curve;
        }

        // 0〜最大音量の距離は 1、そこから最大距離（横軸 1）まで下限の音量へまっすぐ下げる
        private static AnimationCurve CreateCurve(float fullVolumeRatio)
        {
            float slope = -(1f - MinimumVolume) / Mathf.Max(1f - fullVolumeRatio, 0.0001f);
            return new AnimationCurve(
                new Keyframe(0f, 1f, 0f, 0f),
                new Keyframe(fullVolumeRatio, 1f, 0f, slope),
                new Keyframe(1f, MinimumVolume, slope, 0f)
            );
        }
    }
}
