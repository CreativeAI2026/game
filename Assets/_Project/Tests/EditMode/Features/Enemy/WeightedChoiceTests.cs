using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 重みに比例して攻撃を選ぶ計算（WeightedChoice）が、乱数の位置どおりの候補を返すかの確認。
    /// </summary>
    public sealed class WeightedChoiceTests
    {
        [TestCase(0f, 0)]
        [TestCase(0.19f, 0)]
        [TestCase(0.21f, 1)]
        [TestCase(0.49f, 1)]
        [TestCase(0.51f, 2)]
        [TestCase(1f, 2)]
        public void Pick_ReturnsTheCandidateAtTheRoll(float roll, int expected)
        {
            // 合計 10 のうち 2・3・5 の幅で並ぶ
            Assert.AreEqual(expected, WeightedChoice.Pick(new[] { 2f, 3f, 5f }, roll));
        }

        [Test]
        public void Pick_NeverReturnsAZeroWeightCandidate()
        {
            for (float roll = 0f; roll <= 1f; roll += 0.05f)
            {
                Assert.AreNotEqual(0, WeightedChoice.Pick(new[] { 0f, 1f, 1f }, roll));
                Assert.AreNotEqual(2, WeightedChoice.Pick(new[] { 1f, 1f, 0f }, roll));
            }
        }

        [Test]
        public void Pick_WhenRollIsOne_ReturnsTheLastWeightedCandidate()
        {
            Assert.AreEqual(1, WeightedChoice.Pick(new[] { 1f, 1f, 0f }, 1f));
        }

        [Test]
        public void Pick_WhenAllWeightsAreZero_ReturnsMinusOne()
        {
            Assert.AreEqual(-1, WeightedChoice.Pick(new[] { 0f, 0f }, 0.5f));
        }
    }
}
