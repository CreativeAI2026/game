using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 子のモデルのブレンドシェイプを、指定した名前のものだけ指定の重みに固定する。
    /// 機能停止したロボットの顔表示を消す(モデルに入っている「電源OFF」の形にする)のに使う。
    /// モデルが出ていない間でも反映される。
    /// </summary>
    public sealed class BlendShapeSwitch : MonoBehaviour
    {
        [Tooltip(
            "ブレンドシェイプの名前(例: 電源OFF)。モデルの書き出し方で前に付く名前があっても、末尾が合えば当たる。"
        )]
        [SerializeField]
        private string _shapeName = "電源OFF";

        [Tooltip("固定する重み(0〜100)")]
        [SerializeField, Range(0f, 100f)]
        private float _weight = 100f;

        /// <summary>実際のブレンドシェイプ名が、探している名前に当たるか(完全一致、または「何か.名前」の末尾一致)。</summary>
        public static bool Matches(string actual, string wanted)
        {
            if (string.IsNullOrEmpty(actual) || string.IsNullOrEmpty(wanted))
                return false;
            return actual == wanted || actual.EndsWith("." + wanted);
        }

        /// <summary>
        /// <paramref name="root"/> の下のメッシュで、名前の合うブレンドシェイプの重みを変える。
        /// モデルが出ていない間でも反映される。1つも見つからなければ false。
        /// </summary>
        public static bool SetWeight(GameObject root, string shapeName, float weight)
        {
            if (root == null)
                return false;
            var found = false;
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = renderer.sharedMesh;
                if (mesh == null)
                    continue;
                for (var i = 0; i < mesh.blendShapeCount; i++)
                {
                    if (!Matches(mesh.GetBlendShapeName(i), shapeName))
                        continue;
                    renderer.SetBlendShapeWeight(i, weight);
                    found = true;
                }
            }
            return found;
        }

        private void Start()
        {
            if (!SetWeight(gameObject, _shapeName, _weight))
                Debug.LogWarning(
                    $"[BlendShapeSwitch] '{name}': ブレンドシェイプ '{_shapeName}' が見つかりません。",
                    this
                );
        }
    }
}
