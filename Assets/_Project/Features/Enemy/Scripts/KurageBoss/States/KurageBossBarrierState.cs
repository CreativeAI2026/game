namespace CreativeAI.Gameplay
{
    /// <summary>
    /// バリアを張っている間のボス。その場に止まって、バリア（<see cref="KurageBossBarrier"/>）が割れるまで待ち、
    /// 割れたら怯む。張っている間は、的当てと同じ触手を掲げた構え（Animator の TargetPose）を取り続ける。
    /// このステートの間は攻撃中（<see cref="KurageBossController.IsAttacking"/>）として扱う。
    /// 焦り度の逃避の指標が、敵の攻撃中の距離の取り方を数えないため（弾が飛んでくる間に距離を取るのは自然な行動）。
    /// </summary>
    public sealed class KurageBossBarrierState : KurageBossBaseState
    {
        private readonly int _phaseIndex;
        private bool _broken;

        /// <param name="phaseIndex">今のHPの段階。弾の撃ち方を決める</param>
        public KurageBossBarrierState(KurageBossController controller, int phaseIndex)
            : base(controller)
        {
            _phaseIndex = phaseIndex;
        }

        public override void Enter()
        {
            boss.Barrier.Broken += OnBroken;
            boss.Barrier.Begin(boss.Player, _phaseIndex);
            boss.Animator.SetBool(KurageBossAnimatorParams.TargetPose, true);
        }

        private void OnBroken() => _broken = true;

        public override void Update()
        {
            boss.Mover.Move(0f, 0f);
            FaceStage();

            // 構えを解くのは Exit。TargetsCleared（的当ての怯み）は立てない。
            // 怯みのステートが立てる Flinch と重なると、怯みが2回始まるため
            if (_broken)
                boss.ChangeState(new KurageBossFlinchState(boss));
        }

        public override void Exit()
        {
            boss.Barrier.Broken -= OnBroken;
            // 割れる前にほかのステートへ移る（倒れた時など）なら、バリアと弾を片付ける
            boss.Barrier.Cancel();
            boss.Animator.SetBool(KurageBossAnimatorParams.TargetPose, false);
        }
    }
}
