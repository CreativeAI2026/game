using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 会話で自分の台詞が出ている間、体を少し動かして話している感じを出す(会話用のアニメーションが無い人物用)。
    /// 人型は頭のうなずき・胸のひねり・両腕の身振りを、Animator が姿勢を書いたあとに上乗せする。
    /// 身振りは同じ調子の繰り返しにならないよう、なめらかな乱数(パーリンノイズ)で手を上げ下げし、台詞ごとに出方を変える。
    /// 骨の無い人物(ハリボテなど)は、体(<see cref="_body"/>)を傾けて弾ませる。体は Animator が戻さないので、元の姿勢から付け直す。
    /// 誰の台詞かは立ち絵の名前の頭(<see cref="_portraitPrefix"/>)で見分ける(<see cref="EventSpeech"/>)。
    /// 剣を構えている間(<see cref="EventPlayerStance"/>)は、構えた手がぶれないよう腕は動かさない。
    /// </summary>
    // 首を向ける処理(HeadLookController など)のあとに上乗せする。
    [DefaultExecutionOrder(100)]
    public sealed class EventTalkMotion : MonoBehaviour
    {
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

        [Tooltip("身振りで少し前へ出す右の上腕(人型なら Animator から取る)")]
        [SerializeField]
        private Transform _rightUpperArm;

        [Tooltip("ときどき添える左の前腕(人型なら Animator から取る)")]
        [SerializeField]
        private Transform _leftForearm;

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

        [Tooltip(
            "体(_body)を揺らす台詞の立ち絵。空ならどの台詞でも揺らす。喜んでいる台詞だけ揺らすときに並べる"
        )]
        [SerializeField]
        private string[] _bodyPortraits = System.Array.Empty<string>();

        [Tooltip(
            "この人物(EventCharacterPresence の人物の名前)が近くに出ているときだけ手振りをする。空ならいつでも。独り言で手を振らないため"
        )]
        [SerializeField]
        private string[] _gestureWith = System.Array.Empty<string>();

        [Tooltip("上の人物を「近くにいる」とみなす距離(m)")]
        [SerializeField, Min(0f)]
        private float _gestureRadius = 25f;

        private Vector3 _bodyBasePosition;
        private Quaternion _bodyBaseRotation;
        private bool _bodyMoved; // 体を元の姿勢からずらしている
        private Renderer[] _renderers = System.Array.Empty<Renderer>(); // Animator の見た目(映っているかを見る)

        private void Awake()
        {
            if (_animator != null)
                _renderers = _animator.GetComponentsInChildren<Renderer>(true);
            if (_animator != null && _animator.isHuman)
            {
                if (_head == null)
                    _head = _animator.GetBoneTransform(HumanBodyBones.Head);
                if (_chest == null)
                    _chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
                if (_rightForearm == null)
                    _rightForearm = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                if (_rightUpperArm == null)
                    _rightUpperArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                if (_leftForearm == null)
                    _leftForearm = _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            }
            if (_body != null)
                _body.GetLocalPositionAndRotation(out _bodyBasePosition, out _bodyBaseRotation);
        }

        private void LateUpdate()
        {
            if (
                BonesRefreshed()
                && EventSpeech.TryGet(_portraitPrefix, Time.time, out var weight, out var elapsed)
            )
                ApplyPose(
                    weight,
                    elapsed,
                    EventSpeech.LineSeed,
                    !EventPlayerStance.IsHolding(_animator) && GesturesNow(),
                    MovesBodyFor(EventSpeech.LinePortrait)
                );
            else if (_bodyMoved)
                ApplyPose(0f, 0f, 0f);
        }

        /// <summary>
        /// 話し始めから <paramref name="time"/> 秒の動きを、強さ <paramref name="weight"/>(0〜1)で付ける。
        /// <paramref name="seed"/> は台詞ごとに変える値で、身振りの出方を変える。骨には今の姿勢へ上乗せし、体は元の姿勢から付け直す。
        /// <paramref name="moveArms"/> が false なら腕の身振りを付けない(構えている間など)。
        /// <paramref name="moveBody"/> が false なら体を揺らさず、元の姿勢に置く。
        /// </summary>
        public void ApplyPose(
            float weight,
            float time,
            float seed,
            bool moveArms = true,
            bool moveBody = true
        )
        {
            var root = transform;
            if (_body != null)
            {
                var bodyWeight = moveBody ? weight : 0f;
                var tilt = Mathf.Sin(2f * Mathf.PI * 1.5f * time) * _bodyTiltDegrees * bodyWeight;
                var bob = Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 3f * time)) * _bodyBob * bodyWeight;
                _body.SetLocalPositionAndRotation(
                    _bodyBasePosition + Vector3.up * bob,
                    Quaternion.AngleAxis(tilt, Vector3.forward) * _bodyBaseRotation
                );
                _bodyMoved = bodyWeight > 0f;
            }
            if (weight <= 0f)
                return;

            Rotate(_head, root.right, Swing(time * 2.2f, seed + 3f) * _nodDegrees * weight);
            Rotate(
                _head,
                root.forward,
                Swing(time * 0.6f, seed + 9f) * _nodDegrees * 0.6f * weight
            );
            Rotate(_chest, root.up, Swing(time * 0.5f, seed + 5f) * _twistDegrees * weight);
            if (!moveArms)
                return;

            // 右手は話し出しで一度上げ、あとは乱数が高いときだけ上げる(低い間は下ろして休む)。左手はときどき添える。
            var opening =
                time < OpeningSeconds ? Mathf.Sin(Mathf.PI * time / OpeningSeconds) * 0.8f : 0f;
            var right = Mathf.Max(Raise(time * 0.8f, seed + 0.5f, 0.4f), opening);
            var left = Raise(time * 0.7f, seed + 17.3f, 0.5f) * 0.7f;
            Rotate(_rightForearm, root.right, -right * _gestureDegrees * weight);
            Rotate(_rightUpperArm, root.right, -right * _gestureDegrees * 0.3f * weight);
            Rotate(_leftForearm, root.right, -left * _gestureDegrees * weight);
        }

        // Animator がこのフレームに骨の姿勢を書き直したか。映っていない間(CullUpdateTransforms)は書き直さないので、
        // 上乗せすると回転が毎フレーム積み重なり、映った瞬間や影で首や腕がねじれて見える。
        private bool BonesRefreshed()
        {
            if (_animator == null || _renderers.Length == 0)
                return true;
            if (!_animator.isActiveAndEnabled)
                return false;
            if (_animator.cullingMode == AnimatorCullingMode.AlwaysAnimate)
                return true;
            foreach (var r in _renderers)
            {
                if (r != null && r.isVisible)
                    return true;
            }
            return false;
        }

        /// <summary>いま手振りをするか。手振りの相手を決めていれば、その誰かが近くに出ているときだけ。</summary>
        public bool GesturesNow() =>
            _gestureWith.Length == 0
            || EventCharacterPresence.AnyShownNear(
                _gestureWith,
                transform.position,
                _gestureRadius
            );

        /// <summary>その立ち絵の台詞で体を揺らすか。揺らす立ち絵を並べていなければ、どの台詞でも揺らす。</summary>
        public bool MovesBodyFor(string portrait) =>
            _bodyPortraits.Length == 0 || System.Array.IndexOf(_bodyPortraits, portrait) >= 0;

        // 話し出しで手を上げて下ろすまでの秒数
        private const float OpeningSeconds = 0.9f;

        // -1〜1 のなめらかな揺れ。
        private static float Swing(float t, float seed) => Mathf.PerlinNoise(t, seed) * 2f - 1f;

        // 0〜1 の手の上がり具合。乱数が from を超えたぶんだけ上げ、0.35 上で上げきる。
        private static float Raise(float t, float seed, float from) =>
            Mathf.SmoothStep(
                0f,
                1f,
                Mathf.InverseLerp(from, from + 0.35f, Mathf.PerlinNoise(t, seed))
            );

        // 人物の向きを基準にした軸で回す(骨ごとの向きの違いに左右されない)。
        private static void Rotate(Transform bone, Vector3 axis, float degrees)
        {
            if (bone != null)
                bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }
    }
}
