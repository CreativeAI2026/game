using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 今の状況から流す BGM を1つ選ぶ常駐役。曲そのものは <see cref="SoundSet"/> の BGM 欄が持つ。
    /// 優先順: 敵に追われている → 追跡の曲 / 戦闘中 → 戦闘の曲（空ならフィールドの曲）/ プレイヤーがいる → フィールドの曲 / それ以外（タイトル）→ 止める。
    /// 敵は曲を持たず、見つけた・見失ったを <see cref="SetChasing"/> で知らせるだけにする。
    /// 選ぶ曲が変わったときだけ切り替えるので、会話イベントが指定した曲は次に状況が変わるまで流れ続ける。
    /// </summary>
    public sealed class GameBgm : MonoBehaviour
    {
        // 追われ始めは素早く、落ち着くときはゆっくり切り替える
        private const float ToChaseFadeSeconds = 1f;
        private const float ToCalmFadeSeconds = 3f;

        private static readonly HashSet<Object> Chasers = new();

        private SoundCue _current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => Chasers.Clear();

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
            if (next == _current)
                return;
            float fade = Chasers.Count > 0 ? ToChaseFadeSeconds : ToCalmFadeSeconds;
            _current = next;
            if (next != null)
                BgmPlayer.Play(next, BgmLayer.Main, fade);
            else
                BgmPlayer.Stop(BgmLayer.Main, fade);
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
