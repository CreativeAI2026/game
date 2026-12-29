using DG.Tweening;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ボスが生きている間、そのボスの戦闘曲を鳴らす。ボスが倒れたらフェードアウトし、普段の BGM（<see cref="GameBgm"/>）に戻す。
    /// 戦闘の曲は今は全部の戦闘で共通の1つしか持てないため、ボスごとの曲を流したいシーンにだけ置く（MidBossDemo と PanicVerify_Kurage）。
    ///
    /// 共通の BGM の処理は変えない。PanicVerificationBgm と同じく、鳴らしている間は GameBgm を止め、終わったら動かし直す
    /// （動かし直すと GameBgm が状況から曲を選び直す）。
    /// 戦闘の途中だけ別の曲に替えることもできる（<see cref="PlayTemporary"/>）。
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

        // 戦闘の途中だけ替える曲。戦闘曲は続きから戻せるよう、別に鳴らす
        private AudioSource _temporarySource;
        private GameBgm _suppressedGameBgm;

        private void Awake()
        {
            Assert.IsNotNull(_boss, $"{name}: 戦闘曲を鳴らす間のボスが設定されていません");
            Assert.IsNotNull(_battleBgm, $"{name}: 戦闘曲が設定されていません");
            _source = CreateSource();
            _temporarySource = CreateSource();
        }

        private AudioSource CreateSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            return source;
        }

        /// <summary>戦闘曲を止め、代わりに別の曲を鳴らす。戦闘曲が鳴っていなければ何もしない。</summary>
        public void PlayTemporary(SoundCue cue, float fadeSeconds)
        {
            if (!_source.isPlaying || _boss.IsDead)
                return;
            if (cue == null || !cue.HasClip)
            {
                UnassignedSoundWarning.WarnOnce(
                    this,
                    cue == null ? "戦闘中に替える曲" : $"BGM「{cue.name}」の素材"
                );
                return;
            }
            FadeOut(_source, fadeSeconds, _source.Pause);
            FadeInFromStart(_temporarySource, cue, fadeSeconds);
        }

        /// <summary><see cref="PlayTemporary"/> で替えた曲を止め、戦闘曲を続きから鳴らす。</summary>
        public void EndTemporary(float fadeSeconds)
        {
            // ボスが倒れた後は、戦闘曲へ戻さない
            if (!_temporarySource.isPlaying || _boss.IsDead)
                return;
            FadeOut(_temporarySource, fadeSeconds, _temporarySource.Stop);
            _source.DOKill();
            _source.UnPause();
            _source.DOFade(_battleBgm.Volume, fadeSeconds).SetUpdate(true).SetLink(gameObject);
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
            FadeOut(_source, _fadeOutSeconds, _source.Stop);
            FadeOut(_temporarySource, _fadeOutSeconds, _temporarySource.Stop);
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
            FadeInFromStart(_source, _battleBgm, _fadeInSeconds);
        }

        private void FadeInFromStart(AudioSource source, SoundCue cue, float seconds)
        {
            source.DOKill();
            cue.ApplyTo(source);
            // 聞く位置に関係なく同じ大きさで聞かせる
            source.spatialBlend = 0f;
            source.clip = cue.PickClip();
            source.volume = 0f;
            source.Play();
            source.DOFade(cue.Volume, seconds).SetUpdate(true).SetLink(gameObject);
        }

        private void FadeOut(AudioSource source, float seconds, TweenCallback onSilent)
        {
            source.DOKill();
            source.DOFade(0f, seconds).SetUpdate(true).SetLink(gameObject).OnComplete(onSilent);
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
