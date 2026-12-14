using Unity.Cinemachine;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// イベントの会話中に、決めた構図へ固定して映す演出カメラ。
    /// イベントの command で、<see cref="EventShotPoint"/> の ID を指して固定し(camera.fix)、戻す(camera.release)。
    /// 固定中は他のカメラより高い Priority で映すので、プレイヤーがどこから会話に入っても同じ絵になる。
    /// 戻し忘れても、固定したイベントが終わったら自動で戻す(打ち切りやセーブ再開でも固定が残らない)。
    /// 切り替えは暗転の裏で行う前提なので、ブレンドは MainCamera Custom Blends で「カット」にしておく。
    ///
    /// セットアップ: シーンに CinemachineCamera を1つ置き、名前を <c>EventShotCamera</c> にしてこれを付ける
    /// (Custom Blends がこの名前で引く)。Follow / Look At は付けない。
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public sealed class EventShotCamera : MonoBehaviour
    {
        /// <summary>構図を固定する、イベントの command 名。arg は <see cref="EventShotPoint"/> の ID。</summary>
        public const string FixCommand = "camera.fix";

        /// <summary>固定を戻す、イベントの command 名。arg は使わない。</summary>
        public const string ReleaseCommand = "camera.release";

        [Tooltip("固定中に使う Priority。他のカメラ(通常 / エイム / 演出)より大きくする")]
        [SerializeField]
        private int _activePriority = 100;

        /// <summary>シーンに置いた演出カメラ。無ければ null。</summary>
        public static EventShotCamera Instance { get; private set; }

        private CinemachineCamera _camera;
        private int _idlePriority;
        private string _firedByEventId; // 固定したイベントの ID。固定していなければ null。

        private void Awake()
        {
            Instance = this;
            _camera = GetComponent<CinemachineCamera>();
            _idlePriority = _camera.Priority.Value;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>ID で指した目印の構図で映す。目印やカメラが無ければ警告するだけ。</summary>
        public static void FixByName(string shotId)
        {
            if (Instance == null)
            {
                Debug.LogWarning(
                    $"[EventShotCamera] {FixCommand} を実行できません(シーンに EventShotCamera が無い)。"
                );
                return;
            }
            Instance.Fix(shotId);
        }

        /// <summary>固定を戻す。カメラが無ければ何もしない。</summary>
        public static void ReleaseNow()
        {
            if (Instance != null)
                Instance.Release();
        }

        private void Fix(string shotId)
        {
            var point = EventShotPoint.Find(shotId);
            if (point == null)
            {
                Debug.LogWarning(
                    $"[EventShotCamera] 目印 '{shotId}' が見つかりません。EventShotPoint の ID を確認してください。"
                );
                return;
            }

            transform.SetPositionAndRotation(point.transform.position, point.transform.rotation);
            _camera.Lens.FieldOfView = point.FieldOfView;
            _firedByEventId = EventPlayer.PlayingEventId;
            _camera.Priority = _activePriority;
        }

        // 固定したイベントが終わったら、戻し忘れていても戻す。
        private void Update()
        {
            if (_firedByEventId != null && EventPlayer.PlayingEventId != _firedByEventId)
                Release();
        }

        private void Release()
        {
            _firedByEventId = null;
            _camera.Priority = _idlePriority;
        }
    }
}
