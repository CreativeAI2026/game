using System;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲボスの頭上のわっか(天使のわっか)を使う攻撃の、わっか自体の動き。
    /// 触手で掴む → 放す瞬間にその場で光の粒へほどけて消える → 少し後にプレイヤーの頭上で形づくられる(場所はこの時のプレイヤーの位置で決め、以後は追わない)
    /// → 避ける時間を待つ → プレイヤーの胸の高さまで下りる → その高さで少し待つ → 必ず半径を縮めて締める。
    /// 下りた時に内側にいたプレイヤーは、待つ間は輪の外へ出られない。締めた時に内側にいれば拘束し、いなければ締めた形のまま少し待ってから溶けて消える。
    /// 振りほどかれたら、その場ではじけて消える。消えた後は本体の頭上で形づくられて戻る。
    ///
    /// プレイヤーの拘束(操作の制限・レバガチャ・締め付けダメージ)は <see cref="KurageBossRingRestraint"/> の担当。
    /// 消える・現れる見た目(溶けるマテリアル・粒・オーラ)は <see cref="KurageBossHaloDissolveLook"/> の担当で、ここは割合と合図だけを出す。
    /// わっかのメッシュは原点が輪の中心に無いため、動かす間は輪の中心に置いた Pivot の子にして扱う。
    /// </summary>
    [RequireComponent(typeof(KurageBossSounds))]
    public sealed class KurageBossHaloRing : MonoBehaviour
    {
        private enum Phase
        {
            OnHead,
            Held,
            Vanishing,
            Hidden,
            Forming,
            Poised,
            Lowering,
            ChestHover,
            Squeezing,
            Restraining,
            MissHold,
            Returning,
        }

        /// <summary>わっかが消える・現れる時の見せ方。</summary>
        public enum DissolveMotion
        {
            None,

            /// <summary>粒になり、上へゆらゆら散りながら溶けて消える。</summary>
            Vanish,

            /// <summary>振りほどかれて、粒が外へはじけて消える。</summary>
            Burst,

            /// <summary>周りから粒が集まって形づくられる。</summary>
            Form,
        }

        [Header("参照")]
        [Tooltip("頭上のわっか(天使のわっか)に付けた RingRadiusDeformer")]
        [SerializeField]
        private RingRadiusDeformer _halo;

        [Tooltip("わっかを掴む触手の先端(1本目)。投げるまでの間、2本の真ん中にわっかを置く")]
        [SerializeField]
        private Transform _gripA;

        [Tooltip("わっかを掴む触手の先端(2本目)")]
        [SerializeField]
        private Transform _gripB;

        [Tooltip(
            "本体と一緒に動く節(モデルのアーマチュア)。頭上にある間、わっかはこれに付いて行く。"
                + "怯みのクリップは本体ごと揺らすが、わっかは投げで親を付け替えるためクリップでは動かさない"
        )]
        [SerializeField]
        private Transform _bodyAnchor;

        [Tooltip("触手に掴まれている間、触手の先端へ寄っていく速さ。大きいほどぴったり付く")]
        [SerializeField]
        private float _gripFollowSharpness = 12f;

        [Header("消える・現れる")]
        [Tooltip("粒になって溶けて消えるまで（秒）")]
        [SerializeField]
        private float _vanishDuration = 0.8f;

        [Tooltip("振りほどかれて、はじけて消えるまで（秒）")]
        [SerializeField]
        private float _burstDuration = 0.15f;

        [Tooltip("放して消えてから、プレイヤーの頭上で形づくられ始めるまで（秒）")]
        [SerializeField]
        private float _hiddenBeforePlayerDuration = 0.4f;

        [Tooltip("消えてから、本体の頭上で形づくられ始めるまで（秒）")]
        [SerializeField]
        private float _hiddenBeforeHeadDuration = 0.5f;

        [Tooltip("粒が集まって形づくられるまで（秒）")]
        [SerializeField]
        private float _formDuration = 0.6f;

        [Header("プレイヤーの頭上")]
        [Tooltip("形づくる高さ。プレイヤーの足元からの高さ（m）。体の高さ(約3.8m)の1.5倍")]
        [SerializeField]
        private float _formHeight = 5.7f;

        [Tooltip("形づくられてから下り始めるまで（秒）。避ける時間になる")]
        [SerializeField]
        private float _poiseDuration = 1.0f;

        [Tooltip("頭上から胸の高さまで下りる時間（秒）")]
        [SerializeField]
        private float _lowerDuration = 0.3f;

        [Header("締め付け")]
        [Tooltip("締め付けた時の輪の半径（m）。プレイヤーの胴回りに合わせる")]
        [SerializeField]
        private float _restraintRadius = 0.55f;

        [Tooltip("締め付ける高さ。プレイヤーの足元からの高さ（m）")]
        [SerializeField]
        private float _restraintHeight = 1.5f;

        [Tooltip(
            "胸の高さまで降りてから締め始めるまで待つ時間（秒）。降りた時に内側にいたプレイヤーは、この間は輪の外へ出られない"
        )]
        [SerializeField]
        private float _chestHoverDuration = 0.6f;

        [Tooltip("締め始めてから締め切るまで（秒）")]
        [SerializeField]
        private float _squeezeDuration = 0.2f;

        [Tooltip("捕まえられなかった時、締めた形のまま待ってから溶けて消え始めるまで（秒）")]
        [SerializeField]
        private float _missHoldDuration = 0.5f;

        [Tooltip("放す前に中断された(怯み等)時、触手の間から頭上へ戻る時間（秒）")]
        [SerializeField]
        private float _returnDuration = 1.0f;

        private KurageBossSounds _sounds;
        private Transform _pivot;
        private Transform _headParent;
        private Vector3 _headLocalPosition;
        private Quaternion _headLocalRotation;
        private Vector3 _headCenterInAnchor;
        private Vector3 _haloPositionInAnchor;
        private Quaternion _haloRotationInAnchor;

        private Phase _phase = Phase.OnHead;
        private float _timer;
        private Vector3 _from;
        private Vector3 _landing;
        private float _fromRadius;
        private Transform _player;
        private CharacterController _playerBody;
        private Func<Vector3> _pickLanding;

        // 消えた後、本体の頭上で形づくるか(false ならプレイヤーの頭上)
        private bool _formAtHead;
        private float _dissolveFrom;

        // 輪の内側にいるか。胸の高さに降りた時に内側なら待つ間は外へ出さない。締め始めた時に内側なら拘束する
        private bool _playerInside;
        private Vector3 _squeezeFrom;

        /// <summary>締め始めた時に内側にプレイヤーがいた。引数はプレイヤー。</summary>
        public event Action<Transform> Caught;

        /// <summary>締め始めた時に内側にプレイヤーがいなかった。</summary>
        public event Action Missed;

        /// <summary>頭上へ戻り切った。</summary>
        public event Action ReturnedToHead;

        /// <summary>わっかが消える・現れる見せ方を始めた。</summary>
        public event Action<DissolveMotion> DissolveStarted;

        public bool IsOnHead => _phase == Phase.OnHead;

        /// <summary>今の消える・現れる見せ方。消えも現れもしていない間は None。</summary>
        public DissolveMotion Motion { get; private set; }

        /// <summary>わっかの消えた割合。0 で全部見えていて、1 で全部消えている。</summary>
        public float DissolveAmount { get; private set; }

        /// <summary>粒が集まって形づくられるまで（秒）。</summary>
        public float FormDuration => _formDuration;

        /// <summary>頭上を離れている間の、輪の中心。形づくる間の粒はこれに付いて動く。</summary>
        public Transform Center => _pivot;

        private void Awake()
        {
            Assert.IsNotNull(_halo, $"{name}: わっか(RingRadiusDeformer)が設定されていません");
            Assert.IsNotNull(_gripA, $"{name}: わっかを掴む触手の先端(1本目)が設定されていません");
            Assert.IsNotNull(_gripB, $"{name}: わっかを掴む触手の先端(2本目)が設定されていません");
            Assert.IsNotNull(
                _bodyAnchor,
                $"{name}: 本体と一緒に動く節(アーマチュア)が設定されていません"
            );
            _sounds = GetComponent<KurageBossSounds>();
            Assert.IsNotNull(_sounds, $"{name}: KurageBossSounds が同じ GameObject にありません");

            Transform haloTransform = _halo.transform;
            _headParent = haloTransform.parent;
            _headLocalPosition = haloTransform.localPosition;
            _headLocalRotation = haloTransform.localRotation;
            // Animator が動かす前の、本体に対するわっかの置き場所
            _haloPositionInAnchor = _bodyAnchor.InverseTransformPoint(haloTransform.position);
            _haloRotationInAnchor =
                Quaternion.Inverse(_bodyAnchor.rotation) * haloTransform.rotation;
            _pivot = new GameObject($"{haloTransform.name}_Pivot").transform;
        }

        private void Start()
        {
            // 輪の中心は RingRadiusDeformer の Awake で決まるので、全員の Awake が終わった後に取る
            _headCenterInAnchor = _bodyAnchor.InverseTransformPoint(_halo.WorldCenter);
        }

        private void OnDestroy()
        {
            if (_pivot != null)
                Destroy(_pivot.gameObject);
        }

        /// <summary>触手がわっかを掴んだ(アニメーションイベント)。投げるまで触手の先端に付いて行く。</summary>
        public void Grab()
        {
            if (_phase != Phase.OnHead)
                return;
            DetachFromHead();
            EnterPhase(Phase.Held);
        }

        /// <summary>
        /// 触手が放す。その場で粒になって消え、少し後にプレイヤーの頭上で形づくられる。掴む前に呼ばれた場合は頭上から消える。
        /// </summary>
        /// <param name="player">捕まえる相手</param>
        /// <param name="pickLanding">形づくる時に呼び、その時の真下の地点(プレイヤーの足元をステージ内に収めた位置)を返す</param>
        public void Release(Transform player, Func<Vector3> pickLanding)
        {
            if (_phase == Phase.OnHead)
                DetachFromHead();
            else if (_phase != Phase.Held)
                return;

            _player = player;
            _playerBody = player != null ? player.GetComponent<CharacterController>() : null;
            _pickLanding = pickLanding;
            _playerInside = false;
            _formAtHead = false;
            _sounds.PlayRingThrow(_pivot.position);
            StartVanish(DissolveMotion.Vanish);
        }

        /// <summary>締めているわっかを振りほどかれた。その場ではじけて消え、本体の頭上で形づくられる。</summary>
        public void Break()
        {
            if (_phase is not (Phase.Squeezing or Phase.Restraining))
                return;
            _formAtHead = true;
            StartVanish(DissolveMotion.Burst);
            _sounds.PlayRingBreak(_pivot.position);
        }

        /// <summary>
        /// 頭上へ戻す(攻撃の中断・プレイヤーが倒れた時など)。放す前なら触手の間から戻し、放した後なら溶けて消えてから本体の頭上で形づくる。
        /// </summary>
        public void ReturnToHead()
        {
            switch (_phase)
            {
                case Phase.OnHead:
                case Phase.Returning:
                    return;

                case Phase.Held:
                    _from = _pivot.position;
                    _fromRadius = _halo.CurrentRadius;
                    EnterPhase(Phase.Returning);
                    return;

                case Phase.Vanishing:
                case Phase.Hidden:
                    // 消えている途中なので、現れる先だけを本体の頭上へ変える
                    _formAtHead = true;
                    return;

                case Phase.Forming when _formAtHead:
                    return;

                default:
                    _formAtHead = true;
                    StartVanish(DissolveMotion.Vanish);
                    return;
            }
        }

        private void LateUpdate()
        {
            // 掴んでいる触手の先端はアニメーションで動くので、Animator が姿勢を書いた後に追う
            _timer += Time.deltaTime;
            switch (_phase)
            {
                case Phase.OnHead:
                    FollowBody();
                    break;

                case Phase.Held:
                    Vector3 grip = (_gripA.position + _gripB.position) * 0.5f;
                    _pivot.position = Vector3.Lerp(
                        _pivot.position,
                        grip,
                        1f - Mathf.Exp(-_gripFollowSharpness * Time.deltaTime)
                    );
                    break;

                case Phase.Vanishing:
                    UpdateVanishing();
                    break;

                case Phase.Hidden:
                    float hidden = _formAtHead
                        ? _hiddenBeforeHeadDuration
                        : _hiddenBeforePlayerDuration;
                    if (_timer >= hidden)
                        StartForm();
                    break;

                case Phase.Forming:
                    UpdateForming();
                    break;

                case Phase.Poised:
                    if (_timer >= _poiseDuration)
                        EnterPhase(Phase.Lowering);
                    break;

                case Phase.Lowering:
                    UpdateLowering();
                    break;

                case Phase.ChestHover:
                    if (_playerInside)
                        ConfinePlayer();
                    if (_timer >= _chestHoverDuration)
                        StartSqueeze();
                    break;

                case Phase.Squeezing:
                    UpdateSqueezing();
                    break;

                case Phase.MissHold:
                    if (_timer >= _missHoldDuration)
                        ReturnToHead();
                    break;

                case Phase.Restraining:
                    FollowPlayer();
                    break;

                case Phase.Returning:
                    UpdateReturning();
                    break;
            }
        }

        /// <summary>今の場所で消え始める。現れかけの途中から消える時は、その時の割合から続ける。</summary>
        private void StartVanish(DissolveMotion motion)
        {
            _dissolveFrom = DissolveAmount;
            Motion = motion;
            EnterPhase(Phase.Vanishing);
            DissolveStarted?.Invoke(motion);
        }

        private void UpdateVanishing()
        {
            float duration = Motion == DissolveMotion.Burst ? _burstDuration : _vanishDuration;
            float t = Mathf.Clamp01(_timer / duration);
            DissolveAmount = Mathf.Lerp(_dissolveFrom, 1f, t);
            if (t < 1f)
                return;
            Motion = DissolveMotion.None;
            EnterPhase(Phase.Hidden);
        }

        /// <summary>消えている間に決めた場所(本体の頭上かプレイヤーの頭上)で、形づくり始める。</summary>
        private void StartForm()
        {
            _halo.ResetRadius();
            if (_formAtHead)
            {
                _pivot.position = HeadCenter;
            }
            else
            {
                // 場所はここで決めて以後は追わない(追い続けると避けられないため)
                _landing = _pickLanding();
                _pivot.position = _landing + Vector3.up * _formHeight;
                _sounds.PlayRingWarning(_pivot.position);
            }
            Motion = DissolveMotion.Form;
            EnterPhase(Phase.Forming);
            DissolveStarted?.Invoke(DissolveMotion.Form);
        }

        private void UpdateForming()
        {
            float t = Mathf.Clamp01(_timer / _formDuration);
            DissolveAmount = 1f - t;
            if (_formAtHead)
                _pivot.position = HeadCenter;
            if (t < 1f)
                return;

            Motion = DissolveMotion.None;
            if (_formAtHead)
                AttachToHead();
            else
                EnterPhase(Phase.Poised);
        }

        private void UpdateLowering()
        {
            float t = Mathf.Clamp01(_timer / _lowerDuration);
            Vector3 position = _landing;
            position.y = Mathf.Lerp(_landing.y + _formHeight, _landing.y + _restraintHeight, t * t);
            _pivot.position = position;

            if (t >= 1f)
                ArriveAtChestHeight();
        }

        /// <summary>胸の高さまで下りた。ここで内側にいたプレイヤーは、締めるまで輪の外へ出られない。</summary>
        private void ArriveAtChestHeight()
        {
            _sounds.PlayRingLand(_pivot.position);
            _playerInside = IsPlayerInside();
            EnterPhase(Phase.ChestHover);
        }

        /// <summary>中にプレイヤーがいてもいなくても、必ず締める。</summary>
        private void StartSqueeze()
        {
            _fromRadius = _halo.CurrentRadius;
            _squeezeFrom = _pivot.position;
            // 待つ間に自分から輪の中へ入ったプレイヤーも捕まえる(締める輪が体をすり抜けて見えないように)
            _playerInside = IsPlayerInside();
            EnterPhase(Phase.Squeezing);
            _sounds.PlayRingSqueeze(_pivot.position);

            if (_playerInside)
                Caught?.Invoke(_player);
            else
                Missed?.Invoke();
        }

        private void UpdateSqueezing()
        {
            float squeeze = Mathf.Clamp01(_timer / _squeezeDuration);
            _halo.SetRadius(Mathf.Lerp(_fromRadius, _restraintRadius, squeeze * squeeze));

            // 捕まえた時は、締めながら輪をプレイヤーの胸へ寄せる(輪の中心とプレイヤーの位置はずれているため)
            if (_playerInside && _player != null)
            {
                Vector3 chest = _player.position + Vector3.up * _restraintHeight;
                _pivot.position = Vector3.Lerp(
                    _squeezeFrom,
                    chest,
                    Mathf.SmoothStep(0f, 1f, squeeze)
                );
            }

            if (squeeze < 1f)
                return;
            EnterPhase(_playerInside ? Phase.Restraining : Phase.MissHold);
        }

        private bool IsPlayerInside()
        {
            if (_player == null)
                return false;
            Vector3 offset = _player.position - _pivot.position;
            offset.y = 0f;
            // 輪の管にかかっているだけなら外とみなす(ぎりぎりで逃げ切った扱い)
            float inner = _halo.CurrentRadius - _halo.TubeRadius;
            return offset.sqrMagnitude <= inner * inner;
        }

        /// <summary>輪を壁として、内側にいるプレイヤーを外へ出さない(輪の内側まで押し戻す)。</summary>
        private void ConfinePlayer()
        {
            if (_player == null)
                return;
            float bodyRadius = _playerBody != null ? _playerBody.radius : 0f;
            float limit = Mathf.Max(0f, _halo.CurrentRadius - _halo.TubeRadius - bodyRadius);
            Vector3 offset = _player.position - _pivot.position;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance <= limit || distance < 1e-4f)
                return;

            Vector3 push = offset * (limit / distance) - offset;
            if (_playerBody != null && _playerBody.enabled)
                _playerBody.Move(push);
            else
                _player.position += push;
        }

        private void FollowPlayer()
        {
            if (_player == null)
                return;
            _pivot.position = _player.position + Vector3.up * _restraintHeight;
        }

        private void UpdateReturning()
        {
            float t = Mathf.SmoothStep(0f, 1f, _timer / _returnDuration);
            _pivot.position = Vector3.Lerp(_from, HeadCenter, t);
            _halo.SetRadius(Mathf.Lerp(_fromRadius, _halo.OriginalRadius, t));

            if (_timer >= _returnDuration)
                AttachToHead();
        }

        private void DetachFromHead()
        {
            // 輪の中心に Pivot を置き、見た目の位置を変えずにわっかをその子にする
            _pivot.SetPositionAndRotation(_halo.WorldCenter, Quaternion.identity);
            _halo.transform.SetParent(_pivot, true);
        }

        private void AttachToHead()
        {
            Transform haloTransform = _halo.transform;
            haloTransform.SetParent(_headParent, false);
            haloTransform.SetLocalPositionAndRotation(_headLocalPosition, _headLocalRotation);
            _halo.ResetRadius();
            DissolveAmount = 0f;
            Motion = DissolveMotion.None;
            EnterPhase(Phase.OnHead);
            FollowBody();
            ReturnedToHead?.Invoke();
        }

        private Vector3 HeadCenter => _bodyAnchor.TransformPoint(_headCenterInAnchor);

        /// <summary>頭上にある間、本体(怯みで揺れる)に付いて行く。触手の根元がわっかから外れて見えないようにする。</summary>
        private void FollowBody()
        {
            _halo.transform.SetPositionAndRotation(
                _bodyAnchor.TransformPoint(_haloPositionInAnchor),
                _bodyAnchor.rotation * _haloRotationInAnchor
            );
        }

        private void EnterPhase(Phase phase)
        {
            _phase = phase;
            _timer = 0f;
        }
    }
}
