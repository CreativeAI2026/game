using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 剣固有のステートの基底クラス。
    /// Free → Guard / (共通の)Dash・Attack の遷移を管理し、
    /// パリィ成功時はGuardまたはParry → Attack への反撃遷移も可能。
    /// </summary>
    public abstract class SwordState : MeleeWeaponState
    {
        protected readonly SwordController sword;

        protected SwordState(SwordController context)
            : base(context)
        {
            sword = context;
        }
    }

    /// <summary>
    /// 待機ステート。コンボやガードの状態を完全にリセットし、
    /// 攻撃または防御の入力を待つ。
    /// </summary>
    public class SwordStateFree : SwordState
    {
        public SwordStateFree(SwordController context)
            : base(context) { }

        public override bool IsNeutral => true;

        public override void Enter()
        {
            sword.ReleaseControlLocks();
        }

        public override void Update()
        {
            // 防御が割れた後は、メーターが一定量戻るまで構えられない
            if (sword.Input.subAction && !sword.GuardGauge.IsBroken(Time.time))
            {
                sword.ChangeState(new SwordStateGuard(sword));
                return;
            }

            // 空中では消費せず先行入力として残す(着地後、期限内なら攻撃が出る)
            if (sword.CanStartGroundAction && sword.Input.ConsumeAttack())
            {
                sword.BeginAttack();
            }
        }
    }

    /// <summary>
    /// 防御ステート。subAction押下中はガード姿勢を維持する。
    /// ガード開始直後にパリィ受付タイマーが作動し、受付時間内の被弾はジャストパリィとなる。
    /// </summary>
    public class SwordStateGuard : SwordState
    {
        public SwordStateGuard(SwordController context)
            : base(context) { }

        public override void Enter()
        {
            sword.LockControls();
            sword.Animator.SetBool(PlayerAnimatorParams.IsGuarding, true);

            sword.GuardGauge.BeginGuard(Time.time);
        }

        public override void Update()
        {
            sword.Input.ConsumeAttack();

            // 割れたのに怯めなかった場合(掴まれ中など)も、構えたまま残さない
            if (!sword.Input.subAction || sword.GuardGauge.IsBroken(Time.time))
            {
                sword.ChangeState(new SwordStateFree(sword));
            }
        }

        public override void Exit()
        {
            sword.Animator.SetBool(PlayerAnimatorParams.IsGuarding, false);
            sword.GuardGauge.EndGuard(Time.time);
        }
    }

    /// <summary>
    /// パリィ成功（弾き返し）ステート。
    /// パリィモーション中に攻撃入力があれば、即座に反撃としてAttackステートへ遷移する。
    /// パリィクリップの RecoveryStart イベント以降は、移動か防御の押し直しで残りの硬直をキャンセルできる。
    /// 何も入力しなければ、ActionEnd イベントまで再生して終わる。
    /// </summary>
    public class SwordStateParry : SwordState
    {
        // Trigger を送ったのにパリィステートへ入れない(遷移の設定漏れ等)ときに打ち切るまでの猶予
        private const float EnterParryTimeout = 1.0f;

        private AnimationStateWatch _parryWatch;
        private bool _isRecoveryStarted;
        private bool _isActionEnded;

        // パリィした時の防御ボタンを一度離したか。押しっぱなしのまま硬直をキャンセルすると弾いた動きがすぐ消えるので、
        // 押し直した時だけキャンセルにする
        private bool _isGuardReleased;

        public SwordStateParry(SwordController context)
            : base(context) { }

        public override void Enter()
        {
            sword.LockControls();

            sword.StartAnimatorAction(PlayerAnimatorParams.Parry);

            _parryWatch.Begin();
            _isRecoveryStarted = false;
            _isActionEnded = false;
            _isGuardReleased = !sword.Input.subAction;
        }

        public override void Exit()
        {
            // 合図を残すと、抜けた後に何も受けていないのにパリィの動きが出てしまう
            sword.Animator.ResetTrigger(PlayerAnimatorParams.Parry);
        }

        public override void OnAnimationEvent(
            WeaponAnimationEventType type,
            AnimatorStateInfo sourceState
        )
        {
            // 連続でパリィした時は、消えていく前のパリィのイベントも届く。出し直した動きの終わりと取り違えないよう、移り変わりの間は無視する
            if (
                sourceState.shortNameHash != PlayerAnimatorStates.Parry
                || sword.Animator.IsInTransition(0)
            )
                return;

            if (type == WeaponAnimationEventType.RecoveryStart)
                _isRecoveryStarted = true;
            else if (type == WeaponAnimationEventType.ActionEnd)
                _isActionEnded = true;
        }

        public override void Update()
        {
            // パリィモーション中の攻撃入力で即反撃へ移行（キャンセル攻撃）
            if (sword.Input.ConsumeAttack())
            {
                sword.TargetEnemy = sword.FindMeleeTarget();
                sword.ChangeState(new MeleeStateAttack(sword));
                return;
            }

            _isGuardReleased |= !sword.Input.subAction;

            if (_isActionEnded || (_isRecoveryStarted && IsCancelRequested()))
            {
                Finish();
                return;
            }

            // 前のパリィから防御などへ戻る途中でパリィした時、戻りきった所を「抜けた」と取り違えないよう、
            // 抜けかけの間は入ったことにしない
            AnimationStateWatch.Progress progress = _parryWatch.Update(
                sword.Animator.IsHeadingTo(0, PlayerAnimatorStates.Parry, out _),
                EnterParryTimeout
            );

            if (progress == AnimationStateWatch.Progress.Left)
            {
                Debug.LogWarning(
                    $"[{sword.name}] パリィクリップの ActionEnd イベントを受信しないままパリィステートを抜けました。"
                        + "クリップに ActionEnd を追加してください。"
                );
                Finish();
            }
            else if (progress == AnimationStateWatch.Progress.TimedOut)
            {
                Debug.LogWarning(
                    $"[{sword.name}] Parry ステートへ遷移できませんでした。Animator の遷移設定を確認してください。"
                );
                Finish();
            }
        }

        // 残りの硬直をキャンセルする入力(防御の押し直しか、防御していない時の移動)があるか
        private bool IsCancelRequested()
        {
            return sword.Input.subAction ? _isGuardReleased : sword.Input.move.sqrMagnitude > 0.01f;
        }

        private void Finish()
        {
            // ガードボタンを押しっぱなしならGuardに戻り(IsGuarding で Animator もガードへ)、離していればFreeに戻る
            if (sword.Input.subAction)
            {
                sword.ChangeState(new SwordStateGuard(sword));
            }
            else
            {
                sword.ReturnAnimatorToLocomotion();
                sword.ChangeState(new SwordStateFree(sword));
            }
        }
    }
}
