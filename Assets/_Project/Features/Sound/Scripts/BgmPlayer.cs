using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// BGM を鳴らす段。Main の上に Overlay を重ねて鳴らせる（演出中だけ重ねる曲など）。
    /// </summary>
    public enum BgmLayer
    {
        Main,
        Overlay,
    }

    /// <summary>
    /// BGM（音楽）を鳴らす入口。段ごとに1曲を鳴らし、曲の切り替えはクロスフェードで行う。
    /// AudioSource はシーン外に置くが、シーンを切り替えたら止める（倒れてタイトルへ戻ったときに戦闘の曲を持ち込まない）。
    /// </summary>
    public static class BgmPlayer
    {
        public const float DefaultFadeDuration = 1f;

        private static CrossfadeLoopTrack[] _tracks;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _tracks = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // 重ねて読む小物シーンでは止めない。曲を鳴らす側は Start 以降に鳴らす想定なので、新しいシーンの曲は止めない
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
                StopAll();
        }

        /// <summary>
        /// 指定した段で曲を鳴らす。その段で同じ曲が鳴っていれば何もしない。
        /// </summary>
        public static void Play(
            SoundCue cue,
            BgmLayer layer = BgmLayer.Main,
            float fadeDuration = DefaultFadeDuration
        )
        {
            if (cue == null || !cue.HasClip)
            {
                UnassignedSoundWarning.WarnOnce(
                    null,
                    cue == null ? $"BGM（{layer}）" : $"BGM「{cue.name}」の素材"
                );
                return;
            }

            GetTrack(layer).Play(cue, fadeDuration);
        }

        public static void Stop(
            BgmLayer layer = BgmLayer.Main,
            float fadeDuration = DefaultFadeDuration
        )
        {
            if (_tracks == null)
                return;
            GetTrack(layer).Stop(fadeDuration);
        }

        public static void StopAll(float fadeDuration = DefaultFadeDuration)
        {
            if (_tracks == null)
                return;
            foreach (var track in _tracks)
                track.Stop(fadeDuration);
        }

        private static CrossfadeLoopTrack GetTrack(BgmLayer layer)
        {
            if (_tracks == null)
            {
                var root = new GameObject("BgmPlayer");
                Object.DontDestroyOnLoad(root);

                var layers = (BgmLayer[])Enum.GetValues(typeof(BgmLayer));
                _tracks = new CrossfadeLoopTrack[layers.Length];
                for (int i = 0; i < layers.Length; i++)
                    _tracks[i] = new CrossfadeLoopTrack(root.transform, $"Bgm_{layers[i]}");
            }
            return _tracks[(int)layer];
        }
    }
}
