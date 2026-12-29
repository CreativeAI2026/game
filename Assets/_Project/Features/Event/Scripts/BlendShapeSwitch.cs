using System.Collections.Generic;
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
        /// <summary>顔表示を消すブレンドシェイプの名前(HRBT のモデルに入っている)。</summary>
        public const string PowerOffShape = "電源OFF";

        [Tooltip(
            "ブレンドシェイプの名前(例: 電源OFF)。モデルの書き出し方で前に付く名前があっても、末尾が合えば当たる。"
        )]
        [SerializeField]
        private string _shapeName = PowerOffShape;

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
        /// <paramref name="root"/> の下のメッシュから、名前の合うブレンドシェイプ(描画物と番号の組)を集める。
        /// 毎フレーム重みを変えるときは、最初に1回集めて <see cref="SetWeight(IReadOnlyList{Shape}, float)"/> に渡す。
        /// </summary>
        public static List<Shape> FindShapes(GameObject root, string shapeName)
        {
            var shapes = new List<Shape>();
            if (root == null)
                return shapes;
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = renderer.sharedMesh;
                if (mesh == null)
                    continue;
                for (var i = 0; i < mesh.blendShapeCount; i++)
                    if (Matches(mesh.GetBlendShapeName(i), shapeName))
                        shapes.Add(new Shape(renderer, i));
            }
            return shapes;
        }

        /// <summary>集めたブレンドシェイプの重みを変える。消えた描画物は飛ばす。</summary>
        public static void SetWeight(IReadOnlyList<Shape> shapes, float weight)
        {
            foreach (var shape in shapes)
                if (shape.Renderer != null)
                    shape.Renderer.SetBlendShapeWeight(shape.Index, weight);
        }

        /// <summary>
        /// <paramref name="root"/> の下のメッシュで、名前の合うブレンドシェイプの重みを変える。
        /// モデルが出ていない間でも反映される。1つも見つからなければ false。
        /// </summary>
        public static bool SetWeight(GameObject root, string shapeName, float weight)
        {
            var shapes = FindShapes(root, shapeName);
            SetWeight(shapes, weight);
            return shapes.Count > 0;
        }

        /// <summary>ブレンドシェイプ1つ(描画物と、その中の番号)。</summary>
        public readonly struct Shape
        {
            /// <summary>ブレンドシェイプを持つ描画物。</summary>
            public SkinnedMeshRenderer Renderer { get; }

            /// <summary>描画物のメッシュの中での番号。</summary>
            public int Index { get; }

            /// <summary>描画物と番号から作る。</summary>
            public Shape(SkinnedMeshRenderer renderer, int index)
            {
                Renderer = renderer;
                Index = index;
            }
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
