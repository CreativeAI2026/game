using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲボスの的当て攻撃の中身。ボスの周りに的を出して回し、制限時間内にプレイヤーが矢で全部壊せなければ
    /// 大きなダメージを与える。弓で正確に狙わせる場面を作り、焦った時の照準の振れ（ジッター）を測れるようにする狙い。
    ///
    /// 流れ: 予兆（的が少しずつ現れる。撃てない）→ 制限時間（撃てる）→ 全部壊したら終わり /
    /// 時間切れなら残った的で大技（<see cref="KurageBossStarDrop"/>）を出し、その爆発で回避不能の大ダメージを与えて終わり。
    /// 的の置き方と回り方は <see cref="KurageBossTargetPattern"/>、時間と残りの数は <see cref="KurageBossTargetCountdown"/> の担当。
    /// ボスの動き（止まって待つ）は KurageBossTargetVolleyState の担当。
    ///
    /// 画面は揺らさない（揺れが照準の振れに混ざるため）。ボスのアニメーションや演出は、下のイベントを購読して付ける。
    /// </summary>
    [RequireComponent(typeof(EnemyStatus))]
    [RequireComponent(typeof(KurageBossSounds))]
    [RequireComponent(typeof(KurageBossStarDrop))]
    public sealed class KurageBossTargetAttack : MonoBehaviour
    {
        [Tooltip("的のプレハブ。見た目は仮なので、モデルとマテリアルは差し替えてよい")]
        [SerializeField]
        private KurageBossShootingTarget _targetPrefab;

        [Tooltip("的の出し方。使うたびにこの中からランダムに選ぶ")]
        [SerializeField]
        private KurageBossTargetPattern[] _patterns;

        [Tooltip("的が現れる所で鳴らす光の小爆発のエフェクト。空なら出さない")]
        [SerializeField]
        private GameObject _appearEffect;

        [Tooltip("チャージ時間中に表示するオーラエフェクト")]
        [SerializeField]
        private ParticleSystem _auraEffect;

        [Tooltip(
            "的が回る中心の、ボスの位置（ピボット）からの高さ（m）。ボスの体の中心あたりに合わせる"
        )]
        [SerializeField]
        private float _centerHeight = 3f;

        [Tooltip(
            "的が現れるまで（秒）。出切ったらすぐ撃てる。長いとのろのろして見えるので短くする"
        )]
        [SerializeField, Range(0.05f, 1f)]
        private float _appearSeconds = 0.25f;

        [Tooltip(
            "予兆の長さ（秒）。制限時間はこの後から数える。敵の攻撃の溜めに合わせて1〜2秒。的は予兆の間も撃てる（早く撃てた分は得）"
        )]
        [SerializeField, Range(1f, 2f)]
        private float _telegraphDuration = 1f;

        [Tooltip(
            "制限時間（秒）。落ち着いて撃てば間に合う長さにする（急がされて振れたのか、焦って振れたのかを分けるため）"
        )]
        [SerializeField, Min(0.1f)]
        private float _timeLimit = 10f;

        [Tooltip("時間切れの時の総ダメージ。攻撃力に掛ける倍率（通常の攻撃は 1 前後）")]
        [SerializeField, Min(0f)]
        private float _failDamageMultiplier = 4f;

        [Tooltip("連続ダメージを与える回数")]
        [SerializeField, Min(1)]
        private int _failDamageHits = 10;

        [Tooltip(
            "時間切れ時にプレイヤーに与える連続ダメージの時間。長すぎると爆発が無くなった後も受け続けるため、注意。"
        )]
        [SerializeField]
        private float _failDamageDuration = 2.0f;

        // 作った的は消さずに使い回す
        private readonly List<KurageBossShootingTarget> _targets = new();
        private readonly List<KurageBossTargetOrbit> _orbits = new();
        private Action<KurageBossShootingTarget> _onTargetShot;

        private CancellationTokenSource _failDamageCts;
        private EnemyStatus _status;
        private KurageBossSounds _sounds;
        private PlayerStatus _player;
        private KurageBossTargetCountdown _countdown;
        private Vector3 _center;
        private float _elapsed;
        private int _activeCount;
        private KurageBossStarDrop _starDrop;
        private readonly List<Transform> _remainingForDrop = new();

        // 予兆の間、的に付いていかせる出現エフェクト（的は予兆中も回るため）。
        // 再生が終わるとプールへ戻って使い回されるので、予兆が終わったら触らない
        private readonly List<Transform> _appearEffects = new();

        // 時間切れの後、大技（光の弾）を出している間か
        private bool _dropping;

        // 溜めが一段上がるのにかける時間（秒）。カウントダウンのカチの立ち上がりに合わせる
        private const float ChargeRiseSeconds = 0.15f;

        // 制限時間が減り始めたか（予兆が終わったか）
        private bool _timerStarted;

        /// <summary>予兆が始まり、的が現れ始めた。</summary>
        public event Action TelegraphStarted;

        /// <summary>的が出切って撃てるようになった。制限時間は予兆が終わってから数える。</summary>
        public event Action TargetsActivated;

        /// <summary>的が1つ壊れた。引数は壊れた位置。</summary>
        public event Action<Vector3> TargetBroken;

        /// <summary>予兆が終わり、制限時間が減り始めた（カウントダウンが鳴り始めた）。</summary>
        public event Action CountdownStarted;

        /// <summary>制限時間が切れた（この後、大技に移る）。</summary>
        public event Action TimedOut;

        /// <summary>攻撃が終わった（全部壊した、または時間切れ）。中断（<see cref="Cancel"/>）では呼ばない。</summary>
        public event Action<KurageBossTargetCountdownResult> Finished;

        /// <summary>的を片付けて攻撃から抜けた。全部壊した時・大技の爆発の後・中断のどれでも呼ぶ。</summary>
        public event Action Ended;

        /// <summary>予兆から終わりまで（時間切れなら大技の爆発まで）の間か。</summary>
        public bool IsActive { get; private set; }

        /// <summary>予兆の最中か（制限時間がまだ減り始めていない）。</summary>
        public bool IsTelegraphing => IsActive && !_dropping && _elapsed < _telegraphDuration;

        /// <summary>時間切れの後、大技（光の弾）を出している最中か。</summary>
        public bool IsDropping => IsActive && _dropping;

        /// <summary>
        /// ボスが触手を掲げた構えを取り続ける間か。的が出ている間と、大技で的を集めて光の弾がテレポートするまで。
        /// </summary>
        public bool HoldsCastingPose =>
            IsActive && (!_dropping || _starDrop.Phase < KurageBossStarDropPhase.Hover);

        /// <summary>残り時間（秒）。予兆の間は制限時間そのもの。時間の表示に使う。</summary>
        public float RemainingSeconds => _countdown?.RemainingSeconds ?? _timeLimit;

        /// <summary>的に溜まった力（0〜1）。カウントダウンの1秒ごとに一段上がる。制限時間の前は 0。</summary>
        public float ChargeLevel =>
            _timerStarted && _countdown != null ? _countdown.ChargeLevel(ChargeRiseSeconds) : 0f;

        /// <summary>今回出した的の数。壊れた的も含む。</summary>
        public int TargetCount => _activeCount;

        /// <summary>今回出した i 番目の的。壊れた的は非表示になっている。</summary>
        public KurageBossShootingTarget TargetAt(int index) => _targets[index];

        /// <summary>残りの的の数。</summary>
        public int RemainingTargets => _countdown?.RemainingTargets ?? _activeCount;

        /// <summary>並べた的の出し方。</summary>
        public IReadOnlyList<KurageBossTargetPattern> Patterns => _patterns;

        private void Awake()
        {
            Assert.IsNotNull(_targetPrefab, $"{name}: 的のプレハブが設定されていません");
            Assert.IsTrue(
                _patterns != null && _patterns.Length > 0,
                $"{name}: 的の出し方が1つも設定されていません"
            );
            _status = GetComponent<EnemyStatus>();
            _sounds = GetComponent<KurageBossSounds>();
            _onTargetShot = OnTargetShot;
            _starDrop = GetComponent<KurageBossStarDrop>();
            _starDrop.PhaseStarted += OnStarDropPhaseStarted;
        }

        /// <summary>的を出して攻撃を始める。</summary>
        /// <param name="pattern">使う出し方。null なら並べた中から選ぶ</param>
        public void Begin(PlayerStatus player, KurageBossTargetPattern pattern = null)
        {
            if (IsActive)
                return;

            _auraEffect.Play();
            _player = player;
            if (pattern == null)
                pattern = _patterns[UnityEngine.Random.Range(0, _patterns.Length)];
            // ボスはこの間止まっているので、中心は始めた時の位置で固定する
            _center = transform.position + Vector3.up * _centerHeight;
            Vector3 toPlayer = player.transform.position - _center;
            _orbits.Clear();
            _orbits.AddRange(pattern.Build(KurageBossTargetPattern.YawOf(toPlayer)));

            _activeCount = _orbits.Count;
            Assert.IsTrue(_activeCount > 0, $"{pattern.name}: 的が1つも出ません");
            _appearEffects.Clear();
            for (int i = 0; i < _activeCount; i++)
            {
                KurageBossShootingTarget target = GetTarget(i);
                target.transform.position = _orbits[i].PositionAt(_center, 0f);
                target.ShowAppearing(0f);
                if (_appearEffect != null)
                    _appearEffects.Add(
                        EffectPool
                            .Spawn(_appearEffect, target.transform.position, Quaternion.identity)
                            .transform
                    );
                target.gameObject.SetActive(true);
            }

            _elapsed = 0f;
            _countdown = null;
            IsActive = true;
            _sounds.PlayTargetAppear(_center);
            TelegraphStarted?.Invoke();
        }

        /// <summary>攻撃を途中でやめ、的を片付ける（ボスが倒れた時など）。ダメージは与えない。</summary>
        public void Cancel()
        {
            if (!IsActive)
                return;
            _starDrop.Cancel();
            End();
        }

        private void Update()
        {
            // 大技の間は、的の動きも時間も大技（KurageBossStarDrop）が進める
            if (!IsActive || _dropping)
                return;

            _elapsed += Time.deltaTime;
            MoveTargets();

            if (_countdown == null)
            {
                UpdateAppearing();
                return;
            }

            // 予兆の残りの間は、的は撃てるが制限時間は減らさない
            if (_elapsed < _telegraphDuration)
                return;

            if (!_timerStarted)
            {
                _timerStarted = true;
                _sounds.StartTargetCountdown();
                CountdownStarted?.Invoke();
            }

            if (_countdown.Tick(Time.deltaTime) == KurageBossTargetCountdownResult.TimedOut)
                Fail();
        }

        private void MoveTargets()
        {
            for (int i = 0; i < _activeCount; i++)
            {
                if (_targets[i].gameObject.activeSelf)
                    _targets[i].transform.position = _orbits[i].PositionAt(_center, _elapsed);
            }
        }

        private void UpdateAppearing()
        {
            if (_elapsed < _appearSeconds)
            {
                float progress = _elapsed / _appearSeconds;
                for (int i = 0; i < _activeCount; i++)
                    _targets[i].ShowAppearing(progress);
                for (int i = 0; i < _appearEffects.Count; i++)
                {
                    if (_appearEffects[i].gameObject.activeSelf)
                        _appearEffects[i].position = _targets[i].transform.position;
                }
                return;
            }

            _appearEffects.Clear();

            for (int i = 0; i < _activeCount; i++)
                _targets[i].Activate();
            _countdown = new KurageBossTargetCountdown(_activeCount, _timeLimit);
            TargetsActivated?.Invoke();
        }

        private void OnTargetShot(KurageBossShootingTarget target)
        {
            if (!IsActive || _countdown == null)
                return;

            Vector3 position = target.transform.position;
            target.gameObject.SetActive(false);
            _sounds.PlayTargetBreak(position);
            TargetBroken?.Invoke(position);

            if (_countdown.BreakTarget() == KurageBossTargetCountdownResult.Cleared)
            {
                _sounds.PlayTargetsCleared(_center);
                End();
                Finished?.Invoke(KurageBossTargetCountdownResult.Cleared);
            }
        }

        /// <summary>時間切れ。残った的を撃てなくし、それを集めて大技を始める。ダメージは大技の爆発で与える。</summary>
        private void Fail()
        {
            _sounds.StopTargetCountdown();
            _sounds.PlayTargetsFailed(_center);
            _auraEffect.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
            _remainingForDrop.Clear();
            for (int i = 0; i < _activeCount; i++)
            {
                if (!_targets[i].gameObject.activeSelf)
                    continue;
                _targets[i].Deactivate();
                _remainingForDrop.Add(_targets[i].transform);
            }
            _dropping = true;
            TimedOut?.Invoke();
            _starDrop.Begin(_remainingForDrop);
        }

        private void OnStarDropPhaseStarted(KurageBossStarDropPhase phase)
        {
            if (phase != KurageBossStarDropPhase.Exploded || !IsActive)
                return;

            StopFailDamage();
            _failDamageCts = new CancellationTokenSource();
            DealFailDamageAsync(_player, _failDamageCts.Token).Forget();

            Finished?.Invoke(KurageBossTargetCountdownResult.TimedOut);
        }

        private async UniTaskVoid DealFailDamageAsync(PlayerStatus _player, CancellationToken ct)
        {
            float damagePerHit =
                (_status.CurrentAttackPower * _failDamageMultiplier) / _failDamageHits;

            for (int i = 0; i < _failDamageHits; i++)
            {
                if (ct.IsCancellationRequested || _player == null || _player.IsDead)
                    return;

                // 爆発はマップのほぼ全体に届く回避不能の攻撃なので、位置に関係なく当てる。
                // 避け損ねた被弾ではないので焦り度の「回避失敗」に数えない（継続ダメージと同じ扱い）。
                // 同じ理由で、直前の被弾による無敵時間で防がれないようにする
                _player.TakeDamage(damagePerHit, false, isDamageOverTime: true);

                float _failDamageInterval = _failDamageDuration / _failDamageHits;
                if (i < _failDamageHits - 1)
                {
                    bool canceled = await UniTask
                        .Delay(TimeSpan.FromSeconds(_failDamageInterval), cancellationToken: ct)
                        .SuppressCancellationThrow();

                    if (canceled)
                        return;
                }
            }

            End();
        }

        /// <summary>
        /// 連続ダメージシーケンスを止める関数
        /// </summary>
        private void StopFailDamage()
        {
            if (_failDamageCts == null)
                return;
            _failDamageCts.Cancel();
            _failDamageCts.Dispose();
            _failDamageCts = null;
        }

        private void End()
        {
            IsActive = false;
            _dropping = false;
            _timerStarted = false;
            _countdown = null;
            _sounds.StopTargetCountdown();
            _auraEffect.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
            _appearEffects.Clear();
            for (int i = 0; i < _activeCount; i++)
            {
                // シーンを閉じる時は、的がボスより先に消えていることがある
                if (_targets[i] == null)
                    continue;
                _targets[i].Deactivate();
                _targets[i].gameObject.SetActive(false);
            }
            _activeCount = 0;
            Ended?.Invoke();
        }

        private KurageBossShootingTarget GetTarget(int index)
        {
            while (_targets.Count <= index)
            {
                KurageBossShootingTarget created = Instantiate(_targetPrefab);
                created.Shot += _onTargetShot;
                created.gameObject.SetActive(false);
                _targets.Add(created);
            }
            return _targets[index];
        }

        private void OnDisable()
        {
            Cancel();
            StopFailDamage();
        }

        private void OnDestroy()
        {
            foreach (KurageBossShootingTarget target in _targets)
            {
                if (target != null)
                    Destroy(target.gameObject);
            }
            StopFailDamage();
        }

        private void OnDrawGizmosSelected()
        {
            if (_patterns == null)
                return;
            Vector3 center = transform.position + Vector3.up * _centerHeight;
            foreach (KurageBossTargetPattern pattern in _patterns)
            {
                if (pattern != null)
                    pattern.DrawGizmos(center);
            }
        }
    }
}
