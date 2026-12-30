using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 剣の統括コンポーネント。接近・3段コンボは <see cref="MeleeWeaponController"/> の共通処理を使い、
    /// ここではガード・パリィの状態管理と、敵からの攻撃をガード/パリィで受け流す判定を担当する。
    /// </summary>
    public class SwordController : MeleeWeaponController
    {
        [Header("ガード・パリィ設定")]
        [Tooltip("ジャストパリィの受付時間（秒）")]
        public float parryWindowDuration = 0.2f;

        [Header("防御メーター")]
        [Tooltip("防御で受けるたびに減り、時間で回復する。0 になると防御が割れて怯む")]
        [SerializeField]
        private GuardGaugeSettings _guardGaugeSettings = new();

        [Header("エフェクト")]
        [Tooltip("ガード成功時に出すVFXプレハブ")]
        public GameObject guardEffectPrefab;

        [Tooltip("パリィ成功時に出すVFXプレハブ")]
        public GameObject parryEffectPrefab;

        [Header("音")]
        [Tooltip("ガードで攻撃を受けた時の音")]
        [SerializeField]
        private SoundCue _guardSound;

        [Tooltip("パリィ成功時の音")]
        [SerializeField]
        private SoundCue _parrySound;

        // ジャストパリィの残り受付時間(秒)。subAction を押した瞬間から数える
        private float _parryTimer;

        // 直前の2回の防御の押下の時刻と、その時点の BlockedAttackCount。弾を連打で返せないようにするのに使う
        private float _lastPressTime = float.NegativeInfinity;
        private int _lastPressBlockedCount;
        private float _previousPressTime = float.NegativeInfinity;
        private int _previousPressBlockedCount;

        private GuardGauge _guardGauge;
        private PlayerFlinchHandler _flinchHandler;

        /// <summary>
        /// 防御メーター。剣が非表示のまま(Awake 前)でも HUD から読めるよう、初回アクセスで作る。
        /// </summary>
        public GuardGauge GuardGauge => _guardGauge ??= new GuardGauge(_guardGaugeSettings);

        /// <summary>
        /// これまでにガードかパリィで受けた攻撃の数。焦り度の「スパム」が、防御の押下が何かを防いだかを見るのに使う
        /// （前の押下の時から変わっていなければ、その押下は何も防がなかった）。
        /// </summary>
        public int BlockedAttackCount { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            _flinchHandler = Player.GetComponent<PlayerFlinchHandler>();
            Assert.IsNotNull(_flinchHandler, $"{name}: PlayerFlinchHandler が見つかりません");
        }

        public override MeleeWeaponState CreateNeutralState() => new SwordStateFree(this);

        protected override void OnBeforeStateUpdate()
        {
            // パリィタイマーの更新（ステートに依存せず、ボタンの「押し始め」で受付開始）
            if (SubActionPressedThisFrame)
            {
                _parryTimer = parryWindowDuration;
                RecordPress();
            }
            else if (_parryTimer > 0f)
            {
                _parryTimer -= Time.deltaTime;
            }
        }

        /// <summary>
        /// 敵の攻撃判定（Hitbox等）から呼ばれ、ガード/パリィ判定を行う。
        /// ガードまたはパリィが成立した場合はtrueを返し、呼び出し元はダメージを与えない。
        /// falseの場合は無防備であり、呼び出し元がTakeDamageを行う。
        /// </summary>
        public bool ReceiveAttack(
            float damage,
            bool isMeleeAttack,
            Transform attacker,
            Vector3 hitPoint
        )
        {
            if (!IsBlocking)
                return false;

            if (_parryTimer > 0f)
            {
                PlayParryFeedback(hitPoint);

                if (isMeleeAttack && attacker != null)
                {
                    // 崩れ方は敵ごとに異なるため、敵共通の受け口に任せる
                    var enemyCon = attacker.GetComponentInParent<EnemyBaseController>();
                    if (enemyCon != null)
                    {
                        enemyCon.ForceParried();
                    }
                }

                EnterParryState();
                return true;
            }

            Guard(damage, hitPoint);
            return true;
        }

        /// <summary>
        /// 敵の弾から呼ばれ、ガード/パリィ判定を行う。結果に応じて、弾き返す・消える・ダメージを与える、は弾の側で決める。
        /// パリィの受付中でも、受付を開いた押下の直前（<paramref name="mashInterval"/> 秒以内）に何も防がなかった押下があれば、
        /// 連打とみなしてパリィにせずガードとして扱う。連打で弾を返せると、焦っていない人も連打するようになり、
        /// 焦り度の「スパム」（何も防がなかった押下）が焦りと関係なく増えてしまうため。
        /// </summary>
        /// <param name="mashInterval">これより短い間隔で押し直した時を連打とみなす（秒）</param>
        public SwordBlockResult ReceiveProjectile(
            float damage,
            Vector3 hitPoint,
            float mashInterval
        )
        {
            if (!IsBlocking)
                return SwordBlockResult.None;

            if (_parryTimer > 0f && !IsMashing(mashInterval))
            {
                PlayParryFeedback(hitPoint);
                EnterParryState();
                return SwordBlockResult.Parried;
            }

            Guard(damage, hitPoint);
            return SwordBlockResult.Guarded;
        }

        // ガード入力がされている、またはパリィ受付時間中のみ防御成立
        private bool IsBlocking =>
            CurrentState is SwordStateGuard or SwordStateParry
            && (_parryTimer > 0f || Input.subAction);

        private void RecordPress()
        {
            _previousPressTime = _lastPressTime;
            _previousPressBlockedCount = _lastPressBlockedCount;
            _lastPressTime = Time.time;
            _lastPressBlockedCount = BlockedAttackCount;
        }

        // 最後の押下の直前に、何も防がなかった押下があったか（焦り度のスパムと同じ数え方）
        private bool IsMashing(float mashInterval) =>
            _lastPressTime - _previousPressTime <= mashInterval
            && _lastPressBlockedCount == _previousPressBlockedCount;

        private void PlayParryFeedback(Vector3 hitPoint)
        {
            BlockedAttackCount++;
            SpawnParryEffect(hitPoint);
            GameAudio.PlaySe(_parrySound, hitPoint, this);

            CameraShakeManager.Shake(0.4f);
        }

        private void EnterParryState()
        {
            ChangeState(new SwordStateParry(this));

            // 一回のガード入力で一回のパリィのみ受け付けるため、タイマーを0にする
            _parryTimer = 0f;
        }

        private void Guard(float damage, Vector3 hitPoint)
        {
            BlockedAttackCount++;
            SpawnGuardEffect(hitPoint);
            GameAudio.PlaySe(_guardSound, hitPoint, this);

            CameraShakeManager.Shake(0.2f);

            // パリィの動きの途中でも、防御で受けたと見て分かるよう構えに切り替える。
            // 防御を離していればすぐ構えが解けて不自然になるので、押している時だけ
            if (CurrentState is SwordStateParry && Input.subAction)
            {
                ChangeState(new SwordStateGuard(this));
            }

            // この一撃までは防ぐが、メーターが尽きたら防御が割れて怯む。
            // 怯みの開始で武器は中立状態へ戻る(怯みの制限 → PlayerWeapons → ForceReset)
            if (GuardGauge.Absorb(damage, Time.time))
            {
                _flinchHandler.TriggerFlinch();
            }
        }

        private void SpawnGuardEffect(Vector3 hitPosition)
        {
            if (guardEffectPrefab != null)
            {
                EffectPool.Play(guardEffectPrefab, hitPosition, PlayerTransform.rotation);
            }
        }

        private void SpawnParryEffect(Vector3 hitPosition)
        {
            if (parryEffectPrefab != null)
            {
                EffectPool.Play(parryEffectPrefab, hitPosition, PlayerTransform.rotation);
            }
        }

        /// <inheritdoc/>
        public override void ForceReset()
        {
            // 見た目は中立状態(SwordStateFree)の Enter で戻る
            base.ForceReset();
            _parryTimer = 0f;
        }
    }
}
