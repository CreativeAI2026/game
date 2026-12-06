using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ゲームオーバーの演出の途中で BGM を止める（Timeline のシグナルから呼ぶ。爆発の瞬間など）。
    /// この演出は焦り度検証シーンだけで使うため、検証用の BGM（<see cref="PanicVerificationBgm"/>）を止める。
    /// </summary>
    public sealed class GameOverBgmFade : MonoBehaviour
    {
        [Tooltip("BGM が消えるまで（秒）")]
        [SerializeField]
        [Min(0f)]
        private float _fadeOutSeconds = 0.1f;

        /// <summary>BGM をフェードで止める。</summary>
        public void StopAll()
        {
            var bgm = PanicVerificationBgm.Current;
            if (bgm == null)
            {
                Debug.LogError(
                    $"{name}: 検証用の BGM（PanicVerificationBgm）が無く、BGM を止められません。ボスに付いているか確認してください"
                );
                return;
            }
            bgm.StopAll(_fadeOutSeconds);
        }
    }
}
