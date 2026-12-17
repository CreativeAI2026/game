using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Pool;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲボスのバリアの中身。バリアを張っている間、ボスは攻撃を受け付けずにHPを回復し続け、
    /// プレイヤーの周りに開くポータルから弾（<see cref="KurageBossEnergyBall"/>）を撃つ。
    /// 弾をパリィすると自動でバリアへ飛んでいき、決まった回数当たるとバリアが割れる。
    ///
    /// 急ぐほど防御の早押しが増える場面を作り、焦り度の「スパム」（何も防がなかった防御の押下）を引き出す狙い。
    /// 弾き返しは自動なので、弓の照準（ジッター）は汚さない。連打で返せないよう、弾の判定は
    /// <see cref="SwordController.ReceiveProjectile"/> が連打をガード扱いにする。
    ///
    /// ボスの動き（止まって待つ・割れたら怯む）は KurageBossBarrierState の担当。
    /// 見た目は仮（バリアは _shield の表示の切り替えだけ）。演出は後で別に作る。
    /// </summary>
    [RequireComponent(typeof(EnemyStatus))]
    [RequireComponent(typeof(KurageBossSounds))]
    [RequireComponent(typeof(KurageBossOrbitMover))]
    public sealed class KurageBossBarrier : MonoBehaviour
    {
        [Header("見た目")]
        [Tooltip(
            "バリアを張っている間だけ表示する、ボスの子のオブジェクト。見た目は仮なので差し替えてよい"
        )]
        [SerializeField]
        private GameObject _shield;

        [Tooltip("弾のプレハブ（ポータルと弾の組）。見た目は仮なので差し替えてよい")]
        [SerializeField]
        private KurageBossEnergyBall _ballPrefab;

        [Tooltip(
            "弾き返した弾が向かう所の、ボスの位置（ピボット）からの高さ（m）。バリアの中心に合わせる"
        )]
        [SerializeField]
        private float _centerHeight = 3f;

        [Tooltip(
            "弾き返した弾がバリアに当たったとみなす、中心からの距離（m）。バリアの半径に合わせる"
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

        [Header("弾の撃ち方")]
        [Tooltip("バリアを張ってから最初の弾のポータルが開くまで（秒）。張る動きの溜め")]
        [SerializeField, Min(0f)]
        private float _raiseDuration = 1.5f;

        [Tooltip("次の弾のポータルが開くまでの間隔（秒）。毎回この範囲から選び、慣れを防ぐ")]
        [SerializeField]
        private Vector2 _shotIntervalRange = new Vector2(2.5f, 3.5f);

        [Tooltip(
            "HPの段階（0 が最初の段階）ごとの、2発続けて撃つ確率。段階の数より短ければ最後の値を使う"
        )]
        [SerializeField]
        private float[] _doubleShotProbabilityByPhase = { 0f, 0f, 0.3f };

        [Tooltip("2発続けて撃つ時の、2発目のポータルが開くまでの遅れ（秒）")]
        [SerializeField, Min(0f)]
        private float _doubleShotDelay = 0.6f;

        [Tooltip("ポータルを開く、プレイヤーからの水平距離の範囲（m）")]
        [SerializeField]
        private Vector2 _spawnDistanceRange = new Vector2(8f, 14f);

        [Tooltip("前の弾と方角をこれ以上離す（度）。同じ方向から続けて来て慣れるのを防ぐ")]
        [SerializeField, Range(0f, 180f)]
        private float _minAngleFromLastShot = 60f;

        [Tooltip("ポータルをステージの縁からこれ以上内側に置く（m）")]
        [SerializeField, Min(0f)]
        private float _edgeInset = 2f;

        [Header("弾")]
        [Tooltip(
            "ポータルが開いてから弾が飛び出すまで（秒）。敵の攻撃の溜めに合わせて1〜2秒。弾はこの間に膨らむ"
        )]
        [SerializeField, Range(1f, 2f)]
        private float _telegraphDuration = 1.5f;

        [Tooltip("弾の速さ（m/秒）。届くまでにパリィを狙える速さにする")]
        [SerializeField, Min(0.1f)]
        private float _ballSpeed = 10f;

        [Tooltip("弾き返した弾がバリアへ向かう速さ（m/秒）")]
        [SerializeField, Min(0.1f)]
        private float _returnSpeed = 25f;

        [Tooltip("弾のダメージ。ボスの攻撃力に掛ける倍率")]
        [SerializeField, Min(0f)]
        private float _ballDamageMultiplier = 0.6f;

        [Tooltip(
            "弾を狙う、プレイヤーの足元からの高さ（m）。プレイヤーは2.5倍の大きさで、胸は約3.2m"
        )]
        [SerializeField]
        private float _aimHeight = 3.2f;

        [Tooltip(
            "これより短い間隔で防御を押し直し、前の押下が何も防いでいなければ、連打とみなしてパリィにしない（秒）"
        )]
        [SerializeField, Min(0f)]
        private float _mashInterval = 0.5f;

        // 回復は毎フレームでなくこの間隔でまとめて行う（EnemyStatus.Heal が呼ぶたびにログを出すため）
        private const float HealTickInterval = 0.5f;

        // 位置を選び直す回数の上限。前の弾と離れた方角が見つからなければ最後に選んだ方角を使う
        private const int MaxPlacementAttempts = 8;

        private const int BallPoolCapacity = 4;
        private const int BallPoolMaxSize = 8;

        private EnemyStatus _status;
        private KurageBossSounds _sounds;
        private KurageBossOrbitMover _mover;
        private ObjectPool<KurageBossEnergyBall> _ballPool;
        private readonly List<KurageBossEnergyBall> _activeBalls = new();
        private KurageBossEnergyBallTarget _target;

        private float _doubleShotProbability;
        private float _nextShotTime;
        private float _pendingSecondShotTime = float.PositiveInfinity;
        private float _healTimer;
        private float _lastShotAngle = float.NaN;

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

        /// <summary>弾き返した弾がバリアに当たったとみなす、中心からの距離（m）。</summary>
        public float ShieldRadius => _shieldRadius;

        public float TelegraphDuration => _telegraphDuration;
        public float BallSpeed => _ballSpeed;
        public float ReturnSpeed => _returnSpeed;
        public float AimHeight => _aimHeight;
        public float MashInterval => _mashInterval;
        public float BallDamage => _status.CurrentAttackPower * _ballDamageMultiplier;
        public KurageBossSounds Sounds => _sounds;

        private void Awake()
        {
            Assert.IsNotNull(_shield, $"{name}: バリアの見た目（_shield）が設定されていません");
            Assert.IsNotNull(_ballPrefab, $"{name}: 弾のプレハブが設定されていません");
            Assert.IsTrue(
                _doubleShotProbabilityByPhase.Length > 0,
                $"{name}: 段階ごとの2発続けて撃つ確率が1つもありません"
            );

            _status = GetComponent<EnemyStatus>();
            _sounds = GetComponent<KurageBossSounds>();
            _mover = GetComponent<KurageBossOrbitMover>();
            _shield.SetActive(false);

            _ballPool = new ObjectPool<KurageBossEnergyBall>(
                createFunc: () => Instantiate(_ballPrefab),
                actionOnGet: ball => ball.gameObject.SetActive(true),
                actionOnRelease: ball => ball.gameObject.SetActive(false),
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

            _target = new KurageBossEnergyBallTarget(player);
            _doubleShotProbability = _doubleShotProbabilityByPhase[
                Mathf.Min(phaseIndex, _doubleShotProbabilityByPhase.Length - 1)
            ];
            IsActive = true;
            ParryCount = 0;
            _healTimer = 0f;
            _lastShotAngle = float.NaN;
            _nextShotTime = Time.time + _raiseDuration;
            _pendingSecondShotTime = float.PositiveInfinity;
            _status.IsInvulnerable = true;
            _shield.SetActive(true);
        }

        /// <summary>割らずにバリアを消す（ボスが倒れた時など）。出ている弾も消す。</summary>
        public void Cancel()
        {
            if (IsActive)
                End();
        }

        private void Update()
        {
            if (!IsActive)
                return;

            Heal();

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
        /// プレイヤーの周りの、前の弾と離れた方角にポータルの位置を選ぶ。ステージの縁より内側に収める。
        /// </summary>
        private Vector3 PickPortalPosition()
        {
            Bounds stage = _mover.Path.StageBounds;
            Vector3 playerPosition = _target.Root.position;
            float angle = 0f;
            for (int attempt = 0; attempt < MaxPlacementAttempts; attempt++)
            {
                angle = UnityEngine.Random.Range(0f, 360f);
                if (
                    float.IsNaN(_lastShotAngle)
                    || Mathf.Abs(Mathf.DeltaAngle(angle, _lastShotAngle)) >= _minAngleFromLastShot
                )
                    break;
            }
            _lastShotAngle = angle;

            float distance = UnityEngine.Random.Range(_spawnDistanceRange.x, _spawnDistanceRange.y);
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
            Vector3 position = playerPosition + offset;
            return new Vector3(
                Mathf.Clamp(position.x, stage.min.x + _edgeInset, stage.max.x - _edgeInset),
                stage.max.y,
                Mathf.Clamp(position.z, stage.min.z + _edgeInset, stage.max.z - _edgeInset)
            );
        }

        /// <summary>弾き返した弾がバリアに当たった時に、弾から呼ばれる。</summary>
        public void OnReturnedBallHit()
        {
            if (!IsActive)
                return;

            ParryCount++;
            if (ParryCount < _parriesToBreak)
                return;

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
            IsActive = false;
            _status.IsInvulnerable = false;
            _shield.SetActive(false);

            // 割れた後に弾が残って当たると、割った手応えが崩れるので全部消す
            for (int i = _activeBalls.Count - 1; i >= 0; i--)
                _activeBalls[i].Vanish();
        }

        private void OnValidate()
        {
            // 最大が最低を下回ると範囲が意図しない値になるため揃える
            _shotIntervalRange.y = Mathf.Max(_shotIntervalRange.y, _shotIntervalRange.x);
            _spawnDistanceRange.y = Mathf.Max(_spawnDistanceRange.y, _spawnDistanceRange.x);
        }
    }
}
