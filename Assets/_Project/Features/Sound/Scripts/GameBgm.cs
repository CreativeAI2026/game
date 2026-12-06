using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// BGM。今の状況から流す曲を1つ選び、切り替えはクロスフェードで行う。<see cref="GameAudio"/> と同じ常駐に付く。
    /// 曲そのものは <see cref="SoundSet"/> の BGM 欄が持つ。
    /// 優先順: 敵に追われている → 追跡の曲 / 戦闘中 → 戦闘の曲 / プレイヤーがいる → フィールドの曲 / それ以外（タイトル）→ 止める。
    /// 追跡・戦闘の曲が空ならフィールドの曲にする。
    /// 敵は曲を持たず、見つけた・見失ったを <see cref="SetChasing"/> で知らせるだけにする。
    /// 会話イベントは <see cref="Play"/> / <see cref="Stop"/> で曲を直接変えられる。変えた曲は会話の間だけ流し、
    /// 会話が終わったら状況から選び直す。
    /// </summary>
    public sealed class GameBgm : MonoBehaviour
    {
        /// <summary>曲を切り替えるときの既定のフェード時間（秒）。</summary>
        public const float DefaultFadeDuration = 1f;

        // 追われ始めは素早く、落ち着くときはゆっくり切り替える
        private const float ToChaseFadeSeconds = 1f;
        private const float ToCalmFadeSeconds = 3f;

        private static readonly HashSet<Object> Chasers = new();

        /// <summary>常駐している BGM の役。Play していないとき（EditMode のテストなど）は null。</summary>
        public static GameBgm Instance { get; private set; }

        // 会話イベントが曲を直接変えたか。会話が終わったら状況から選び直す
        private static bool _overriddenByEvent;

        // 曲の切り替えで前の曲と次の曲を少し重ねて鳴らす（クロスフェード）ため、2つを交互に使う。
        // ヒエラルキーで見分けられるよう、切り替えるたびに今の曲を鳴らす方を Bgm_Current、もう一方を Bgm_Previous と名付け直す
        private const string CurrentName = "Bgm_Current";
        private const string PreviousName = "Bgm_Previous";
        private readonly AudioSource[] _sources = new AudioSource[2];
        private int _activeIndex;
        private SoundCue _currentCue;
        private SoundCue _picked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Chasers.Clear();
            _overriddenByEvent = false;
        }

        private void Awake()
        {
            Instance = this;
            for (int i = 0; i < _sources.Length; i++)
            {
                var go = new GameObject(i == 0 ? CurrentName : PreviousName);
                go.transform.SetParent(transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                _sources[i] = source;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// <paramref name="chaser"/> がプレイヤーを追っているかを知らせる。誰か1体でも追っていれば追跡の曲にする。
        /// 追ったまま消えた敵は数えない。
        /// </summary>
        public static void SetChasing(Object chaser, bool chasing)
        {
            if (chasing)
                Chasers.Add(chaser);
            else
                Chasers.Remove(chaser);
        }

        /// <summary>曲を直接鳴らす（会話イベント用）。同じ曲が鳴っていれば何もしない。会話が終わると状況の曲へ戻る。</summary>
        public static void Play(SoundCue cue, float fadeDuration = DefaultFadeDuration)
        {
            _overriddenByEvent = true;
            if (Instance != null)
                Instance.PlayTrack(cue, fadeDuration);
        }

        /// <summary>曲を止める（会話イベント用）。会話が終わると状況の曲へ戻る。</summary>
        public static void Stop(float fadeDuration = DefaultFadeDuration)
        {
            _overriddenByEvent = true;
            if (Instance != null)
                Instance.StopTrack(fadeDuration);
        }

        private void Update()
        {
            Chasers.RemoveWhere(chaser => chaser == null);

            var soundSet = SoundSet.Instance;
            if (soundSet == null)
                return;

            bool repick = false;
            if (_overriddenByEvent)
            {
                if (GameModeManager.Current == GameMode.Dialogue)
                    return;
                _overriddenByEvent = false;
                repick = true;
            }

            SoundCue next = Pick(
                soundSet,
                hasPlayer: PlayerRegistry.Current != null,
                chased: Chasers.Count > 0,
                inBattle: GameModeManager.Current == GameMode.Battle
            );
            if (next == _picked && !repick)
                return;

            float fade = Chasers.Count > 0 ? ToChaseFadeSeconds : ToCalmFadeSeconds;
            _picked = next;
            if (next != null)
                PlayTrack(next, fade);
            else
                StopTrack(fade);
        }

        /// <summary>状況から流す曲を選ぶ。止めるなら null。</summary>
        internal static SoundCue Pick(SoundSet soundSet, bool hasPlayer, bool chased, bool inBattle)
        {
            if (!hasPlayer)
                return null;
            if (chased && soundSet.ChaseBgm != null)
                return soundSet.ChaseBgm;
            if (inBattle && soundSet.BattleBgm != null)
                return soundSet.BattleBgm;
            return soundSet.FieldBgm;
        }

        // 今の曲をフェードアウトしながら、もう1つの AudioSource で次の曲をフェードインする。
        // 同じ曲が鳴っていれば何もしない（同じ場所に入り直しても頭から戻らない）。
        // フェードは時間の停止（Time.timeScale = 0）の影響を受けない。
        private void PlayTrack(SoundCue cue, float fadeDuration)
        {
            if (cue == null || !cue.HasClip)
            {
                UnassignedSoundWarning.WarnOnce(
                    this,
                    cue == null ? "BGM" : $"BGM「{cue.name}」の素材"
                );
                return;
            }
            if (cue == _currentCue && _sources[_activeIndex].isPlaying)
                return;

            var previous = _sources[_activeIndex];
            FadeOutAndStop(previous, fadeDuration);
            previous.name = PreviousName;
            _activeIndex = 1 - _activeIndex;
            _currentCue = cue;

            var next = _sources[_activeIndex];
            next.name = CurrentName;
            next.DOKill();
            cue.ApplyTo(next);
            // 聞く位置に関係なく同じ大きさで聞かせる
            next.spatialBlend = 0f;
            next.clip = cue.PickClip();
            next.volume = 0f;
            next.Play();
            next.DOFade(cue.Volume, fadeDuration).SetUpdate(true).SetLink(next.gameObject);
        }

        private void StopTrack(float fadeDuration)
        {
            _currentCue = null;
            foreach (var source in _sources)
                FadeOutAndStop(source, fadeDuration);
        }

        private static void FadeOutAndStop(AudioSource source, float fadeDuration)
        {
            source.DOKill();
            if (!source.isPlaying)
                return;
            source
                .DOFade(0f, fadeDuration)
                .SetUpdate(true)
                .SetLink(source.gameObject)
                .OnComplete(source.Stop);
        }
    }
}
