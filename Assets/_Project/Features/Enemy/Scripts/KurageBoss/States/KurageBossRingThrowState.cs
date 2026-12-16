using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// わっかの攻撃。リングのクリップで頭上のわっかを掴み(RingGrab)、放す(RingThrow)とわっかはその場で消え、プレイヤーの頭上で形づくられる。
    /// 放した後のわっかは <see cref="KurageBossHaloRing"/> が自分で動かすので、ボスはクリップが終われば次の行動へ移る。
    /// 捕まえた時の待機への切り替えは <see cref="KurageBossController"/> が行う。
    /// </summary>
    public sealed class KurageBossRingThrowState : KurageBossBaseState
    {
        // わっかを下ろす地点をステージの縁から内側へ離す距離（m）。縁ぎりぎりに下ろして避け場所が無くならないように
        private const float LandingEdgeInset = 1f;

        private bool _thrown;

        public KurageBossRingThrowState(KurageBossController controller)
            : base(controller) { }

        public override void Enter()
        {
            _thrown = false;
            boss.Animator.SetTrigger(KurageBossAnimatorParams.Ring);
        }

        public override void Update()
        {
            boss.Mover.Move(0f, 0f);
            FaceStage();

            if (IsAnimationFinished(KurageBossAnimatorParams.Ring))
                boss.FinishAttack();
        }

        public override void OnAnimationEvent(KurageBossAnimationEvent animationEvent)
        {
            switch (animationEvent)
            {
                case KurageBossAnimationEvent.RingGrab:
                    boss.Halo.Grab();
                    break;
                case KurageBossAnimationEvent.RingThrow:
                    if (!_thrown)
                        Release();
                    break;
            }
        }

        public override void Exit()
        {
            // 放す前に中断された(怯み等)ら、掴んでいたわっかを頭上へ戻す。放した後のわっかはそのまま続ける
            if (!_thrown)
                boss.Halo.ReturnToHead();
        }

        private void Release()
        {
            _thrown = true;
            boss.Halo.Release(boss.Player.transform, PickLanding);
        }

        /// <summary>わっかを下ろす地点。わっかが形づくられる瞬間のプレイヤーの足元を、ステージの上面の内側に収める。</summary>
        private Vector3 PickLanding()
        {
            Bounds stage = boss.Mover.Path.StageBounds;
            Vector3 landing = boss.Player.transform.position;
            landing.x = Mathf.Clamp(
                landing.x,
                stage.min.x + LandingEdgeInset,
                stage.max.x - LandingEdgeInset
            );
            landing.z = Mathf.Clamp(
                landing.z,
                stage.min.z + LandingEdgeInset,
                stage.max.z - LandingEdgeInset
            );
            landing.y = boss.Mover.Path.StageTopY;
            return landing;
        }
    }
}
