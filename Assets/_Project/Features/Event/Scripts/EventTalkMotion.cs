using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 会話で自分の台詞が出ている間、体を少し動かして話している感じを出す(会話用のアニメーションが無い人物用)。
    /// 人型は頭のうなずき・胸のひねり・右の前腕の身振りを、Animator が姿勢を書いたあとに上乗せする。
    /// 骨の無い人物(ハリボテなど)は、体(<see cref="_body"/>)を傾けて弾ませる。体は Animator が戻さないので、元の姿勢から付け直す。
    /// 誰の台詞かは立ち絵の名前の頭(<see cref="_portraitPrefix"/>)で見分ける(<see cref="EventSpeech"/>)。
    /// </summary>
    // 首を向ける処理(HeadLookController など)のあとに上乗せする。
    [DefaultExecutionOrder(100)]
    public sealed class EventTalkMotion : MonoBehaviour
    {
        /// <summary>身振りで手がいちばん上がる、話し始めからの秒数。</summary>
        public const float GesturePeakSeconds = 1f;

        [Tooltip("自分の台詞の立ち絵の名前の頭(例: aoi_)")]
        [SerializeField]
        private string _portraitPrefix = "";

        [Tooltip("人型の骨を取る Animator。空なら頭・胸・前腕の欄をそのまま使う")]
        [SerializeField]
        private Animator _animator;

        [Tooltip("うなずかせる頭(人型なら Animator から取る)")]
        [SerializeField]
        private Transform _head;

        [Tooltip("ひねる胸(人型なら Animator から取る)")]
        [SerializeField]
        private Transform _chest;

        [Tooltip("身振りで上げる右の前腕(人型なら Animator から取る)")]
        [SerializeField]
        private Transform _rightForearm;

        [Tooltip("傾けて弾ませる体(骨の無い人物用)。空なら使わない")]
        [SerializeField]
        private Transform _body;

        [SerializeField, Min(0f)]
        private float _nodDegrees = 6f;

        [SerializeField, Min(0f)]
        private float _twistDegrees = 3f;

        [SerializeField, Min(0f)]
        private float _gestureDegrees = 45f;

        [SerializeField, Min(0f)]
        private float _bodyTiltDegrees = 6f;

        [Tooltip("体を弾ませる高さ(体の親から見た長さ)")]
        [SerializeField, Min(0f)]
        private float _bodyBob = 0.05f;

        private Vector3 _bodyBasePosition;
        private Quaternion _bodyBaseRotation;
        private bool _bodyMoved; // 体を元の姿勢からずらしている

        private void Awake()
        {
            if (_animator != null && _animator.isHuman)
            {
                if (_head == null)
                    _head = _animator.GetBoneTransform(HumanBodyBones.Head);
                if (_chest == null)
                    _chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
                if (_rightForearm == null)
                    _rightForearm = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            }
            if (_body != null)
                _body.GetLocalPositionAndRotation(out _bodyBasePosition, out _bodyBaseRotation);
        }

        private void LateUpdate()
        {
            if (EventSpeech.TryGet(_portraitPrefix, Time.time, out var weight, out var elapsed))
                ApplyPose(weight, elapsed);
            else if (_bodyMoved)
                ApplyPose(0f, 0f);
        }

        /// <summary>
        /// 話し始めから <paramref name="time"/> 秒の動きを、強さ <paramref name="weight"/>(0〜1)で付ける。
        /// 骨には今の姿勢へ上乗せし、体は元の姿勢から付け直す。
        /// </summary>
        public void ApplyPose(float weight, float time)
        {
            var root = transform;
            if (_body != null)
            {
                var tilt = Mathf.Sin(2f * Mathf.PI * 1.5f * time) * _bodyTiltDegrees * weight;
                var bob = Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 3f * time)) * _bodyBob * weight;
                _body.SetLocalPositionAndRotation(
                    _bodyBasePosition + Vector3.up * bob,
                    Quaternion.AngleAxis(tilt, Vector3.forward) * _bodyBaseRotation
                );
                _bodyMoved = weight > 0f;
            }
            if (weight <= 0f)
                return;

            // うなずきは速い波に遅い波を掛けて、同じ調子で繰り返さないようにする。
            var nod =
                Mathf.Sin(2f * Mathf.PI * 2f * time)
                * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 0.55f * time))
                * _nodDegrees
                * weight;
            Rotate(_head, root.right, nod);
            Rotate(
                _chest,
                root.up,
                Mathf.Sin(2f * Mathf.PI * 0.8f * time) * _twistDegrees * weight
            );

            // 身振り: 前腕を体の前へ持ち上げて戻す(GesturePeakSeconds で一番上)。
            var gesture = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * time / GesturePeakSeconds);
            Rotate(_rightForearm, root.right, -gesture * _gestureDegrees * weight);
        }

        // 人物の向きを基準にした軸で回す(骨ごとの向きの違いに左右されない)。
        private static void Rotate(Transform bone, Vector3 axis, float degrees)
        {
            if (bone != null)
                bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }
    }
}
