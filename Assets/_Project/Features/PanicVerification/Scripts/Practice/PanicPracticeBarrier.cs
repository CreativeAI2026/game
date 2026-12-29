using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 操作の練習で、的を包むバリアと、防御・パリィの練習に撃つ弾を扱う。
    /// 弾・ポータル・バリアの見た目と音は本番のクラゲ（<see cref="KurageBossBarrier"/>）と同じ物を使う。
    ///
    /// 本番より易しくするため、弾は決まった1か所のポータルから、長めの一定間隔で1発ずつ撃つ。
    /// 剣でしか防げないので、剣を持っている間だけ撃つ。
    /// </summary>
    [RequireComponent(typeof(KurageBossSounds))]
    public sealed class PanicPracticeBarrier : MonoBehaviour, IKurageBossEnergyBallShooter
    {
        [Header("バリア")]
        [Tooltip("バリアを張っている間だけ表示する球（本番のクラゲの BarrierShield と同じ物）")]
        [SerializeField]
        private SphereCollider _shield;

        [Tooltip("バリアを張る時に、バリアの中心で出すエフェクト")]
        [SerializeField]
        private GameObject _raiseEffect;

        [Tooltip(
            "バリアを張ってから球を表示するまで（秒）。張るエフェクトの光が集まる瞬間に合わせる"
        )]
        [SerializeField, Min(0f)]
        private float _shieldShowDelay = 1.28f;

        [Tooltip("プレイヤーの攻撃をはじいた時に、バリアの表面で出すエフェクト")]
        [SerializeField]
        private GameObject _repelEffect;

        [Tooltip("バリアが割れた時に、バリアの中心で出すエフェクト")]
        [SerializeField]
        private GameObject _breakEffect;

        [Header("弾")]
        [SerializeField]
        private KurageBossEnergyBall _ballPrefab;

        [Tooltip("ポータルを開く所。毎回ここから撃つ")]
        [SerializeField]
        private Transform _portalPoint;

        [Tooltip("次の弾のポータルが開くまでの間隔（秒）。本番のクラゲは1.5〜2.5秒")]
        [SerializeField, Min(3.5f)]
        private float _shotInterval = 4.5f;

        [Tooltip("バリアが出てから、または剣に持ち替えてから、最初の弾のポータルが開くまで（秒）")]
        [SerializeField, Min(0f)]
        private float _firstShotDelay = 2f;

        [Tooltip("弾のダメージの元にする、クラゲの攻撃力")]
        [SerializeField]
        private EnemyParameterData _attackSource;

        [Tooltip("弾のダメージ。攻撃力に掛ける倍率（本番のクラゲと同じ値）")]
        [SerializeField, Min(0f)]
        private float _ballDamageMultiplier = 0.6f;

        [Tooltip(
            "これより短い間隔で防御を押し直すと、連打とみなしてパリィにしない（秒。本番と同じ値）"
        )]
        [SerializeField, Min(0f)]
        private float _mashInterval = 0.5f;

        private KurageBossEnergyBall _ball;
        private KurageBossEnergyBallTarget _target;
        private KurageBossBarrierPlayerPush _playerPush;
        private SwordController _sword;
        private float _shieldShowTime;
        private float _nextShotTime;

        /// <summary>バリアを張っている間か。</summary>
        public bool IsActive { get; private set; }

        /// <summary>今のバリアに、弾き返した弾を当てた回数。</summary>
        public int ParryCount { get; private set; }

        /// <summary>1発返せば割れる。</summary>
        public int ParriesToBreak => 1;

        /// <summary>これまでに撃って、消え終わった弾の数。</summary>
        public int FinishedShotCount { get; private set; }

        public Vector3 Center => _shield.transform.position;

        public float ShieldRadius => _shield.radius * _shield.transform.lossyScale.x;

        public float BallDamage => _attackSource.baseAttackPower * _ballDamageMultiplier;

        public float MashInterval => _mashInterval;

        public KurageBossSounds Sounds { get; private set; }

        private void Awake()
        {
            Assert.IsNotNull(_shield, $"{name}: バリアの球（_shield）が未設定です");
            Assert.IsNotNull(_ballPrefab, $"{name}: 弾のプレハブ（_ballPrefab）が未設定です");
            Assert.IsNotNull(_portalPoint, $"{name}: ポータルの位置（_portalPoint）が未設定です");
            Assert.IsNotNull(_attackSource, $"{name}: 攻撃力の元（_attackSource）が未設定です");
            Sounds = GetComponent<KurageBossSounds>();
            _shield.gameObject.SetActive(false);
        }

        /// <summary>バリアを張り、弾を撃ち始める。</summary>
        public void Raise(GameObject player)
        {
            _target = new KurageBossEnergyBallTarget(player);
            _sword = player.GetComponentInChildren<SwordController>(true);
            _playerPush = new KurageBossBarrierPlayerPush(
                player.GetComponent<CharacterController>()
            );
            if (_ball == null)
            {
                _ball = Instantiate(_ballPrefab);
                _ball.gameObject.SetActive(false);
            }

            IsActive = true;
            ParryCount = 0;
            _shieldShowTime = Time.time + _shieldShowDelay;
            _nextShotTime = _shieldShowTime + _firstShotDelay;
            PlayEffect(_raiseEffect, Center, Quaternion.identity);
            Sounds.PlayBarrierRaise(Center);
        }

        /// <summary>割らずにバリアを消す。出ている弾も消す。</summary>
        public void Cancel()
        {
            if (IsActive)
                End();
        }

        /// <summary>プレイヤーの攻撃をはじいたエフェクトを、当たった側の表面で出す。</summary>
        public void PlayRepel(Vector3 hitPoint)
        {
            Vector3 outward = hitPoint - Center;
            outward = outward.sqrMagnitude < Mathf.Epsilon ? Vector3.up : outward.normalized;
            PlayEffect(
                _repelEffect,
                Center + outward * ShieldRadius,
                Quaternion.FromToRotation(Vector3.up, outward)
            );
        }

        private void Update()
        {
            if (!IsActive)
                return;

            if (!_shield.gameObject.activeSelf)
            {
                if (Time.time >= _shieldShowTime)
                    _shield.gameObject.SetActive(true);
                else
                    _playerPush.Step(
                        Center,
                        ShieldRadius,
                        _shieldShowTime - Time.time,
                        Time.deltaTime
                    );
            }

            if (!_sword.gameObject.activeInHierarchy)
            {
                // 持ち替えた直後に撃たれないよう、剣を持ってから数え直す
                _nextShotTime = Mathf.Max(_nextShotTime, Time.time + _firstShotDelay);
                return;
            }

            if (Time.time < _nextShotTime || _ball.gameObject.activeSelf)
                return;
            _nextShotTime = Time.time + _shotInterval;
            _ball.gameObject.SetActive(true);
            _ball.Begin(this, _target, _portalPoint.position);
            Sounds.PlayPortalOpen(_portalPoint.position);
        }

        /// <summary>弾き返した弾がバリアに当たった時に、弾から呼ばれる。</summary>
        public void OnReturnedBallHit()
        {
            if (!IsActive)
                return;

            ParryCount++;
            Sounds.PlayBarrierBreak(Center);
            PlayEffect(_breakEffect, Center, Quaternion.identity);
            End();
        }

        /// <summary>弾が消え終わった時に、弾から呼ばれる。</summary>
        public void Release(KurageBossEnergyBall ball)
        {
            FinishedShotCount++;
            ball.gameObject.SetActive(false);
        }

        private void End()
        {
            IsActive = false;
            _shield.gameObject.SetActive(false);
            if (_ball.gameObject.activeSelf)
                _ball.Vanish();
        }

        private static void PlayEffect(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab != null)
                EffectPool.Play(prefab, position, rotation);
        }
    }
}
