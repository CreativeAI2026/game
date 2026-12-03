using CreativeAI.Gameplay;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// プレイヤーがいる建物をミニマップの図から調べ、<see cref="AreaSound"/> に知らせて環境音を切り替えさせる。
    /// 建物の範囲はミニマップの図にしか無いので、図を持てる UI 側に置く（常駐の UIRoot に付ける）。
    /// 建物はめったに変わらないので、毎フレームではなく一定の間隔で調べる。
    /// </summary>
    public sealed class BuildingAmbienceSwitcher : MonoBehaviour
    {
        [Tooltip("建物の範囲を調べる図（ミニマップと同じもの）")]
        [SerializeField]
        private MinimapLayout _layout;

        [Tooltip("建物を調べ直す間隔（秒）")]
        [SerializeField]
        private float _checkInterval = 0.5f;

        private Transform _player;
        private float _nextCheckTime;

        private void OnEnable()
        {
            PlayerRegistry.Changed += Bind;
            Bind(PlayerRegistry.Current);
        }

        private void OnDisable() => PlayerRegistry.Changed -= Bind;

        private void Bind(PlayerController player) =>
            _player = player != null ? player.transform : null;

        private void Update()
        {
            if (Time.unscaledTime < _nextCheckTime)
                return;
            _nextCheckTime = Time.unscaledTime + _checkInterval;
            AreaSound.SetBuilding(CurrentBuildingId());
        }

        private string CurrentBuildingId()
        {
            if (_layout == null || _player == null)
                return null;
            int levelIndex = _layout.FindLevel(_player.position);
            return levelIndex >= 0 ? _layout.Levels[levelIndex].BuildingId : null;
        }
    }
}
