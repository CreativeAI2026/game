using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// イベントで映したい構図の目印(ID・位置・向き・画角)。<see cref="EventShotCamera"/> が、イベントの command
    /// (camera.fix)で指された目印の位置へ移って、その構図で映す。
    /// 置いたら Scene ビューで、カメラが映す範囲(線の四角錐)を見ながら位置・向き・画角を合わせる。
    /// 型と映す人物を決めておくと、エディタの「イベント演出プレビュー」がルールで位置・向き・画角を置き直せる。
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

        [Tooltip(
            "構図の型。エディタの「イベント演出プレビュー」がルールで置き直すときに使う(ゲーム中は使わない)。手置きなら置き直さない"
        )]
        [SerializeField]
        private ShotFraming _framing = ShotFraming.Manual;

        [Tooltip(
            "映す人物の名前(プレイヤーは Player)。肩越しは「手前、相手」の順、引きは主役を先頭に。空なら、そのとき出ている全員"
        )]
        [SerializeField]
        private string[] _subjects = Array.Empty<string>();

        /// <summary>この構図で映している間だけ隠すオブジェクトの名前。</summary>
        public IReadOnlyList<string> HideObjectNames => _hideObjectNames;

        /// <summary>この目印から映すときの画角(度)。</summary>
        public float FieldOfView => _fieldOfView;

        /// <summary>目印の ID(camera.fix の arg)。</summary>
        public string Id => _id;

        /// <summary>構図の型(エディタの道具が置き直すときに使う)。</summary>
        public ShotFraming Framing => _framing;

        /// <summary>映す人物の名前(肩越しは手前・相手の順、引きは主役が先頭)。</summary>
        public IReadOnlyList<string> Subjects => _subjects;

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

    /// <summary>演出カメラの構図の型。</summary>
    public enum ShotFraming
    {
        /// <summary>手で置いたまま。道具は置き直さない。</summary>
        Manual,

        /// <summary>手前の人物(主にアオイ)の肩越しに相手を映す。</summary>
        OverShoulder,

        /// <summary>少し上から見下ろして、映す人物を全員入れる引き。</summary>
        Wide,
    }
}
