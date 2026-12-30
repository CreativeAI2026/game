using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲボスのバリア中に、周回路の上のポータルから撃ち出される弾（<see cref="KurageBossBarrier"/> の部品）。
    ///
    /// 流れ: ポータルがプレイヤーの方を向いて開き、口の中で弾が膨らむ（予兆）→ 衝撃波と共に撃ち出す →
    /// 飛びながら進む向きを少しだけプレイヤー側へ寄せる →
    /// パリィされたらバリアへ自動で飛ぶ / ガードされたら消える / 防げなければダメージを与えて消える /
    /// 地面・壁に当たったら消える（弾き返した弾は必ずバリアへ届くよう、地面・壁をすり抜ける）。
    /// 寄せるのはわずかにとどめ、横へ大きく動けば避けられるようにする。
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

        [Header("見た目")]
        [Tooltip("ポータル。開閉は大きさで表す。+Y が口の向き（ルートの +Y をプレイヤーへ向ける）")]
        [SerializeField]
        private Transform _portal;

        [Tooltip("弾の見た目。ポータルの子にしない（飛んでいく間にポータルが閉じるため）")]
        [SerializeField]
        private Transform _ball;

        [Tooltip(
            "撃ち出す瞬間にポータルの口で出す衝撃波のエフェクト。+Y を撃つ向きに合わせて出す。空なら出さない"
        )]
        [SerializeField]
        private GameObject _fireEffect;

        [Tooltip(
            "防げずにプレイヤーに当たった時に出すエフェクト。+Y を弾の来た向き（プレイヤーから弾へ）に合わせて出す。空なら出さない"
        )]
        [SerializeField]
        private GameObject _playerHitEffect;

        [Tooltip(
            "飛んでいる弾が地面・壁に当たった時に出すエフェクト。+Y を面の外向きに合わせて出す。空なら出さない"
        )]
        [SerializeField]
        private GameObject _surfaceHitEffect;

        [Tooltip(
            "弾き返した弾がバリアに当たった時に、球の表面で出すエフェクト（KurageBossBarrierHitEffect 付き）。"
                + "+Y を表面の外向きに合わせて出す。割れる回は割れる演出に任せて出さない。空なら出さない"
        )]
        [SerializeField]
        private KurageBossBarrierHitEffect _barrierHitEffect;

        [Tooltip("ポータルが開き切る・閉じ切るまで（秒）")]
        [SerializeField, Min(0.01f)]
        private float _portalOpenDuration = 0.25f;

        [Tooltip("予兆の間に、弾がポータルの口から前へ出てくる距離（m）")]
        [SerializeField, Min(0f)]
        private float _emergeDistance = 1f;

        [Header("動き")]
        [Tooltip(
            "ポータルが開いてから撃ち出すまで（秒）。敵の攻撃の溜めに合わせて1〜2秒。弾はこの間に膨らむ"
        )]
        [SerializeField, Range(1f, 2f)]
        private float _telegraphDuration = 1f;

        [Tooltip("弾の速さ（m/秒）。周回路からプレイヤーまでは約10〜45m")]
        [SerializeField, Min(0.1f)]
        private float _speed = 30f;

        [Tooltip(
            "飛んでいる間に、進む向きをプレイヤー側へ寄せる速さの上限（度/秒）。大きくすると避けられなくなる"
        )]
        [SerializeField, Min(0f)]
        private float _homingDegreesPerSecond = 12f;

        [Tooltip(
            "狙う所の、プレイヤーの足元からの高さ（m）。プレイヤーは2.5倍の大きさで、胸は約3.2m"
        )]
        [SerializeField]
        private float _aimHeight = 3.2f;

        [Tooltip("弾き返した弾がバリアへ向かう速さ（m/秒）")]
        [SerializeField, Min(0.1f)]
        private float _returnSpeed = 40f;

        [Header("当たり")]
        [Tooltip("プレイヤーの体に当たったとみなす、弾の中心からの距離（m）")]
        [SerializeField, Min(0.01f)]
        private float _hitRadius = 0.6f;

        [Tooltip(
            "飛んでいる弾が当たると消える物のレイヤー（地面・壁など）。弾き返した弾は当たらない"
        )]
        [SerializeField]
        private LayerMask _surfaceLayers;

        [Tooltip(
            "地面・壁に当たったとみなす、弾の中心からの距離（m）。見た目より小さくして、かすっただけでは消えないようにする"
        )]
        [SerializeField, Min(0.01f)]
        private float _surfaceHitRadius = 0.5f;

        [Tooltip("外れた弾が消えるまでに飛ぶ距離（m）")]
        [SerializeField, Min(1f)]
        private float _maxTravelDistance = 80f;

        private IKurageBossEnergyBallShooter _owner;
        private KurageBossEnergyBallTarget _target;
        private Vector3 _portalBaseScale;
        private Vector3 _ballBaseScale;
        private Phase _phase;
        private float _timer;
        private float _portalOpen;
        private Vector3 _direction;
        private float _travelled;

        // ポータルの +Y（口）を前（+Z）へ倒す回転。ルートを LookRotation で向けると口がその向きを向く
        private static readonly Quaternion MouthToForward = Quaternion.Euler(90f, 0f, 0f);

        private Vector3 AimPoint => _target.Root.position + Vector3.up * _aimHeight;

        private void Awake()
        {
            Assert.IsNotNull(_portal, $"{name}: ポータルが設定されていません");
            Assert.IsNotNull(_ball, $"{name}: 弾の見た目が設定されていません");
            _portalBaseScale = _portal.localScale;
            _ballBaseScale = _ball.localScale;
        }

        /// <summary>ポータルを開いて予兆を始める。</summary>
        /// <param name="owner">撃ち手。弾き返された弾はここへ向かう</param>
        /// <param name="target">撃つ相手</param>
        /// <param name="portalPosition">ポータルを開く所（周回路の上）</param>
        public void Begin(
            IKurageBossEnergyBallShooter owner,
            KurageBossEnergyBallTarget target,
            Vector3 portalPosition
        )
        {
            _owner = owner;
            _target = target;
            transform.position = portalPosition;
            _phase = Phase.Charging;
            _timer = 0f;
            _portalOpen = 0f;
            _travelled = 0f;
            _ball.gameObject.SetActive(true);
            _ball.localScale = Vector3.zero;
            FacePortalToPlayer();
            _ball.position = portalPosition;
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

            // ポータルは予兆の間だけ開き、撃ち出したら閉じる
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
            // 溜めの間はポータルがプレイヤーを向き続ける（撃つ向きと口の向きを揃える）
            FacePortalToPlayer();
            float progress = Mathf.Clamp01(_timer / _telegraphDuration);
            Vector3 mouth = transform.up;
            _ball.localScale = _ballBaseScale * progress;
            _ball.position = transform.position + mouth * (_emergeDistance * progress);
            if (progress < 1f)
                return;

            _direction = (AimPoint - _ball.position).normalized;
            _phase = Phase.Flying;
            PlayEffect(
                _fireEffect,
                _ball.position,
                Quaternion.FromToRotation(Vector3.up, _direction)
            );
            _owner.Sounds.PlayBallFire(_ball.position);
        }

        private void UpdateFlying(float deltaTime)
        {
            Vector3 toAim = AimPoint - _ball.position;
            // 追い越した後まで寄せると、プレイヤーの後ろで向きを変えて戻ってくるため、前にいる間だけ寄せる
            if (Vector3.Dot(toAim, _direction) > 0f)
            {
                _direction = Vector3.RotateTowards(
                    _direction,
                    toAim.normalized,
                    _homingDegreesPerSecond * Mathf.Deg2Rad * deltaTime,
                    0f
                );
            }

            float step = _speed * deltaTime;
            Vector3 previous = _ball.position;
            _ball.position += _direction * step;
            _travelled += step;

            Vector3 closest = _target.Body.ClosestPoint(_ball.position);
            if ((closest - _ball.position).sqrMagnitude <= _hitRadius * _hitRadius)
            {
                HitPlayer(closest);
                return;
            }

            // 1フレームで進む間に地面・壁があれば、そこで消す（すり抜けて飛び続けると不自然なため）
            if (
                Physics.SphereCast(
                    previous,
                    _surfaceHitRadius,
                    _direction,
                    out RaycastHit hit,
                    step,
                    _surfaceLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                PlayEffect(
                    _surfaceHitEffect,
                    hit.point,
                    Quaternion.FromToRotation(Vector3.up, hit.normal)
                );
                Disappear();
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
                    PlayEffect(
                        _playerHitEffect,
                        hitPoint,
                        Quaternion.FromToRotation(Vector3.up, -_direction)
                    );
                    break;
            }
            _owner.Sounds.PlayBallHit(_ball.position);
            // ガードした時の演出は剣の側が出す
            Disappear();
        }

        private void UpdateReturning(float deltaTime)
        {
            // ボスが動いても当たるよう、毎フレーム今のバリアの中心へ向かう
            Vector3 toCenter = _owner.Center - _ball.position;
            float step = _returnSpeed * deltaTime;
            if (toCenter.magnitude - step <= _owner.ShieldRadius)
            {
                _owner.OnReturnedBallHit();
                // 最後の1回で割れた時は、バリア側が全部の弾を消す（Vanish）ので二重に消さない
                if (_phase == Phase.Returning)
                    Disappear();
                if (_owner.IsActive)
                    PlayBarrierHitEffect(-toCenter.normalized);
                return;
            }
            _ball.position += toCenter.normalized * step;
        }

        // 割れるまでの手応えとして、当たった所の球の表面に、当たった回数に合わせたひびを出す
        private void PlayBarrierHitEffect(Vector3 outward)
        {
            if (_barrierHitEffect == null)
                return;
            GameObject effect = EffectPool.Spawn(
                _barrierHitEffect.gameObject,
                _owner.Center + outward * _owner.ShieldRadius,
                Quaternion.FromToRotation(Vector3.up, outward)
            );
            effect
                .GetComponent<KurageBossBarrierHitEffect>()
                .ShowHit(_owner.ParryCount, _owner.ParriesToBreak);
        }

        private void FacePortalToPlayer()
        {
            Vector3 toPlayer = AimPoint - transform.position;
            if (toPlayer.sqrMagnitude > Mathf.Epsilon)
                transform.rotation = Quaternion.LookRotation(toPlayer) * MouthToForward;
        }

        // 弾を隠し、ポータルが閉じ切ってからプールへ戻る
        private void Disappear()
        {
            _phase = Phase.Gone;
            _ball.gameObject.SetActive(false);
        }

        private void ApplyPortalOpen() => _portal.localScale = _portalBaseScale * _portalOpen;

        private static void PlayEffect(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab != null)
                EffectPool.Play(prefab, position, rotation);
        }
    }
}
