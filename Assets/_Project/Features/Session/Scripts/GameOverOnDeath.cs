using System.Collections;
using CreativeAI.Gameplay;
using UnityEngine;

namespace CreativeAI.Session
{
    /// <summary>
    /// プレイヤーが倒れたら、倒れる動きを見せてからゲームオーバー画面へ移す。
    /// どこで倒れても同じ流れにする。倒れたときの動き・操作停止は PlayerDeathHandler が受け持つ。
    /// Prefab には付けず、タイトルから始めたプレイでだけ <see cref="GameStarter"/> が生成したプレイヤーに付ける
    /// (開発用の直接 Play・体験用ビルドでは倒れたままにする)。
    /// </summary>
    [RequireComponent(typeof(PlayerStatus))]
    public sealed class GameOverOnDeath : MonoBehaviour
    {
        // 倒れる動きを見せてから、ゲームオーバー画面へ移し始めるまでの秒数
        private const float GameOverDelaySeconds = 3f;

        private PlayerStatus _status;
        private bool _started;

        private void Awake() => _status = GetComponent<PlayerStatus>();

        private void OnEnable() => _status.Died += OnDied;

        private void OnDisable() => _status.Died -= OnDied;

        private void OnDied()
        {
            if (_started)
                return;
            _started = true;
            GameSounds.Play(s => s.GameOver, this);
            StartCoroutine(ShowGameOverAfterDelay());
        }

        private static IEnumerator ShowGameOverAfterDelay()
        {
            yield return new WaitForSeconds(GameOverDelaySeconds);
            GameStarter.ShowGameOver();
        }
    }
}
