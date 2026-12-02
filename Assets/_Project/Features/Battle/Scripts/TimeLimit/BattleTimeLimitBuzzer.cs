using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 制限時間を数えている間、ブザーを鳴らし続ける（何回か鳴るブザーを1つにまとめた音をループで鳴らす）。
    /// 時間切れになった時と、数えるのをやめた時（敵を倒した・倒れた）に止める。
    /// </summary>
    public sealed class BattleTimeLimitBuzzer : MonoBehaviour
    {
        [SerializeField]
        private BattleTimeLimit _timeLimit;

        [Tooltip("ループで鳴らすブザーの音。画面全体の音として鳴らすので、立体音はオフにしておく")]
        [SerializeField]
        private SoundCue _buzzer;

        private LoopingSound _loop;

        private void Awake()
        {
            Assert.IsNotNull(_timeLimit, $"{name}: 制限時間（_timeLimit）が未設定です");
            _loop = new LoopingSound(gameObject);
        }

        private void OnEnable() => _timeLimit.Started += StartBuzzer;

        private void OnDisable()
        {
            _timeLimit.Started -= StartBuzzer;
            _loop.StopImmediately();
        }

        private void Update()
        {
            // 時間切れ・敵を倒した・倒れたのどれで止まっても、数えていなければ止める
            if (_loop.IsPlaying && !_timeLimit.IsRunning)
                _loop.Stop();
        }

        private void StartBuzzer() => _loop.Play(_buzzer, this);
    }
}
