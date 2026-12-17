using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲボスのバリア中に、地面のポータルから撃たれる弾（<see cref="KurageBossBarrier"/> の部品）。
    ///
    /// 流れ: ポータルが開き、弾が膨らみながら浮かぶ（予兆）→ 撃った時のプレイヤーの胸へ直進 →
    /// パリィされたらバリアへ自動で飛ぶ / ガードされたら消える / 防げなければダメージを与えて消える。
    /// 狙いは撃つ瞬間に固定し、飛んでいる間は追わない（避けることもできるようにする）。
    /// </summary>
    public sealed class KurageBossEnergyBall : MonoBehaviour
    {
        private enum Phase
        {
            Charging,
            Flying,
            Returning,
            Gone,
        }

        [Tooltip("地面に開くポータル。開閉は大きさで表す")]
        [SerializeField]
        private Transform _portal;

        [Tooltip("弾の見た目。ポータルの子にしない（飛んでいく間にポータルが閉じるため）")]
        [SerializeField]
        private Transform _ball;

        [Tooltip("ポータルが開き切る・閉じ切るまで（秒）")]
        [SerializeField, Min(0.01f)]
        private float _portalOpenDuration = 0.25f;

        [Tooltip("予兆の間に、弾がポータルから浮かび上がる高さ（m）")]
        [SerializeField, Min(0f)]
        private float _riseHeight = 3f;

        [Tooltip("プレイヤーの体に当たったとみなす、弾の中心からの距離（m）")]
        [SerializeField, Min(0.01f)]
        private float _hitRadius = 0.6f;

        [Tooltip("外れた弾が消えるまでに飛ぶ距離（m）")]
        [SerializeField, Min(1f)]
        private float _maxTravelDistance = 40f;

        private KurageBossBarrier _owner;
        private KurageBossEnergyBallTarget _target;
        private Vector3 _portalBaseScale;
        private Vector3 _ballBaseScale;
        private Phase _phase;
        private float _timer;
        private float _portalOpen;
        private Vector3 _direction;
        private float _travelled;

        private void Awake()
        {
            Assert.IsNotNull(_portal, $"{name}: ポータルが設定されていません");
            Assert.IsNotNull(_ball, $"{name}: 弾の見た目が設定されていません");
            _portalBaseScale = _portal.localScale;
            _ballBaseScale = _ball.localScale;
        }

        /// <summary>ポータルを開いて予兆を始める。</summary>
        /// <param name="portalPosition">ポータルを開く所（ステージの上面）</param>
        public void Begin(
            KurageBossBarrier owner,
            KurageBossEnergyBallTarget target,
            Vector3 portalPosition
        )
        {
            _owner = owner;
            _target = target;
            transform.SetPositionAndRotation(portalPosition, Quaternion.identity);
            _phase = Phase.Charging;
            _timer = 0f;
            _portalOpen = 0f;
            _travelled = 0f;
            _ball.gameObject.SetActive(true);
            _ball.position = portalPosition;
            _ball.localScale = Vector3.zero;
            ApplyPortalOpen();
        }

        /// <summary>すぐに消す（バリアが割れた・ボスが倒れた時）。</summary>
        public void Vanish()
        {
            _phase = Phase.Gone;
            _owner.Release(this);
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            _timer += deltaTime;

            // ポータルは予兆の間だけ開き、弾が飛び出したら閉じる
            float portalSpeed = deltaTime / _portalOpenDuration;
            _portalOpen = Mathf.Clamp01(
                _portalOpen + (_phase == Phase.Charging ? portalSpeed : -portalSpeed)
            );
            ApplyPortalOpen();

            switch (_phase)
            {
                case Phase.Charging:
                    UpdateCharging();
                    break;
                case Phase.Flying:
                    UpdateFlying(deltaTime);
                    break;
                case Phase.Returning:
                    UpdateReturning(deltaTime);
                    break;
                case Phase.Gone:
                    if (_portalOpen <= 0f)
                        _owner.Release(this);
                    break;
            }
        }

        private void UpdateCharging()
        {
            float progress = Mathf.Clamp01(_timer / _owner.TelegraphDuration);
            _ball.localScale = _ballBaseScale * progress;
            _ball.position = transform.position + Vector3.up * (_riseHeight * progress);
            if (progress < 1f)
                return;

            // 狙いは撃つ瞬間に固定する。飛んでいる間も追うと避けられなくなる
            Vector3 aim = _target.Root.position + Vector3.up * _owner.AimHeight;
            _direction = (aim - _ball.position).normalized;
            _phase = Phase.Flying;
        }

        private void UpdateFlying(float deltaTime)
        {
            float step = _owner.BallSpeed * deltaTime;
            _ball.position += _direction * step;
            _travelled += step;

            Vector3 closest = _target.Body.ClosestPoint(_ball.position);
            if ((closest - _ball.position).sqrMagnitude <= _hitRadius * _hitRadius)
            {
                HitPlayer(closest);
                return;
            }

            if (_travelled >= _maxTravelDistance)
                Disappear();
        }

        private void HitPlayer(Vector3 hitPoint)
        {
            float damage = _owner.BallDamage;
            switch (_target.Block(damage, hitPoint, _owner.MashInterval))
            {
                case SwordBlockResult.Parried:
                    _phase = Phase.Returning;
                    return;
                case SwordBlockResult.None:
                    _target.Status.TakeDamage(damage, false);
                    break;
            }
            Disappear();
        }

        private void UpdateReturning(float deltaTime)
        {
            // ボスが動いても当たるよう、毎フレーム今のバリアの中心へ向かう
            Vector3 toCenter = _owner.Center - _ball.position;
            float step = _owner.ReturnSpeed * deltaTime;
            if (toCenter.magnitude - step <= _owner.ShieldRadius)
            {
                _owner.OnReturnedBallHit();
                // 3回目で割れた時は、バリア側が全部の弾を消す（Vanish）ので二重に消さない
                if (_phase == Phase.Returning)
                    Disappear();
                return;
            }
            _ball.position += toCenter.normalized * step;
        }

        // 弾を隠し、ポータルが閉じ切ってからプールへ戻る
        private void Disappear()
        {
            _phase = Phase.Gone;
            _ball.gameObject.SetActive(false);
        }

        private void ApplyPortalOpen() => _portal.localScale = _portalBaseScale * _portalOpen;
    }
}
