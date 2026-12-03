using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 場所に合わせて BGM と環境音を切り替える。シーンに何も置かず、<see cref="SoundSet"/> の表で決める。
    /// ・シーンを読み込んだら（重ねて読む小物シーンは除く）、そのシーンの BGM と環境音にする。表に無ければ止める。
    /// ・建物に入ったら（<see cref="SetBuilding"/>）、その建物の環境音にする。表に無い建物ではシーンの環境音に戻す。
    /// 重ねて鳴らす曲（Overlay）は場面限りなので、シーンが変わったら必ず止める。
    /// </summary>
    public static class AreaSound
    {
        private static SoundCue _sceneAmbience;
        private static string _buildingId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _sceneAmbience = null;
            _buildingId = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        // 最初のシーンの sceneLoaded も受け取れるよう、読み込む前に購読する
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe() => SceneManager.sceneLoaded += OnSceneLoaded;

        // sceneLoaded はシーンの Awake の後・Start の前に届く。Overlay を鳴らす側は Start 以降に鳴らす想定なので、それを止めない
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single)
                return;
            var soundSet = SoundSet.Instance;
            SoundSet.SceneEntry entry = default;
            if (soundSet != null)
                soundSet.TryGetScene(scene.name, out entry);

            BgmPlayer.Stop(BgmLayer.Overlay);
            if (entry.Bgm != null)
                BgmPlayer.Play(entry.Bgm);
            else
                BgmPlayer.Stop();

            _sceneAmbience = entry.Ambience;
            _buildingId = null;
            ApplyAmbience(_sceneAmbience);
        }

        /// <summary>
        /// プレイヤーがいる建物を知らせる。変わったときだけ環境音を切り替える。
        /// <paramref name="buildingId"/> が null・表に無い建物なら、シーンの環境音にする。
        /// </summary>
        public static void SetBuilding(string buildingId)
        {
            if (buildingId == _buildingId)
                return;
            _buildingId = buildingId;
            var soundSet = SoundSet.Instance;
            SoundCue building = soundSet != null ? soundSet.BuildingAmbience(buildingId) : null;
            ApplyAmbience(building != null ? building : _sceneAmbience);
        }

        private static void ApplyAmbience(SoundCue cue)
        {
            if (cue != null)
                AmbiencePlayer.Play(cue);
            else
                AmbiencePlayer.Stop();
        }
    }
}
