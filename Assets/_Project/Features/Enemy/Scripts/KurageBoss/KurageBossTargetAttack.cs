using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲボスの的当て攻撃の中身。ボスの周りに的を出して回し、制限時間内にプレイヤーが矢で全部壊せなければ
    /// 大きなダメージを与える。弓で正確に狙わせる場面を作り、焦った時の照準の振れ（ジッター）を測れるようにする狙い。
    ///
    /// 流れ: 予兆（的が少しずつ現れる。撃てない）→ 制限時間（撃てる）→ 全部壊したら終わり / 時間切れなら大ダメージで終わり。
    /// 的の置き方と回り方は <see cref="KurageBossTargetPattern"/>、時間と残りの数は <see cref="KurageBossTargetCountdown"/> の担当。
    /// ボスの動き（止まって待つ）は KurageBossTargetVolleyState の担当。
    ///
    /// 画面は揺らさない（揺れが照準の振れに混ざるため）。ボスのアニメーションや演出は、下のイベントを購読して付ける。
    /// </summary>
    [RequireComponent(typeof(EnemyStatus))]
    [RequireComponent(typeof(KurageBossSounds))]
    public sealed class KurageBossTargetAttack : MonoBehaviour
    {
        [Tooltip("的のプレハブ。見た目は仮なので、モデルとマテリアルは差し替えてよい")]
        [SerializeField]
        private KurageBossShootingTarget _targetPrefab;

        [Tooltip("的の出し方。使うたびにこの中からランダムに選ぶ")]
        [SerializeField]
        private KurageBossTargetPattern[] _patterns;

        [Tooltip(
            "的が回る中心の、ボスの位置（ピボット）からの高さ（m）。ボスの体の中心あたりに合わせる"
        )]
        [SerializeField]
        private float _centerHeight = 3f;

        [Tooltip(
            "予兆の長さ（秒）。この間に的が現れ、まだ撃てない。敵の攻撃の溜めに合わせて1〜2秒"
        )]
        [SerializeField, Range(1f, 2f)]
        private float _telegraphDuration = 1.5f;

        [Tooltip(
            "制限時間（秒）。落ち着いて撃てば間に合う長さにする（急がされて振れたのか、焦って振れたのかを分けるため）"
        )]
        [SerializeField, Min(0.1f)]
        private float _timeLimit = 10f;

        [Tooltip("時間切れの時のダメージ。攻撃力に掛ける倍率（通常の攻撃は 1 前後）")]
        [SerializeField, Min(0f)]
        private float _failDamageMultiplier = 4f;

        // 作った的は消さずに使い回す
        private readonly List<KurageBossShootingTarget> _targets = new();
        private readonly List<KurageBossTargetOrbit> _orbits = new();
        private Action<KurageBossShootingTarget> _onTargetShot;

        private EnemyStatus _status;
        private KurageBossSounds _sounds;
        private PlayerStatus _player;
        private KurageBossTargetCountdown _countdown;
        private Vector3 _center;
        private float _elapsed;
        private int _activeCount;

        /// <summary>予兆が始まり、的が現れ始めた。</summary>
        public event Action TelegraphStarted;

        /// <summary>的が出切って撃てるようになり、制限時間が始まった。</summary>
        public event Action TargetsActivated;

        /// <summary>的が1つ壊れた。引数は壊れた位置。</summary>
        public event Action<Vector3> TargetBroken;

        /// <summary>攻撃が終わった（全部壊した、または時間切れ）。中断（<see cref="Cancel"/>）では呼ばない。</summary>
        public event Action<KurageBossTargetCountdownResult> Finished;

        /// <summary>予兆から終わりまでの間か。</summary>
        public bool IsActive { get; private set; }

        /// <summary>予兆の最中か（まだ撃てない）。</summary>
        public bool IsTelegraphing => IsActive && _countdown == null;

        /// <summary>残り時間（秒）。予兆の間は制限時間そのもの。時間の表示に使う。</summary>
        public float RemainingSeconds => _countdown?.RemainingSeconds ?? _timeLimit;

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
        }

        /// <summary>的を出して攻撃を始める。</summary>
        /// <param name="pattern">使う出し方。null なら並べた中から選ぶ</param>
        public void Begin(PlayerStatus player, KurageBossTargetPattern pattern = null)
        {
            if (IsActive)
                return;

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
            for (int i = 0; i < _activeCount; i++)
            {
                KurageBossShootingTarget target = GetTarget(i);
                target.transform.position = _orbits[i].PositionAt(_center, 0f);
                target.ShowAppearing(0f);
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
            if (IsActive)
                End();
        }

        private void Update()
        {
            if (!IsActive)
                return;

            _elapsed += Time.deltaTime;
            MoveTargets();

            if (_countdown == null)
            {
                UpdateTelegraph();
                return;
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

        private void UpdateTelegraph()
        {
            if (_elapsed < _telegraphDuration)
            {
                float progress = _elapsed / _telegraphDuration;
                for (int i = 0; i < _activeCount; i++)
                    _targets[i].ShowAppearing(progress);
                return;
            }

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

        private void Fail()
        {
            _sounds.PlayTargetsFailed(_center);
            End();
            // 時間切れのダメージは、避け損ねた被弾ではないので焦り度の「回避失敗」に数えない（継続ダメージと同じ扱い）。
            // 同じ理由で、直前の被弾による無敵時間で防がれないようにする
            _player.TakeDamage(
                _status.CurrentAttackPower * _failDamageMultiplier,
                false,
                isDamageOverTime: true
            );
            Finished?.Invoke(KurageBossTargetCountdownResult.TimedOut);
        }

        private void End()
        {
            IsActive = false;
            _countdown = null;
            for (int i = 0; i < _activeCount; i++)
            {
                _targets[i].Deactivate();
                _targets[i].gameObject.SetActive(false);
            }
            _activeCount = 0;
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

        private void OnDisable() => Cancel();

        private void OnDestroy()
        {
            foreach (KurageBossShootingTarget target in _targets)
            {
                if (target != null)
                    Destroy(target.gameObject);
            }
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
