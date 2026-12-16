using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 同行する人物(ハリボテ)が、探索中にプレイヤーの斜め後ろの上を、少し遅れて追いかけて浮かぶようにする。
    /// 出し入れ(進行度・戦闘中に隠す・イベントで消す)は同じオブジェクトの <see cref="EventCharacterPresence"/> が決め、
    /// このコンポーネントは位置と向きだけを動かす。
    /// イベントの再生中は、イベント側(appearBeside / riseFrom など)が置くので動かさない。
    /// 隠れていた人物が出たとき、またプレイヤーが大きく離れたとき(別の階へ移ったなど)は、飛んでこず、その場でそばへ出す。
    /// </summary>
    [RequireComponent(typeof(EventCharacterPresence))]
    public sealed class CompanionFollower : MonoBehaviour
    {
        [Tooltip("プレイヤーから見た位置(右 / 上 / 前、m)。後ろにしたいので前はマイナス")]
        [SerializeField]
        private Vector3 _offset = new(0.9f, 2.8f, -1.8f);

        [Tooltip("追いつくまでのおおよその秒数。大きいほどゆっくり遅れて付いてくる")]
        [SerializeField, Min(0.01f)]
        private float _smoothTime = 0.35f;

        [Tooltip("向きを合わせる速さ(大きいほど素早く向く)")]
        [SerializeField, Min(0.1f)]
        private float _turnSpeed = 6f;

        [Tooltip("これより離れたら、追いかけずにその場でそばへ出す(m)")]
        [SerializeField, Min(1f)]
        private float _snapDistance = 12f;

        private EventCharacterPresence _presence;
        private Vector3 _velocity;
        private bool _needsSnap = true;

        /// <summary>プレイヤーの位置と向きから見た、追う目標の位置と向き(向きは水平のみ)。</summary>
        public static void TargetPose(
            Vector3 playerPosition,
            Quaternion playerRotation,
            Vector3 offset,
            out Vector3 position,
            out Quaternion rotation
        )
        {
            var yaw = Quaternion.Euler(0f, playerRotation.eulerAngles.y, 0f);
            position = playerPosition + yaw * offset;
            rotation = yaw;
        }

        private void Awake() => _presence = GetComponent<EventCharacterPresence>();

        private void LateUpdate()
        {
            var model = _presence.ModelRoot;
            // 隠れている間は動かさず、出たときにそばへ出す。
            if (model == null || !model.activeSelf)
            {
                _needsSnap = true;
                return;
            }
            // イベントの再生中は、イベントが置いた位置のままにする。
            if (EventPlayer.Playing != null)
                return;

            var player = PlayerRegistry.Current;
            if (player == null)
                return;

            TargetPose(
                player.transform.position,
                player.transform.rotation,
                _offset,
                out var targetPosition,
                out var targetRotation
            );

            if (_needsSnap || Vector3.Distance(transform.position, targetPosition) > _snapDistance)
            {
                transform.SetPositionAndRotation(targetPosition, targetRotation);
                _velocity = Vector3.zero;
                _needsSnap = false;
                return;
            }

            transform.GetPositionAndRotation(out var position, out var rotation);
            transform.SetPositionAndRotation(
                Vector3.SmoothDamp(position, targetPosition, ref _velocity, _smoothTime),
                Quaternion.Slerp(
                    rotation,
                    targetRotation,
                    1f - Mathf.Exp(-_turnSpeed * Time.deltaTime)
                )
            );
        }
    }
}
