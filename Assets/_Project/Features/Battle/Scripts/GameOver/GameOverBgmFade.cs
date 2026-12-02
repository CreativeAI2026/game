using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ゲームオーバーの演出の途中で BGM を止める（Timeline のシグナルから呼ぶ。爆発の瞬間など）。
    /// </summary>
    public sealed class GameOverBgmFade : MonoBehaviour
    {
        [Tooltip("BGM が消えるまで（秒）")]
        [SerializeField]
        [Min(0f)]
        private float _fadeOutSeconds = 0.1f;

        /// <summary>すべての BGM をフェードで止める。</summary>
        public void StopAll() => BgmPlayer.StopAll(_fadeOutSeconds);
    }
}
