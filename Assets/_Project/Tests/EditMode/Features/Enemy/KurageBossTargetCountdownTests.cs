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

        // カチが鳴った直後に一段上がり、次のカチまでは止まっている（10秒なら一段 0.1）
        [TestCase(0f, 0f)]
        [TestCase(0.15f, 0.1f)]
        [TestCase(0.9f, 0.1f)]
        [TestCase(1.075f, 0.15f)]
        [TestCase(5.5f, 0.6f)]
        [TestCase(9.5f, 1f)]
        [TestCase(10f, 1f)]
        public void ChargeLevel_RisesOneStepPerSecond(float elapsed, float expected)
        {
            var countdown = new KurageBossTargetCountdown(5, 10f);
            countdown.Tick(elapsed);

            Assert.AreEqual(expected, countdown.ChargeLevel(0.15f), 1e-4f);
        }
    }
}
