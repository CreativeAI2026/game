using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// クラゲの的当て失敗の大技で、経過時間から正しい段階と進み具合を返すかの確認。
    /// </summary>
    public sealed class KurageBossStarDropTimelineTests
    {
        // 集まる1秒・光る1秒・待つ1秒・点滅1秒・落下2秒（合計6秒）
        private static KurageBossStarDropTimeline CreateTimeline() =>
            new KurageBossStarDropTimeline(1f, 1f, 1f, 1f, 2f);

        [TestCase(0f, KurageBossStarDropPhase.Gather)]
        [TestCase(0.99f, KurageBossStarDropPhase.Gather)]
        [TestCase(1f, KurageBossStarDropPhase.Flash)]
        [TestCase(2.5f, KurageBossStarDropPhase.Hover)]
        [TestCase(3.5f, KurageBossStarDropPhase.Flicker)]
        [TestCase(5.9f, KurageBossStarDropPhase.Fall)]
        [TestCase(6f, KurageBossStarDropPhase.Exploded)]
        [TestCase(100f, KurageBossStarDropPhase.Exploded)]
        public void PhaseAt_FollowsTheOrder(float elapsed, KurageBossStarDropPhase expected)
        {
            Assert.AreEqual(expected, CreateTimeline().PhaseAt(elapsed, out _));
        }

        [Test]
        public void PhaseAt_GivesProgressWithinThePhase()
        {
            KurageBossStarDropTimeline timeline = CreateTimeline();

            timeline.PhaseAt(5f, out float halfwayDown);
            timeline.PhaseAt(0.25f, out float quarterGathered);

            Assert.AreEqual(0.5f, halfwayDown, 1e-4f);
            Assert.AreEqual(0.25f, quarterGathered, 1e-4f);
        }

        [Test]
        public void TotalSeconds_IsTheSumOfPhases()
        {
            Assert.AreEqual(6f, CreateTimeline().TotalSeconds, 1e-4f);
        }

        [Test]
        public void Twinkle_StaysBetweenZeroAndOne_AndChanges()
        {
            float min = 1f;
            float max = 0f;
            for (float time = 0f; time < 5f; time += 0.02f)
            {
                float twinkle = KurageBossStarDropTimeline.Twinkle(time, 6f);
                Assert.That(twinkle, Is.InRange(0f, 1f));
                min = UnityEngine.Mathf.Min(min, twinkle);
                max = UnityEngine.Mathf.Max(max, twinkle);
            }
            // 点滅して見えるだけの明暗の差があるか
            Assert.Greater(max - min, 0.3f);
        }
    }
}
