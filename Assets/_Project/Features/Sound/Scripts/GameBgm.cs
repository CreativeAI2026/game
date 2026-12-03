using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// BGM の入口。今の状況から流す曲を1つ選んで鳴らす常駐役で、曲の切り替えはクロスフェードで行う。
    /// 曲そのものは <see cref="SoundSet"/> の BGM 欄が持つ。
    /// 優先順: 敵に追われている → 追跡の曲 / 戦闘中 → 戦闘の曲（空ならフィールドの曲）/ プレイヤーがいる → フィールドの曲 / それ以外（タイトル）→ 止める。
    /// 敵は曲を持たず、見つけた・見失ったを <see cref="SetChasing"/> で知らせるだけにする。
    /// 会話イベントは <see cref="Play"/> で曲を直接指定できる。選ぶ曲が変わったときだけ切り替えるので、
    /// 会話イベントが指定した曲は次に状況が変わるまで流れ続ける。
    /// </summary>
    public sealed class GameBgm : MonoBehaviour
    {
        /// <summary>曲を切り替えるときの既定のフェード時間（秒）。</summary>
        public const float DefaultFadeDuration = 1f;

        // 追われ始めは素早く、落ち着くときはゆっくり切り替える
        private const float ToChaseFadeSeconds = 1f;
        private const float ToCalmFadeSeconds = 3f;

        private static readonly HashSet<Object> Chasers = new();
        private static CrossfadeLoopTrack _track;

        private SoundCue _picked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Chasers.Clear();
            _track = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var go = new GameObject(nameof(GameBgm));
            DontDestroyOnLoad(go);
            go.AddComponent<GameBgm>();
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

        /// <summary>曲を直接鳴らす（会話イベント用）。同じ曲が鳴っていれば何もしない。</summary>
        public static void Play(SoundCue cue, float fadeDuration = DefaultFadeDuration)
        {
            if (cue == null || !cue.HasClip)
            {
                UnassignedSoundWarning.WarnOnce(
                    null,
                    cue == null ? "BGM" : $"BGM「{cue.name}」の素材"
                );
                return;
            }
            Track.Play(cue, fadeDuration);
        }

        /// <summary>曲を止める。</summary>
        public static void Stop(float fadeDuration = DefaultFadeDuration)
        {
            if (_track != null)
                _track.Stop(fadeDuration);
        }

        // シーンをまたいで鳴らし続けられるよう、シーン外に置く
        private static CrossfadeLoopTrack Track
        {
            get
            {
                if (_track == null)
                {
                    var root = new GameObject("Bgm");
                    DontDestroyOnLoad(root);
                    _track = new CrossfadeLoopTrack(root.transform, "Bgm");
                }
                return _track;
            }
        }

        private void Update()
        {
            Chasers.RemoveWhere(chaser => chaser == null);
            var soundSet = SoundSet.Instance;
            if (soundSet == null)
                return;

            SoundCue next = Pick(
                soundSet,
                hasPlayer: PlayerRegistry.Current != null,
                chased: Chasers.Count > 0,
                inBattle: GameModeManager.Current == GameMode.Battle
            );
            if (next == _picked)
                return;
            float fade = Chasers.Count > 0 ? ToChaseFadeSeconds : ToCalmFadeSeconds;
            _picked = next;
            if (next != null)
                Play(next, fade);
            else
                Stop(fade);
        }

        /// <summary>状況から流す曲を選ぶ。止めるなら null。</summary>
        internal static SoundCue Pick(SoundSet soundSet, bool hasPlayer, bool chased, bool inBattle)
        {
            if (!hasPlayer)
                return null;
            if (chased)
                return soundSet.ChaseBgm;
            if (inBattle && soundSet.BattleBgm != null)
                return soundSet.BattleBgm;
            return soundSet.FieldBgm;
        }
    }
}
