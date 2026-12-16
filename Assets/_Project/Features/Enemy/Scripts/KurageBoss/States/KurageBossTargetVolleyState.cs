namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 的当て攻撃の間のボス。その場に止まって、的（<see cref="KurageBossTargetAttack"/>）が片付くまで待つ。
    /// 的が出ている間は、わっか投げで両方の触手を掲げた所で止めた構え（Animator の TargetPose）を取り続ける。
    /// このステートの間は攻撃中（<see cref="KurageBossController.IsAttacking"/>）として扱う。
    /// 焦り度の逃避の指標が、敵の攻撃中の距離の取り方を数えないため。
    /// </summary>
    public sealed class KurageBossTargetVolleyState : KurageBossBaseState
    {
        private readonly KurageBossTargetPattern _pattern;

        /// <param name="pattern">使う出し方。null ならボスに並べた中から選ぶ(デバッグで決めて出す時に指定する)</param>
        public KurageBossTargetVolleyState(
            KurageBossController controller,
            KurageBossTargetPattern pattern = null
        )
            : base(controller)
        {
            _pattern = pattern;
        }

        public override void Enter()
        {
            // 前回の的当てで立てたまま使われなかった合図を残さない
            boss.Animator.ResetTrigger(KurageBossAnimatorParams.TargetsCleared);
            boss.TargetAttack.Finished += OnFinished;
            boss.TargetAttack.Begin(boss.PlayerStatus, _pattern);
        }

        private void OnFinished(KurageBossTargetCountdownResult result)
        {
            // 構えを解くのと同じフレームに立てる。Animator はこれで怯みか移動かを選ぶ
            if (result == KurageBossTargetCountdownResult.Cleared)
                boss.Animator.SetTrigger(KurageBossAnimatorParams.TargetsCleared);
        }

        public override void Update()
        {
            boss.Mover.Move(0f, 0f);
            FaceStage();
            boss.Animator.SetBool(
                KurageBossAnimatorParams.TargetPose,
                boss.TargetAttack.HoldsCastingPose
            );

            if (!boss.TargetAttack.IsActive)
                boss.FinishAttack();
        }

        public override void Exit()
        {
            boss.TargetAttack.Finished -= OnFinished;
            // 的が残ったままほかのステートへ移る（倒れた時など）なら、的を片付ける
            boss.TargetAttack.Cancel();
            boss.Animator.SetBool(KurageBossAnimatorParams.TargetPose, false);
        }
    }
}
