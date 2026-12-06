using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 音の常駐。起動時に1つだけ作られ、シーンをまたいで残る。BGM（<see cref="GameBgm"/>。子の Bgm_Current / Bgm_Previous）と、
    /// 効果音を鳴らす使い回しの AudioSource を子に持つ。
    /// 効果音は <see cref="PlaySe(SoundCue, Object)"/>（どこでも同じ大きさ）か
    /// <see cref="PlaySe(SoundCue, Vector3, Object)"/>（その位置から）で鳴らす。
    /// 物から鳴り続ける音は、その物に AudioSource が要るので <see cref="LoopingSound"/> を使う。
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        // 同時に鳴らせる効果音の数の上限。衝突が連鎖した場合などに AudioSource が際限なく増えるのを防ぐ。
        private const int MaxSeSources = 32;

        /// <summary>常駐している音の役。Play していないとき（EditMode のテストなど）は null。</summary>
        public static GameAudio Instance { get; private set; }

        private readonly List<AudioSource> _seSources = new();
        private bool _exhaustedReported;

        // 最初のシーンの Awake から鳴らしても間に合うよう、シーンを読み込む前に作る
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            var go = new GameObject(nameof(GameAudio));
            DontDestroyOnLoad(go);
            go.AddComponent<GameAudio>();
            go.AddComponent<GameBgm>();
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// 効果音を、聞く位置に関係なく同じ大きさで1回鳴らす（画面の音など）。
        /// ポーズなどで AudioListener.pause により世界の音を止めても聞こえる。
        /// </summary>
        /// <param name="cue">鳴らす音。null や素材なしでもよい（初回だけ警告を出して鳴らさない）</param>
        /// <param name="owner">どこから鳴らしたか。未設定の警告に使う</param>
        public static void PlaySe(SoundCue cue, Object owner)
        {
            var source = Prepare(cue, owner);
            if (source == null)
                return;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            source.Play();
        }

        /// <summary>効果音を、ゲーム世界の <paramref name="position"/> から1回鳴らす（足音・ヒット・扉など）。</summary>
        /// <param name="cue">鳴らす音。null や素材なしでもよい（初回だけ警告を出して鳴らさない）</param>
        /// <param name="position">鳴らす位置（ワールド座標）</param>
        /// <param name="owner">どこから鳴らしたか。未設定の警告に使う</param>
        public static void PlaySe(SoundCue cue, Vector3 position, Object owner)
        {
            var source = Prepare(cue, owner);
            if (source == null)
                return;
            source.transform.position = position;
            source.ignoreListenerPause = false;
            source.Play();
        }

        // 空いている AudioSource に音の設定と素材を入れて返す。鳴らせないときは null。
        private static AudioSource Prepare(SoundCue cue, Object owner)
        {
            if (cue == null || !cue.HasClip)
            {
                UnassignedSoundWarning.WarnOnce(
                    owner,
                    cue == null ? null : $"音「{cue.name}」の素材"
                );
                return null;
            }
            if (Instance == null)
                return null;

            var source = Instance.FindIdleSource(owner);
            if (source == null)
                return null;
            cue.ApplyTo(source);
            source.clip = cue.PickClip();
            return source;
        }

        private AudioSource FindIdleSource(Object owner)
        {
            for (int i = _seSources.Count - 1; i >= 0; i--)
            {
                // 外から消された分は捨てる
                if (_seSources[i] == null)
                {
                    _seSources.RemoveAt(i);
                    continue;
                }
                if (!_seSources[i].isPlaying)
                    return _seSources[i];
            }

            if (_seSources.Count >= MaxSeSources)
            {
                if (!_exhaustedReported)
                {
                    _exhaustedReported = true;
                    Debug.LogWarning(
                        $"[音] 同時に鳴らせる数（{MaxSeSources}）を超えたため、一部の音を鳴らさなかった。",
                        owner
                    );
                }
                return null;
            }

            var go = new GameObject("Se");
            go.transform.SetParent(transform, false);
            var created = go.AddComponent<AudioSource>();
            created.playOnAwake = false;
            created.loop = false;
            _seSources.Add(created);
            return created;
        }
    }
}
