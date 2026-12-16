using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 付けたオブジェクトを、初期位置を中心にゆっくり上下に揺らして浮いて見せる。
    /// 浮かせる高さは、このオブジェクトの初期のローカル位置(Y)で決める。
    /// </summary>
    public sealed class FloatingBob : MonoBehaviour
    {
        [Tooltip("上下に揺れる幅(m)。中心から片側にこれだけ動く")]
        [SerializeField, Min(0f)]
        private float _amplitude = 0.08f;

        [Tooltip("1 往復にかかる秒数")]
        [SerializeField, Min(0.1f)]
        private float _period = 2.5f;

        private Vector3 _basePosition;

        /// <summary>経過時間 <paramref name="time"/> 秒での、中心からの上下のずれ(m)。</summary>
        public static float Offset(float time, float amplitude, float period) =>
            Mathf.Sin(time / period * Mathf.PI * 2f) * amplitude;

        private void Awake() => _basePosition = transform.localPosition;

        // 出し入れで無効になっていた間に時間が進むので、出るたびに揺れ始めの位置から始める。
        private void OnEnable() => transform.localPosition = _basePosition;

        private void Update() =>
            transform.localPosition =
                _basePosition + Vector3.up * Offset(Time.time, _amplitude, _period);
    }
}
