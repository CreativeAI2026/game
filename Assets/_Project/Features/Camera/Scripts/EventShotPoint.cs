using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// イベントで映したい構図の目印(ID・位置・向き・画角)。<see cref="EventShotCamera"/> が、イベントの command
    /// (camera.fix)で指された目印の位置へ移って、その構図で映す。
    /// 置いたら Scene ビューで、カメラが映す範囲(線の四角錐)を見ながら位置・向き・画角を合わせる。
    /// </summary>
    public sealed class EventShotPoint : MonoBehaviour
    {
        // シーン上の目印。イベントが ID で指すために、Awake から OnDestroy の間だけ載せる。
        private static readonly List<EventShotPoint> Registered = new();

        [Tooltip("イベントの command(camera.fix)が arg で指す名前。シーン内で一意")]
        [SerializeField]
        private string _id = "";

        [Tooltip("画角(度)。大きいほど広く映る")]
        [SerializeField, Range(10f, 90f)]
        private float _fieldOfView = 40f;

        [Tooltip(
            "この構図で映している間だけ隠すオブジェクトの名前(例: caster_02)。邪魔になる置き物用。別シーンのものも名前で指せる"
        )]
        [SerializeField]
        private string[] _hideObjectNames = Array.Empty<string>();

        /// <summary>この構図で映している間だけ隠すオブジェクトの名前。</summary>
        public IReadOnlyList<string> HideObjectNames => _hideObjectNames;

        /// <summary>この目印から映すときの画角(度)。</summary>
        public float FieldOfView => _fieldOfView;

        private void Awake() => Registered.Add(this);

        private void OnDestroy() => Registered.Remove(this);

        /// <summary>ID で目印を探す。無ければ null。</summary>
        public static EventShotPoint Find(string id)
        {
            Registered.RemoveAll(point => point == null);
            return Registered.Find(point => point._id == id);
        }

        // 再生しなくても、カメラが映す範囲が Scene ビューで見えるように、選択していなくても描く。
        private void OnDrawGizmos()
        {
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.9f);
            Gizmos.DrawFrustum(Vector3.zero, _fieldOfView, 30f, 0.3f, 16f / 9f);
        }
    }
}
