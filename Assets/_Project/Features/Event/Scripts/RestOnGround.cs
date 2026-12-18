using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 子のモデルの一番低い所が、このオブジェクトの高さ(床)に着くよう、モデルを上下に寄せる。
    /// 倒れて転がっているモデルのように、傾けて置いても床から浮かないようにする。
    /// モデルの低さは描画の範囲(bounds)から測る。骨で動くモデルの bounds は少し余白を含むので、
    /// 浮いて見えるときは <c>_sink</c> でその分だけ下げる。
    /// モデルがまだ出ていないときは、出るまで待って1回だけ寄せる。
    /// </summary>
    public sealed class RestOnGround : MonoBehaviour
    {
        [Tooltip("床に着かせるモデル(このオブジェクトの子)")]
        [SerializeField]
        private Transform _model;

        [Tooltip("bounds の余白ぶん浮いて見えるときに、さらに下げる量(m)。")]
        [SerializeField, Min(0f)]
        private float _sink = 0.05f;

        private bool _done;

        /// <summary>モデルの一番低い所(minY)を、床(groundY)より sink だけ下へ着けるために、上へ動かす量。</summary>
        public static float LiftToGround(float minY, float groundY, float sink = 0f) =>
            groundY - minY - sink;

        private void LateUpdate()
        {
            if (_done || _model == null || !_model.gameObject.activeInHierarchy)
                return;

            var renderers = _model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return;
            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            _model.position += Vector3.up * LiftToGround(bounds.min.y, transform.position.y, _sink);
            _done = true;
        }
    }
}
