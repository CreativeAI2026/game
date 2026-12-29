using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// チュートリアルボスの向き直りが、FPS によらず同じ速さになるかの検証。
    /// 補間は TutorialBossBaseState.TurnBlend。
    /// </summary>
    public class TutorialBossTurnBlendTests
    {
        // 残りの角度が、dt ごとに (1 - blend) 倍になる。1 秒ぶん繰り返したあとに残る割合を返す
        private static float RemainingAfterOneSecond(float speed, int fps)
        {
            float dt = 1f / fps;
            float remaining = 1f;
            for (int i = 0; i < fps; i++)
                remaining *= 1f - TutorialBossBaseState.TurnBlend(speed, dt);
            return remaining;
        }

        [TestCase(5f)]
        [TestCase(12f)]
        public void RemainingAfterOneSecond_IsTheSameAtAnyFps(float speed)
        {
            float at30 = RemainingAfterOneSecond(speed, 30);
            float at60 = RemainingAfterOneSecond(speed, 60);
            float at144 = RemainingAfterOneSecond(speed, 144);

            Assert.AreEqual(at60, at30, 1e-4f);
            Assert.AreEqual(at60, at144, 1e-4f);
        }

        [Test]
        public void Blend_NeverOvershootsEvenWithALongFrame()
        {
            Assert.That(TutorialBossBaseState.TurnBlend(20f, 1f), Is.LessThanOrEqualTo(1f));
        }
    }
}
