using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// イベントの会話中に、決めた構図へ固定して映す演出カメラ。
    /// イベントの command で、<see cref="EventShotPoint"/> の ID を指して固定し(camera.fix)、戻す(camera.release)。
    /// 固定中は他のカメラより高い Priority で映すので、プレイヤーがどこから会話に入っても同じ絵になる。
    /// 目印に隠すオブジェクトが指定されていれば、固定している間だけ隠す(戻すと元に戻す)。
    /// 戻し忘れても、固定したイベントが終わったら自動で戻す(打ち切りやセーブ再開でも固定が残らない)。
    /// 戻すときは、戻った先のカメラを追従の減衰なしで今の位置へ合わせる(暗転明けにカメラが動いて見えないように)。
    /// 切り替えは、ふつうはカット(暗転の裏や会話の区切り)。ブレンドは MainCamera Custom Blends で「カット」にしておく。
    /// arg に「ID:秒数」(例: 13_reveal_shot:1.2)と書くと、いま映している絵からその構図まで、その秒数でゆっくり動く
    /// (加速して減速する)。動いている間も会話は進む。
    ///
    /// セットアップ: シーンに CinemachineCamera を1つ置き、名前を <c>EventShotCamera</c> にしてこれを付ける
    /// (Custom Blends がこの名前で引く)。Follow / Look At は付けない。
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public sealed class EventShotCamera : MonoBehaviour
    {
        /// <summary>
        /// 構図を固定する、イベントの command 名。arg は <see cref="EventShotPoint"/> の ID。
        /// 「ID<see cref="MoveSeparator"/>秒数」なら、その秒数でゆっくり動いて移る。
        /// </summary>
        public const string FixCommand = "camera.fix";

        /// <summary>camera.fix の arg で、ID と動く秒数を分ける文字。</summary>
        public const char MoveSeparator = ':';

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
        private readonly List<GameObject> _hidden = new(); // 固定している間だけ隠しているオブジェクト

        // ゆっくり動いている間の、動き始めと行き先の位置・向き・画角と、経った秒数。動いていなければ _moveSeconds は 0。
        private Vector3 _fromPosition,
            _toPosition;
        private Quaternion _fromRotation,
            _toRotation;
        private float _fromFieldOfView,
            _toFieldOfView;
        private float _moveSeconds,
            _moveElapsed;

        /// <summary>
        /// camera.fix の arg を、目印の ID と動く秒数に分ける。秒数が無い・読めない・0 以下なら 0(カット)。
        /// </summary>
        public static (string shotId, float moveSeconds) ParseFixArg(string arg)
        {
            arg ??= "";
            var at = arg.LastIndexOf(MoveSeparator);
            if (
                at > 0
                && float.TryParse(
                    arg[(at + 1)..],
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var seconds
                )
            )
                return (arg[..at], Mathf.Max(0f, seconds));
            return (arg, 0f);
        }

        private void Awake()
        {
            Instance = this;
            _camera = GetComponent<CinemachineCamera>();
            _idlePriority = _camera.Priority.Value;
        }

        private void OnDestroy()
        {
            RestoreHidden();
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// ID で指した目印の構図で映す(「ID:秒数」ならゆっくり動いて移る)。目印やカメラが無ければ警告するだけ。
        /// </summary>
        public static void FixByName(string arg)
        {
            if (Instance == null)
            {
                Debug.LogWarning(
                    $"[EventShotCamera] {FixCommand} を実行できません(シーンに EventShotCamera が無い)。"
                );
                return;
            }
            var (shotId, moveSeconds) = ParseFixArg(arg);
            Instance.Fix(shotId, moveSeconds);
        }

        /// <summary>固定を戻す。カメラが無ければ何もしない。</summary>
        public static void ReleaseNow()
        {
            if (Instance != null)
                Instance.Release();
        }

        private void Fix(string shotId, float moveSeconds)
        {
            var point = EventShotPoint.Find(shotId);
            if (point == null)
            {
                Debug.LogWarning(
                    $"[EventShotCamera] 目印 '{shotId}' が見つかりません。EventShotPoint の ID を確認してください。"
                );
                return;
            }

            RestoreHidden(); // 続けて別の構図へ固定したら、前の構図で隠したものを戻す
            _toPosition = point.transform.position;
            _toRotation = point.transform.rotation;
            _toFieldOfView = point.FieldOfView;
            if (moveSeconds > 0f)
                BeginMove(moveSeconds);
            else
            {
                // ゆっくり動いている途中でも、切り替えなら動きを止めてすぐ合わせる。
                _moveSeconds = 0f;
                ApplyPose(_toPosition, _toRotation, _toFieldOfView);
            }
            HideObjects(point);
            _firedByEventId = EventPlayer.PlayingEventId;
            _camera.Priority = _activePriority;
        }

        // いま映している絵(固定中ならこのカメラ、そうでなければ画面のカメラ)から動き始める。
        private void BeginMove(float seconds)
        {
            var active = _firedByEventId != null;
            var main = active ? null : Camera.main;
            if (main != null)
                ApplyPose(main.transform.position, main.transform.rotation, main.fieldOfView);
            transform.GetPositionAndRotation(out _fromPosition, out _fromRotation);
            _fromFieldOfView = _camera.Lens.FieldOfView;
            _moveSeconds = seconds;
            _moveElapsed = 0f;
        }

        private void ApplyPose(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            transform.SetPositionAndRotation(position, rotation);
            _camera.Lens.FieldOfView = fieldOfView;
        }

        private void Update()
        {
            // 固定したイベントが終わったら、戻し忘れていても戻す。
            if (_firedByEventId != null && EventPlayer.PlayingEventId != _firedByEventId)
            {
                Release();
                return;
            }
            AdvanceMove(Time.deltaTime);
        }

        // ゆっくり動いている途中なら、加速して減速する形で行き先へ近づける。
        private void AdvanceMove(float deltaTime)
        {
            if (_moveSeconds <= 0f)
                return;
            _moveElapsed += deltaTime;
            var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_moveElapsed / _moveSeconds));
            ApplyPose(
                Vector3.Lerp(_fromPosition, _toPosition, t),
                Quaternion.Slerp(_fromRotation, _toRotation, t),
                Mathf.Lerp(_fromFieldOfView, _toFieldOfView, t)
            );
            if (_moveElapsed >= _moveSeconds)
                _moveSeconds = 0f;
        }

        private void Release()
        {
            _firedByEventId = null;
            _moveSeconds = 0f;
            _camera.Priority = _idlePriority;
            RestoreHidden();
            SnapOtherCameras();
        }

        // 戻った先のカメラ(通常カメラなど)は、固定中は毎フレーム更新されず古い位置のままでいる。
        // そのままだと追従の減衰で今の位置へゆっくり寄っていき、暗転明けにカメラが動いて見えるので、
        // 前の状態を捨てさせて、次のフレームで今の位置へ一気に合わせる。
        private void SnapOtherCameras()
        {
            foreach (var other in FindObjectsByType<CinemachineVirtualCameraBase>())
                if (other != _camera)
                    other.PreviousStateIsValid = false;
        }

        // 名前で見つかった(出ている)ものだけ隠す。固定の1回につき名前で探すだけで、毎フレームは探さない。
        private void HideObjects(EventShotPoint point)
        {
            foreach (var objectName in point.HideObjectNames)
            {
                var target = GameObject.Find(objectName);
                if (target == null)
                {
                    Debug.LogWarning(
                        $"[EventShotCamera] 隠すオブジェクト {objectName} が見つかりません(出ていない、または名前違い)。"
                    );
                    continue;
                }
                target.SetActive(false);
                _hidden.Add(target);
            }
        }

        private void RestoreHidden()
        {
            foreach (var target in _hidden)
                if (target != null)
                    target.SetActive(true);
            _hidden.Clear();
        }
    }
}
