using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// プレイヤーの「焦り」を複数の行動指標から検知し、0〜100の焦り度スコアとして管理するコンポーネント。
    ///
    /// このクラスの役割は、毎フレームの観測値（<see cref="PanicContext"/>）の取りまとめ、
    /// 入力・被弾イベントの各指標への受け渡し、結果の公開に限る。
    /// 各指標の判定は Panic フォルダの <see cref="PanicSignal"/> 派生クラス、合算は <see cref="PanicScoreCalculator"/> が持つ。
    ///
    /// 検知指標:
    ///   1. 逃避     <see cref="FlightSignal"/>
    ///   2. スパム   <see cref="GuardSpamSignal"/>
    ///   3. ジッター <see cref="AimJitterSignal"/>
    ///   4. 空間喪失 <see cref="TrapSignal"/>
    ///   5. 意思崩壊 <see cref="AimCancelSignal"/>
    ///   6. 回避失敗 <see cref="HitChainSignal"/>
    ///   7. 武器空回し <see cref="WeaponThrashSignal"/>
    ///   8. 回復連打 <see cref="HealMashSignal"/>
    ///
    /// 回避失敗以外の指標は、交戦中の敵がいる間（<see cref="IsInCombat"/>）だけ計測する。
    /// 気付かれていない隠密行動中に背を向けて移動したり、構えて解いたりするのは焦りではないため。
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(PlayerInputHandler))]
    [RequireComponent(typeof(PlayerStatus))]
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerCameraController))]
    [RequireComponent(typeof(PlayerTargetManager))]
    [RequireComponent(typeof(WeaponManager))]
    public class PanicDetector : MonoBehaviour
    {
        // 同じリグ上のコンポーネント(Awake で取得)
        private PlayerController _playerController;
        private PlayerInputHandler _inputHandler;
        private BowController _bowController;
        private PlayerStatus _playerStatus;
        private CharacterController _characterController;
        private PlayerCameraController _camera;
        private PlayerTargetManager _targetManager;
        private WeaponManager _weaponManager;

        [Header("交戦相手")]
        [SerializeField]
        private PanicEngagementTracker _engagement = new PanicEngagementTracker();

        [Header("逃避")]
        [SerializeField]
        private FlightSignal _flight = new FlightSignal();

        [Header("スパム")]
        [SerializeField]
        private GuardSpamSignal _guardSpam = new GuardSpamSignal();

        [Header("ジッター")]
        [SerializeField]
        private AimJitterSignal _aimJitter = new AimJitterSignal();

        [Header("空間喪失")]
        [SerializeField]
        private TrapSignal _trap = new TrapSignal();

        [Header("意思崩壊")]
        [SerializeField]
        private AimCancelSignal _aimCancel = new AimCancelSignal();

        [Header("回避失敗")]
        [SerializeField]
        private HitChainSignal _hitChain = new HitChainSignal();

        [Header("武器空回し")]
        [SerializeField]
        private WeaponThrashSignal _weaponThrash = new WeaponThrashSignal();

        [Header("回復連打")]
        [SerializeField]
        private HealMashSignal _healMash = new HealMashSignal();

        [Header("総合焦り度")]
        [SerializeField]
        private PanicScoreCalculator _scoreCalculator = new PanicScoreCalculator();

        [Header("焦りの段階")]
        [SerializeField]
        private PanicLevelTracker _levelTracker = new PanicLevelTracker();

        // 敵の体への接触を「今も触れている」とみなす猶予（秒）。接触通知は押し当てている間の移動フレームにしか来ないため
        private const float EnemyContactGraceSeconds = 0.1f;

        private readonly PanicContext _context = new PanicContext();
        private PanicSignal[] _signals;
        private float _lastEnemyContactTime = float.NegativeInfinity;
        private float _lastHp;
        private float _lastHpLossRatio;

        /// <summary>総合焦り度スコア（0〜100）</summary>
        public float PanicScore => _scoreCalculator.Score;

        /// <summary>焦りの段階（平常／動揺／焦り）。AI はこちらで判断する。</summary>
        public PanicLevel Level => _levelTracker.Level;

        /// <summary>系統ごとの焦り度が最も高い系統（何に焦っているか）。</summary>
        public PanicCategory DominantCategory => _scoreCalculator.DominantCategory;

        /// <summary>系統ごとの焦り度（0〜100）。</summary>
        public float GetCategoryScore(PanicCategory category) =>
            _scoreCalculator.GetCategoryScore(category);

        /// <summary>焦りの段階が変わった時に発火する。引数は新しい段階。</summary>
        public event Action<PanicLevel> OnPanicLevelChanged;

        /// <summary>交戦中の敵がいるか。回避失敗以外の指標はこれが true の間だけ計測する。</summary>
        public bool IsInCombat => _context.IsInCombat;

        /// <summary>今フレームの観測値（交戦相手・距離・ボスが攻撃中かなど）。読み取り専用で使う。</summary>
        public PanicContext Context => _context;

        /// <summary>逃避検知が有効かつ、交戦中の敵がいるか</summary>
        public bool IsFlightDetectionActive => _flight.IsEnabled && _context.IsInCombat;

        /// <summary>全指標（表示順）。</summary>
        public IReadOnlyList<PanicSignal> Signals => _signals;

        public FlightSignal Flight => _flight;
        public GuardSpamSignal GuardSpam => _guardSpam;
        public AimJitterSignal AimJitter => _aimJitter;
        public TrapSignal Trap => _trap;
        public AimCancelSignal AimCancel => _aimCancel;
        public HitChainSignal HitChain => _hitChain;
        public WeaponThrashSignal WeaponThrash => _weaponThrash;
        public HealMashSignal HealMash => _healMash;

        /// <summary>最後に検知されたシグナル名</summary>
        public string LastDetectedSignal { get; private set; } = "なし";

        /// <summary>
        /// 焦りシグナルを検知したとき発火するイベント。引数は検知した指標の名前。
        /// 継続する指標（逃避・ジッター・空間喪失）は、兆候が出始めた瞬間に1回だけ発火する。
        /// </summary>
        public event Action<string> OnPanicSignalDetected;

        private void Awake()
        {
            _playerController = GetComponent<PlayerController>();
            _inputHandler = GetComponent<PlayerInputHandler>();
            _characterController = GetComponent<CharacterController>();
            _playerStatus = GetComponent<PlayerStatus>();
            _camera = GetComponent<PlayerCameraController>();
            _targetManager = GetComponent<PlayerTargetManager>();
            _weaponManager = GetComponent<WeaponManager>();
            _bowController = GetComponentInChildren<BowController>(includeInactive: true);
            Assert.IsNotNull(_bowController, $"{name}: 子階層に BowController が見つかりません");

            _signals = new PanicSignal[]
            {
                _flight,
                _guardSpam,
                _aimJitter,
                _trap,
                _aimCancel,
                _hitChain,
                _weaponThrash,
                _healMash,
            };
        }

        private void OnEnable()
        {
            _inputHandler.OnSubActionPressed += OnDefenseButtonPressed;
            _inputHandler.QuickFoodPressed += OnQuickFoodPressed;
            // HPの増減ではなく被弾そのものを購読する(最大HP低下によるHPの切り詰めを被弾と誤認しないため)
            _playerStatus.Damaged += OnPlayerDamaged;
            _playerStatus.OnHpChanged += OnHpChanged;
            _lastHp = _playerStatus.CurrentHp;
            _bowController.OnAimCancelled += OnAimCancelled;
            _weaponManager.OnWeaponSwitchedByInput += OnWeaponSwitchedByInput;
            foreach (PanicSignal signal in _signals)
            {
                signal.Detected += OnSignalDetected;
            }
        }

        private void OnDisable()
        {
            _inputHandler.OnSubActionPressed -= OnDefenseButtonPressed;
            _inputHandler.QuickFoodPressed -= OnQuickFoodPressed;
            _playerStatus.Damaged -= OnPlayerDamaged;
            _playerStatus.OnHpChanged -= OnHpChanged;
            _bowController.OnAimCancelled -= OnAimCancelled;
            _weaponManager.OnWeaponSwitchedByInput -= OnWeaponSwitchedByInput;
            foreach (PanicSignal signal in _signals)
            {
                signal.Detected -= OnSignalDetected;
            }
        }

        private void Update()
        {
            RefreshContext();

            float deltaTime = Time.deltaTime;
            foreach (PanicSignal signal in _signals)
            {
                signal.Tick(_context, deltaTime);
            }

            _scoreCalculator.Update(_signals, deltaTime);

            if (_levelTracker.Update(_scoreCalculator.Score))
            {
                OnPanicLevelChanged?.Invoke(_levelTracker.Level);
            }
        }

        /// <summary>
        /// 外部やイベントから逃避判定の有効/無効を切り替えるメソッド
        /// </summary>
        public void SetFlightDetectionEnabled(bool enabled)
        {
            _flight.SetEnabled(enabled);
        }

        /// <summary>
        /// 敵が死亡したり戦闘が終了したときなど、外部からリセットを呼べる公開メソッド。
        /// </summary>
        public void ResetAllScores()
        {
            foreach (PanicSignal signal in _signals)
            {
                signal.ResetState();
            }
            _scoreCalculator.Reset();
            bool wasCalm = _levelTracker.Level == PanicLevel.Calm;
            _levelTracker.Reset();
            if (!wasCalm)
            {
                OnPanicLevelChanged?.Invoke(PanicLevel.Calm);
            }
            _engagement.Clear();
            LastDetectedSignal = "なし";
        }

        /// <summary>今フレームの交戦状況とプレイヤーの状態を観測値に詰める。</summary>
        private void RefreshContext()
        {
            Vector3 playerPosition = transform.position;
            _engagement.Refresh(_targetManager.CurrentTargetCollider, playerPosition);

            EnemyBaseController enemy = _engagement.EngagedEnemy;
            _context.EngagedEnemy = enemy;
            if (enemy != null)
            {
                Vector3 toEnemy = enemy.transform.position - playerPosition;
                toEnemy.y = 0f;
                _context.EnemyDistance = toEnemy.magnitude;
                _context.ToEnemyDirectionXZ = toEnemy.normalized;
            }
            else
            {
                _context.EnemyDistance = 0f;
                _context.ToEnemyDirectionXZ = Vector3.zero;
            }

            Vector3 velocity = _characterController.velocity;
            Vector3 cameraForward = Camera.main.transform.forward;

            _context.MoveInput = _inputHandler.move;
            _context.HorizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
            _context.DesiredSpeed = _playerController.DesiredSpeed;
            _context.DesiredMoveDirection = _playerController.DesiredMoveDirection;
            _context.WalkSpeed = _playerController.MoveSpeed;
            _context.IsTouchingEnemy =
                Time.time - _lastEnemyContactTime <= EnemyContactGraceSeconds;
            _context.CanMove = _playerController.CanMove;
            _context.IsAiming = _bowController.IsAiming;
            _context.IsSubActionHeld = _inputHandler.subAction;
            _context.IsBusyWithOwnAction =
                !_playerController.CanMove
                && !_playerController.IsGrabbed
                && !_playerController.IsFlinching;
            _context.CameraForwardXZ = new Vector3(cameraForward.x, 0f, cameraForward.z).normalized;
            _context.CameraYaw = _camera.CinemachineCameraTarget.transform.eulerAngles.y;
        }

        /// <summary>
        /// 防御ボタン（サブアクション）が新たに押されたときに PlayerInputHandler から呼ばれる。
        /// 剣を持っているときだけ、スパムとして数える。
        /// </summary>
        private void OnDefenseButtonPressed()
        {
            if (!_context.IsInCombat)
                return;

            // subAction は武器ごとに意味が違う(剣=防御 / 弓=構え / 鎌=投擲)。
            // 「防御の連打」を測る指標なので、剣を装備しているときだけ数える
            GameObject weapon = _weaponManager.CurrentWeaponObject;
            if (weapon == null || !weapon.TryGetComponent<SwordController>(out _))
                return;

            _guardSpam.RecordPress(_context);
        }

        /// <summary>
        /// 回復の食べ物のキー（1/2/3）が押されたときに PlayerInputHandler から呼ばれる。
        /// 食べられたかどうか（満タン・在庫切れ）に関係なく、押したこと自体を数える。
        /// </summary>
        private void OnQuickFoodPressed(int slot)
        {
            if (!_context.IsInCombat)
                return;

            _healMash.RecordPress();
        }

        /// <summary>プレイヤーの入力で武器が切り替わったときに WeaponManager から呼ばれる。</summary>
        private void OnWeaponSwitchedByInput()
        {
            if (!_context.IsInCombat)
                return;

            _weaponThrash.RecordSwitch();
        }

        /// <summary>
        /// CharacterController が移動中に何かへぶつかった時に呼ばれる。
        /// 敵の体に押し当てているだけで止まっている状態を、空間喪失（地形に引っかかって動けない）から除くために記録する。
        /// </summary>
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if ((_targetManager.enemyLayer.value & (1 << hit.gameObject.layer)) != 0)
            {
                _lastEnemyContactTime = Time.time;
            }
        }

        /// <summary>
        /// プレイヤーが自分で弓の構えを解いた時に BowController から呼ばれる。
        /// 怯み・掴み・武器切替による強制解除は BowController 側で通知されないため数えない。
        /// </summary>
        private void OnAimCancelled()
        {
            if (!_context.IsInCombat)
                return;

            _aimCancel.RecordCancel();
        }

        /// <summary>
        /// プレイヤーが被弾したときに PlayerStatus から呼ばれる。
        /// </summary>
        private void OnPlayerDamaged(bool isDamageOverTime)
        {
            // 毒・掴みの電撃・拘束の締め付けは一定間隔の継続ダメージで、避ける余地がないため回避失敗に数えない
            if (isDamageOverTime)
                return;

            _hitChain.RecordHit(_lastHpLossRatio);
        }

        // 被弾の通知(Damaged)には減った量が無いため、直前の HP の変化から、最大 HP に対する減った割合を覚えておく。
        // PlayerStatus は HP を減らした後、Damaged より先にこれを呼ぶ
        private void OnHpChanged(float currentHp, float maxHp)
        {
            // 最大 HP が下がって HP が通知なしに切り詰められた分は、被弾ではないので差し引かない
            float previousHp = Mathf.Min(_lastHp, maxHp);
            _lastHpLossRatio = maxHp > 0f ? Mathf.Max(0f, previousHp - currentHp) / maxHp : 0f;
            _lastHp = currentHp;
        }

        private void OnSignalDetected(PanicSignal signal)
        {
            LastDetectedSignal = signal.DisplayName;
            OnPanicSignalDetected?.Invoke(signal.DisplayName);
        }
    }
}
