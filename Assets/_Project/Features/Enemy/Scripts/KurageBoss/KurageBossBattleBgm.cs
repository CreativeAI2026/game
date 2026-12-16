using DG.Tweening;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ボスが生きている間、そのボスの戦闘曲を鳴らす。ボスが倒れたらフェードアウトし、普段の BGM（<see cref="GameBgm"/>）に戻す。
    /// 戦闘の曲は今は全部の戦闘で共通の1つしか持てないため、ボスごとの曲を流したいシーンにだけ置く（今は MidBossDemo）。
    ///
    /// 共通の BGM の処理は変えない。PanicVerificationBgm と同じく、鳴らしている間は GameBgm を止め、終わったら動かし直す
    /// （動かし直すと GameBgm が状況から曲を選び直す）。
    /// </summary>
    public sealed class KurageBossBattleBgm : MonoBehaviour
    {
        [Tooltip("戦闘曲を鳴らす間のボス。倒れたら曲を止める")]
        [SerializeField]
        private EnemyStatus _boss;

        [Tooltip("バトルが始まったかどうかの判定を受け取るために使う")]
        [SerializeField]
        private BattleEncounter _encounter;

        [Tooltip("戦闘曲")]
        [SerializeField]
        private SoundCue _battleBgm;

        [Tooltip("戦闘曲を鳴らし始める時のフェード（秒）")]
        [SerializeField, Min(0f)]
        private float _fadeInSeconds = GameBgm.DefaultFadeDuration;

        [Tooltip("ボスが倒れてから戦闘曲を消す時のフェード（秒）")]
        [SerializeField, Min(0f)]
        private float _fadeOutSeconds = 3f;

        private AudioSource _source;
        private GameBgm _suppressedGameBgm;

        private void Awake()
        {
            Assert.IsNotNull(_boss, $"{name}: 戦闘曲を鳴らす間のボスが設定されていません");
            Assert.IsNotNull(_battleBgm, $"{name}: 戦闘曲が設定されていません");
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
        }

        private void Start()
        {
            if (_boss.IsDead)
                return;
            if (!_battleBgm.HasClip)
            {
                // 素材が無いまま GameBgm を止めると無音になるので、普段の曲のままにする
                UnassignedSoundWarning.WarnOnce(this, $"BGM「{_battleBgm.name}」の素材");
                return;
            }
            _encounter.BattleStarted += PlayBGM;
            _boss.OnDeathTriggered += OnBossDied;
        }

        private void OnDestroy()
        {
            _encounter.BattleStarted -= PlayBGM;
            _boss.OnDeathTriggered -= OnBossDied;
            ResumeGameBgm();
        }

        private void OnBossDied()
        {
            _boss.OnDeathTriggered -= OnBossDied;
            _source.DOKill();
            _source
                .DOFade(0f, _fadeOutSeconds)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(_source.Stop);
            ResumeGameBgm();
        }

        // GameBgm は状況から曲を選び直し続けるため、曲を止めてから動きを止める
        private void SuppressGameBgm()
        {
            _suppressedGameBgm = GameBgm.Instance;
            if (_suppressedGameBgm == null)
                return;
            GameBgm.Stop(_fadeInSeconds);
            _suppressedGameBgm.enabled = false;
        }

        private void PlayBGM()
        {
            SuppressGameBgm();
            _battleBgm.ApplyTo(_source);
            // 聞く位置に関係なく同じ大きさで聞かせる
            _source.spatialBlend = 0f;
            _source.clip = _battleBgm.PickClip();
            _source.volume = 0f;
            _source.Play();
            _source.DOFade(_battleBgm.Volume, _fadeInSeconds).SetUpdate(true).SetLink(gameObject);
        }

        private void ResumeGameBgm()
        {
            if (_suppressedGameBgm == null)
                return;
            _suppressedGameBgm.enabled = true;
            _suppressedGameBgm = null;
        }
    }
}
