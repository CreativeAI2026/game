using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// AI制御と物理を停止させる終端ステート。
    /// </summary>
    public sealed class TutorialBossDeathState : TutorialBossBaseState
    {
        public TutorialBossDeathState(TutorialBossController controller)
            : base(controller) { }

        public override bool IsCommitted => true;
        public override bool IsDead => true;

        public override void Enter()
        {
            DevLog.Log("[TutorialBoss] 死亡ステート開始");

            // 戦闘曲を止めて通常時の BGM へ戻す(TutorialBossAlertAudio が警戒の変化を受けて切り替える)
            boss.SetAlerted(false);

            if (boss.Agent != null)
            {
                boss.Agent.enabled = false;
            }

            if (boss.EnemyCollider != null)
            {
                boss.EnemyCollider.enabled = false;
            }

            if (boss.Animator != null)
            {
                boss.Animator.SetTrigger(TutorialBossAnimatorParams.Die);
            }

            boss.Sounds.PlayFallDownSound();
        }

        public override void Update() { }
    }
}
