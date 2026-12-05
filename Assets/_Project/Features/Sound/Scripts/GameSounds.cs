using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// <see cref="SoundSet"/> にある共通の音を鳴らす入口。鳴らす側は欄を選んで呼ぶだけにする
    /// （例: <c>GameSounds.Play(s =&gt; s.Save, this)</c>）。
    /// Play していないとき（EditMode のテストなど）は何もしない。
    /// </summary>
    public static class GameSounds
    {
        /// <summary>
        /// 画面の音を最後に鳴らしたフレーム。UI の決定音は、同じフレームにその場面の音（閉じる・セーブなど）が
        /// 鳴っていれば鳴らさない（二重に鳴らさない）ために使う。
        /// </summary>
        public static int LastPlayedFrame { get; private set; } = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => LastPlayedFrame = -1;

        /// <summary>画面の音として、聞く位置に関係なく同じ大きさで鳴らす（ポーズ中も聞こえる）。</summary>
        /// <param name="pick">SoundSet のどの音か</param>
        /// <param name="owner">どこから鳴らそうとしたか。未設定の警告に使う</param>
        public static void Play(Func<SoundSet, SoundCue> pick, Object owner)
        {
            if (!TryPick(pick, out SoundCue cue))
                return;
            GameAudio.PlaySe(cue, owner);
            LastPlayedFrame = Time.frameCount;
        }

        /// <summary>ゲーム世界の <paramref name="position"/> から鳴らす。</summary>
        /// <param name="pick">SoundSet のどの音か</param>
        /// <param name="position">鳴らす位置（ワールド座標）</param>
        /// <param name="owner">どこから鳴らそうとしたか。未設定の警告に使う</param>
        public static void PlayAt(Func<SoundSet, SoundCue> pick, Vector3 position, Object owner)
        {
            if (TryPick(pick, out SoundCue cue))
                GameAudio.PlaySe(cue, position, owner);
        }

        /// <summary>
        /// SoundSet から音を選ぶ。Play していない・SoundSet が無いときは false。
        /// 欄が空のときは選べたことにして渡し、鳴らす側の未設定の警告に任せる。
        /// </summary>
        public static bool TryPick(Func<SoundSet, SoundCue> pick, out SoundCue cue)
        {
            cue = null;
            if (!Application.isPlaying)
                return false;
            var soundSet = SoundSet.Instance;
            if (soundSet == null)
                return false;
            cue = pick(soundSet);
            return true;
        }
    }
}
