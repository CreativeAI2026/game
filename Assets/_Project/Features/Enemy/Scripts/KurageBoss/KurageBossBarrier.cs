using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Pool;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲボスのバリアの中身。バリアを張っている間、ボスはプレイヤーの攻撃をはじいてHPを回復し続け、
    /// 周回路の上に開くポータルから弾（<see cref="KurageBossEnergyBall"/>）を撃つ。
    /// 弾をパリィすると自動でバリアへ飛んでいき、決まった回数当たるとバリアが割れる。
    ///
    /// 急ぐほど防御の早押しが増える場面を作り、焦り度の「スパム」（何も防がなかった防御の押下）を引き出す狙い。
    /// 弾き返しは自動なので、弓の照準（ジッター）は汚さない。連打で返せないよう、弾の判定は
    /// <see cref="SwordController.ReceiveProjectile"/> が連打をガード扱いにする。
    ///
    /// プレイヤーの攻撃は、TBoss の防御と同じ受け口（<see cref="IPlayerAttackGuard"/>）で受け止める。
    /// 攻撃側はボスの体の当たり判定と同じ GameObject からこの受け口を探すので、ボスの一番上に置く。
    /// ボスの動き（止まって待つ・割れたら怯む）は KurageBossBarrierState の担当。
    /// </summary>
    [RequireComponent(typeof(EnemyStatus))]
    [RequireComponent(typeof(KurageBossSounds))]
    [RequireComponent(typeof(KurageBossOrbitMover))]
    public sealed class KurageBossBarrier
        : MonoBehaviour,
            IPlayerAttackGuard,
            IKurageBossEnergyBallShooter
    {
        [Header("見た目")]
        [Tooltip(
            "バリアを張っている間だけ表示する、ボスの子のオブジェクト。見た目は仮なので差し替えてよい"
        )]
        [SerializeField]
        private GameObject _shield;

        [Tooltip("バリアを張る時にバリアの中心で出すエフェクト。空なら出さない")]
        [SerializeField]
        private GameObject _raiseEffect;

        [Tooltip(
            "バリアを張ってから球を表示するまで（秒）。張るエフェクトの光が球の表面へ集まり、表面が光る瞬間に合わせる"
        )]
        [SerializeField, Min(0f)]
        private float _shieldShowDelay = 1.28f;

        [Tooltip(
            "プレイヤーの攻撃をはじいた時に、バリアの表面で出すエフェクト。+Y を表面の外向きに合わせて出す。空なら出さない"
        )]
        [SerializeField]
        private GameObject _repelEffect;

        [Tooltip(
            "バリアが割れた時に、バリアの中心で出すエフェクト。中断（ボスが倒れた時など）では出さない。空なら出さない"
        )]
        [SerializeField]
        private GameObject _breakEffect;

        [Tooltip(
            "弾のプレハブ（ポータルと弾の組）。弾の速さ・曲がり方・エフェクトはこのプレハブで設定する"
        )]
        [SerializeField]
        private KurageBossEnergyBall _ballPrefab;

        [Tooltip(
            "バリアの中心の、ボスの位置（ピボット）からの高さ（m）。弾き返した弾はここへ向かう"
        )]
        [SerializeField]
        private float _centerHeight = 3f;

        [Tooltip(
            "バリアの半径（m）。弾き返した弾が当たったとみなす距離と、はじいたエフェクトを出す位置に使う。球（_shield）の当たり判定の半径と揃える"
        )]
        [SerializeField, Min(0.1f)]
        private float _shieldRadius = 4f;

        [Header("割れるまで")]
        [Tooltip("バリアが割れるまでに、弾き返した弾を当てる回数")]
        [SerializeField, Min(1)]
        private int _parriesToBreak = 3;

        [Header("回復")]
        [Tooltip("バリアを張っている間に、1秒あたり回復する量（最大HPに対する割合）")]
        [SerializeField, Range(0f, 0.1f)]
        private float _healRatioPerSecond = 0.015f;

        [Tooltip("回復中に表示するオーラエフェクト")]
        [SerializeField]
        private ParticleSystem _auraEffect;

        [Header("弾の撃ち方")]
        [Tooltip("バリアを張ってから最初の弾のポータルが開くまで（秒）。張る動きの溜め")]
        [SerializeField, Min(0f)]
        private float _raiseDuration = 1.5f;

        [Tooltip("次の弾のポータルが開くまでの間隔（秒）。毎回この範囲から選び、慣れを防ぐ")]
        [SerializeField]
        private Vector2 _shotIntervalRange = new Vector2(1.2f, 2f);

        [Tooltip(
            "HPの段階（0 が最初の段階）ごとの、2発続けて撃つ確率。段階の数より短ければ最後の値を使う"
        )]
        [SerializeField]
        private float[] _doubleShotProbabilityByPhase = { 0f, 0f, 0.3f };

        [Tooltip(
            "2発続けて撃つ時の、2発目のポータルが開くまでの遅れ（秒）。2発目は別の方角から撃つ"
        )]
        [SerializeField, Min(0f)]
        private float _doubleShotDelay = 0.4f;

        [Tooltip(
            "ステージの中心から見て、前の弾とポータルの方角をこれ以上離す（度）。同じ方向から続けて来るのを防ぐ"
        )]
        [SerializeField, Range(0f, 180f)]
        private float _minAngleFromLastShot = 60f;

        [Tooltip(
            "ポータルを開く高さ。ステージ上面からの高さ（m）。プレイヤーは2.5倍の大きさで、胸は約3.2m"
        )]
        [SerializeField]
        private float _portalHeight = 3.2f;

        [Header("弾の当たり")]
        [Tooltip("弾のダメージ。ボスの攻撃力に掛ける倍率")]
        [SerializeField, Min(0f)]
        private float _ballDamageMultiplier = 0.6f;

        [Tooltip(
            "これより短い間隔で防御を押し直し、前の押下が何も防いでいなければ、連打とみなしてパリィにしない（秒）"
        )]
        [SerializeField, Min(0f)]
        private float _mashInterval = 0.5f;

        // 回復は毎フレームでなくこの間隔でまとめて行う（EnemyStatus.Heal が呼ぶたびにログを出すため）
        private const float HealTickInterval = 0.5f;

        // 位置を選び直す回数の上限。前の弾と離れた方角が見つからなければ最後に選んだ方角を使う
        private const int MaxPlacementAttempts = 8;

        // 球の表面で当たったとみなす、表面から内側への幅（m）。
        // 体の当たり判定の最も外側（中心から約9.4m）より外に収め、球を抜けて体に当たった分と見分ける
        private const float ShieldSurfaceTolerance = 0.3f;

        private const int BallPoolCapacity = 4;
        private const int BallPoolMaxSize = 8;

        private EnemyStatus _status;
        private KurageBossSounds _sounds;
        private KurageBossOrbitMover _mover;
        private ObjectPool<KurageBossEnergyBall> _ballPool;
        private readonly List<KurageBossEnergyBall> _activeBalls = new();
        private KurageBossEnergyBallTarget _target;
        private KurageBossBarrierPlayerPush _playerPush;

        private float _doubleShotProbability;
        private float _nextShotTime;
        private float _pendingSecondShotTime = float.PositiveInfinity;
        private float _healTimer;
        private float _lastShotAngle = float.NaN;
        private float _shieldShowTime;

        /// <summary>バリアが割れた（この後、ボスは怯む）。中断（<see cref="Cancel"/>）では呼ばない。</summary>
        public event Action Broken;

        /// <summary>バリアを張っている間か。</summary>
        public bool IsActive { get; private set; }

        /// <summary>今のバリアに、弾き返した弾を当てた回数。</summary>
        public int ParryCount { get; private set; }

        /// <summary>バリアが割れるまでに当てる回数。</summary>
        public int ParriesToBreak => _parriesToBreak;

        /// <summary>弾き返した弾が向かう所（バリアの中心）。</summary>
        public Vector3 Center => transform.position + Vector3.up * _centerHeight;

        /// <summary>バリアの半径（m）。</summary>
        public float ShieldRadius => _shieldRadius;

        /// <summary>弾が当たった時のダメージ。</summary>
        public float BallDamage => _status.CurrentAttackPower * _ballDamageMultiplier;

        /// <summary>連打とみなす押し直しの間隔（秒）。</summary>
        public float MashInterval => _mashInterval;

        public KurageBossSounds Sounds => _sounds;

        private void Awake()
        {
            Assert.IsNotNull(_shield, $"{name}: バリアの見た目（_shield）が設定されていません");
            Assert.IsNotNull(_ballPrefab, $"{name}: 弾のプレハブが設定されていません");
            Assert.IsTrue(
                _doubleShotProbabilityByPhase.Length > 0,
                $"{name}: 段階ごとの2発続けて撃つ確率が1つもありません"
            );

            var shieldCollider = _shield.GetComponent<SphereCollider>();
            Assert.IsNotNull(
                shieldCollider,
                $"{name}: バリアの球に当たり判定（SphereCollider）がありません"
            );
            Assert.AreApproximatelyEqual(
                _shieldRadius,
                shieldCollider.radius * _shield.transform.lossyScale.x,
                0.01f,
                $"{name}: バリアの半径と、球の当たり判定の半径が合っていません"
            );

            _status = GetComponent<EnemyStatus>();
            _sounds = GetComponent<KurageBossSounds>();
            _mover = GetComponent<KurageBossOrbitMover>();
            _shield.SetActive(false);

            _ballPool = new ObjectPool<KurageBossEnergyBall>(
                createFunc: () => Instantiate(_ballPrefab),
                actionOnGet: ball => ball.gameObject.SetActive(true),
                // 再生を止める・シーンを閉じる時は、弾がボスより先に破棄されてから End で戻ってくることがある
                actionOnRelease: ball =>
                {
                    if (ball != null)
                        ball.gameObject.SetActive(false);
                },
                actionOnDestroy: ball =>
                {
                    if (ball != null)
                        Destroy(ball.gameObject);
                },
                defaultCapacity: BallPoolCapacity,
                maxSize: BallPoolMaxSize
            );
        }

        private void OnDestroy()
        {
            // 出ている弾はシーンの直下にあるので、ボスと一緒に片付ける。
            // バリアの見た目（子）は先に破棄されていることがあるため、End は通さない
            foreach (KurageBossEnergyBall ball in _activeBalls)
                Destroy(ball.gameObject);
            _activeBalls.Clear();
            _ballPool?.Dispose();
        }

        /// <summary>バリアを張る。</summary>
        /// <param name="player">弾を撃つ相手</param>
        /// <param name="phaseIndex">今のHPの段階。2発続けて撃つ確率を決める</param>
        public void Begin(GameObject player, int phaseIndex)
        {
            if (IsActive)
                return;

            _auraEffect.Play();
            _target = new KurageBossEnergyBallTarget(player);
            var playerBody = player.GetComponent<CharacterController>();
            Assert.IsNotNull(playerBody, $"{player.name}: CharacterController がありません");
            _playerPush = new KurageBossBarrierPlayerPush(playerBody);
            _doubleShotProbability = _doubleShotProbabilityByPhase[
                Mathf.Min(phaseIndex, _doubleShotProbabilityByPhase.Length - 1)
            ];
            IsActive = true;
            ParryCount = 0;
            _healTimer = 0f;
            _lastShotAngle = float.NaN;
            _nextShotTime = Time.time + _raiseDuration;
            _pendingSecondShotTime = float.PositiveInfinity;
            // 球は張るエフェクトが集まり終わってから出す。無敵・回復・はじく処理は張った瞬間から効く
            _shieldShowTime = Time.time + _shieldShowDelay;
            PlayEffect(_raiseEffect, Center, Quaternion.identity);
            _sounds.PlayBarrierRaise(Center);
        }

        /// <summary>割らずにバリアを消す（ボスが倒れた時など）。出ている弾も消す。</summary>
        public void Cancel()
        {
            if (IsActive)
                End();
        }

        /// <summary>
        /// プレイヤーの攻撃が体かバリアの球に当たった時に、攻撃側から呼ばれる。バリアを張っている間は全部はじく。
        /// </summary>
        public bool ReceivePlayerAttack(PlayerAttackKind kind, Vector3 hitPoint)
        {
            if (!IsActive)
                return false;

            Vector3 outward = hitPoint - Center;
            // 球が出ている間、攻撃は球の当たり判定で先にはじいている。同じ振りで球を抜けて体にも当たった分は、エフェクトを重ねない
            if (_shield.activeSelf && outward.magnitude < _shieldRadius - ShieldSurfaceTolerance)
                return true;

            // 球に当たった所か、球が出る前に体に当たった所の手前の表面で、はじいたように見せる
            if (outward.sqrMagnitude < Mathf.Epsilon)
                outward = Vector3.up;
            outward.Normalize();
            PlayEffect(
                _repelEffect,
                Center + outward * _shieldRadius,
                Quaternion.FromToRotation(Vector3.up, outward)
            );
            return true;
        }

        private void Update()
        {
            if (!IsActive)
                return;

            Heal();

            if (!_shield.activeSelf)
            {
                if (Time.time >= _shieldShowTime)
                    _shield.SetActive(true);
                else
                    _playerPush.Step(
                        Center,
                        _shieldRadius,
                        _shieldShowTime - Time.time,
                        Time.deltaTime
                    );
            }

            if (Time.time >= _pendingSecondShotTime)
            {
                _pendingSecondShotTime = float.PositiveInfinity;
                Fire();
            }
            if (Time.time >= _nextShotTime)
            {
                Fire();
                if (UnityEngine.Random.value < _doubleShotProbability)
                    _pendingSecondShotTime = Time.time + _doubleShotDelay;
                _nextShotTime =
                    Time.time
                    + UnityEngine.Random.Range(_shotIntervalRange.x, _shotIntervalRange.y);
            }
        }

        private void Heal()
        {
            _healTimer += Time.deltaTime;
            while (_healTimer >= HealTickInterval)
            {
                _healTimer -= HealTickInterval;
                _status.Heal(_status.MaxHp * _healRatioPerSecond * HealTickInterval);
            }
        }

        private void Fire()
        {
            Vector3 position = PickPortalPosition();
            KurageBossEnergyBall ball = _ballPool.Get();
            _activeBalls.Add(ball);
            ball.Begin(this, _target, position);
            _sounds.PlayPortalOpen(position);
        }

        /// <summary>
        /// 周回路の上の、前の弾と離れた方角（ステージの中心から見て）にポータルの位置を選ぶ。
        /// </summary>
        private Vector3 PickPortalPosition()
        {
            KurageBossOrbitPath path = _mover.Path;
            Vector3 stageCenter = path.StageBounds.center;
            Vector3 position = Vector3.zero;
            float angle = 0f;
            for (int attempt = 0; attempt < MaxPlacementAttempts; attempt++)
            {
                position = path.Evaluate(UnityEngine.Random.Range(0f, path.Length));
                angle =
                    Mathf.Atan2(position.x - stageCenter.x, position.z - stageCenter.z)
                    * Mathf.Rad2Deg;
                if (
                    float.IsNaN(_lastShotAngle)
                    || Mathf.Abs(Mathf.DeltaAngle(angle, _lastShotAngle)) >= _minAngleFromLastShot
                )
                    break;
            }
            _lastShotAngle = angle;
            position.y = path.StageTopY + _portalHeight;
            return position;
        }

        /// <summary>弾き返した弾がバリアに当たった時に、弾から呼ばれる。</summary>
        public void OnReturnedBallHit()
        {
            if (!IsActive)
                return;

            ParryCount++;
            _sounds.PlayBarrierDamage(Center);
            if (ParryCount < _parriesToBreak)
                return;

            // 割れた手応えは割った時だけ出す。中断（Cancel）では黙って消す
            _sounds.PlayBarrierBreak(Center);
            PlayEffect(_breakEffect, Center, Quaternion.identity);
            End();
            Broken?.Invoke();
        }

        /// <summary>弾が消え終わった時に、弾から呼ばれる。プールへ戻して次に使い回す。</summary>
        public void Release(KurageBossEnergyBall ball)
        {
            _activeBalls.Remove(ball);
            _ballPool.Release(ball);
        }

        private void End()
        {
            _auraEffect.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
            IsActive = false;
            _shield.SetActive(false);

            // 割れた後に弾が残って当たると、割った手応えが崩れるので全部消す
            for (int i = _activeBalls.Count - 1; i >= 0; i--)
                _activeBalls[i].Vanish();
        }

        private static void PlayEffect(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab != null)
                EffectPool.Play(prefab, position, rotation);
        }

        private void OnValidate()
        {
            // 最大が最低を下回ると範囲が意図しない値になるため揃える
            _shotIntervalRange.y = Mathf.Max(_shotIntervalRange.y, _shotIntervalRange.x);
        }
    }
}
