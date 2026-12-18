using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 弾き返した弾がバリアに当たった時のエフェクトのプレハブに付け、割れるまでに当たった回数で見た目を強める。
    /// ひびと波紋は球の表面に沿う形を回数ごとに子で用意しておき、1つだけ表示する
    /// （全体を拡大すると球から浮くため）。光と粒は大きさだけ変える。
    /// </summary>
    public sealed class KurageBossBarrierHitEffect : MonoBehaviour
    {
        [Tooltip("回数ごとのひびと波紋。1回目から順に並べる。出す時に1つだけ表示する")]
        [SerializeField]
        private GameObject[] _levels;

        [Tooltip("回数に合わせて大きさを変える層（光・粒）の親")]
        [SerializeField]
        private Transform _scaledLayers;

        [Tooltip("割れる直前の回に、_scaledLayers を何倍にするか")]
        [SerializeField, Min(1f)]
        private float _maxScale = 1.6f;

        private void Awake()
        {
            Assert.IsTrue(
                _levels != null && _levels.Length > 0,
                $"{name}: 回数ごとのひび（_levels）が設定されていません"
            );
            Assert.IsNotNull(
                _scaledLayers,
                $"{name}: 大きさを変える層（_scaledLayers）が設定されていません"
            );
        }

        /// <summary>
        /// 出した直後に呼び、当たった回数に合わせた見た目にする。
        /// </summary>
        /// <param name="hitCount">今の弾を含めて当たった回数（1 から）</param>
        /// <param name="hitsToBreak">割れるまでの回数。この回数目は割れる演出が出るので呼ばれない</param>
        public void ShowHit(int hitCount, int hitsToBreak)
        {
            // 1回目を 0、割れる直前の回を 1 とした進み具合
            float progress = Mathf.Clamp01((hitCount - 1f) / Mathf.Max(1, hitsToBreak - 2));
            int levelIndex = Mathf.RoundToInt(progress * (_levels.Length - 1));
            // プールで使い回すので、前の回に表示した段も含めて毎回すべて切り替える。
            // 表示に戻した段は Play On Awake で最初から再生される
            for (int i = 0; i < _levels.Length; i++)
                _levels[i].SetActive(i == levelIndex);
            _scaledLayers.localScale = Vector3.one * Mathf.Lerp(1f, _maxScale, progress);
        }
    }
}
