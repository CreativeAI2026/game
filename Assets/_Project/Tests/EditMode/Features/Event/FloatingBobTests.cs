using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 浮かせる揺れの上下のずれの計算の検証。
    /// </summary>
    public sealed class FloatingBobTests
    {
        [TestCase(0f, 0f)]
        [TestCase(0.625f, 0.1f)]
        [TestCase(1.25f, 0f)]
        [TestCase(1.875f, -0.1f)]
        public void Offset_FollowsASineWaveOverOnePeriod(float time, float expected)
        {
            Assert.AreEqual(expected, FloatingBob.Offset(time, 0.1f, 2.5f), 0.0001f);
        }
    }
}
