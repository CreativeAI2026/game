using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// クラゲの的当てで、時間内に的を全部壊したか・時間切れかを正しく決めるかの確認。
    /// </summary>
    public sealed class KurageBossTargetCountdownTests
    {
        [Test]
        public void BreakingEveryTarget_InTime_IsCleared()
        {
            var countdown = new KurageBossTargetCountdown(3, 10f);

            Assert.AreEqual(KurageBossTargetCountdownResult.Running, countdown.BreakTarget());
            countdown.Tick(4f);
            Assert.AreEqual(KurageBossTargetCountdownResult.Running, countdown.BreakTarget());
            Assert.AreEqual(KurageBossTargetCountdownResult.Cleared, countdown.BreakTarget());
            Assert.AreEqual(0, countdown.RemainingTargets);
        }

        [Test]
        public void TargetsLeft_WhenTimeRunsOut_IsTimedOut()
        {
            var countdown = new KurageBossTargetCountdown(5, 10f);
            countdown.BreakTarget();

            Assert.AreEqual(KurageBossTargetCountdownResult.Running, countdown.Tick(9.9f));
            Assert.AreEqual(KurageBossTargetCountdownResult.TimedOut, countdown.Tick(0.2f));
            Assert.AreEqual(0f, countdown.RemainingSeconds);
            Assert.AreEqual(4, countdown.RemainingTargets);
        }

        [Test]
        public void BreakingAfterTimeOut_DoesNotClear()
        {
            var countdown = new KurageBossTargetCountdown(1, 1f);
            countdown.Tick(1f);

            Assert.AreEqual(KurageBossTargetCountdownResult.TimedOut, countdown.BreakTarget());
            Assert.AreEqual(1, countdown.RemainingTargets);
        }

        [Test]
        public void TickAfterCleared_StaysCleared()
        {
            var countdown = new KurageBossTargetCountdown(1, 1f);
            countdown.BreakTarget();

            Assert.AreEqual(KurageBossTargetCountdownResult.Cleared, countdown.Tick(5f));
        }
    }
}
