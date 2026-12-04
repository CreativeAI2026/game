using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ゲーム世界の指定した位置で、音を1回だけ鳴らす入口（足音・衝突・ヒットなど）。
    ///
    /// 音源の物体に AudioSource を持たせず、使い回し用の AudioSource をその位置へ置いて鳴らす。
    /// 鳴らした物体がすぐ消えても（壊れる・拾われる）音が途中で切れないようにするため。
    /// AudioSource.PlayClipAtPoint はミキサーの流し先を指定できず音量設定が効かないので使わない。
    ///
    /// ポーズなどの停止（AudioListener.pause）では、世界の音として一緒に止まる。
    /// </summary>
    public static class WorldSoundPlayer
    {
        /// <summary>
        /// 同時に鳴らせる数の上限。衝突が連鎖した場合などに AudioSource が際限なく増えるのを防ぐ。
        /// </summary>
        private const int MaxSources = 32;

        private static readonly List<AudioSource> _sources = new List<AudioSource>();
        private static Transform _root;
        private static bool _exhaustedReported;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _sources.Clear();
            _root = null;
            _exhaustedReported = false;
        }

        /// <summary>指定した位置で音を1回鳴らす。</summary>
        /// <param name="cue">鳴らす音。null や素材なしでもよい（初回だけ警告を出して鳴らさない）</param>
        /// <param name="position">鳴らす位置（ワールド座標）</param>
        /// <param name="owner">どこから鳴らしたか。未設定の警告に使う</param>
        public static void Play(SoundCue cue, Vector3 position, Object owner)
        {
            if (cue == null || !cue.HasClip)
            {
                UnassignedSoundWarning.WarnOnce(
                    owner,
                    cue == null ? null : $"音「{cue.name}」の素材"
                );
                return;
            }

            AudioSource source = FindIdleSource();
            if (source == null)
            {
                if (!_exhaustedReported)
                {
                    _exhaustedReported = true;
                    Debug.LogWarning(
                        $"[音] 同時に鳴らせる数（{MaxSources}）を超えたため、一部の音を鳴らさなかった。",
                        owner
                    );
                }
                return;
            }

            source.transform.position = position;
            cue.ApplyTo(source);
            source.clip = cue.PickClip();
            source.Play();
        }

        private static AudioSource FindIdleSource()
        {
            for (int i = _sources.Count - 1; i >= 0; i--)
            {
                // シーン切り替えでは消えないが、念のため外部から消された分は捨てる
                if (_sources[i] == null)
                {
                    _sources.RemoveAt(i);
                    continue;
                }
                if (!_sources[i].isPlaying)
                    return _sources[i];
            }

            if (_sources.Count >= MaxSources)
                return null;

            var source = CreateSource();
            _sources.Add(source);
            return source;
        }

        private static AudioSource CreateSource()
        {
            if (_root == null)
            {
                var rootObject = new GameObject("WorldSoundPlayer");
                Object.DontDestroyOnLoad(rootObject);
                _root = rootObject.transform;
            }

            var go = new GameObject("WorldSound");
            go.transform.SetParent(_root, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            return source;
        }
    }
}
