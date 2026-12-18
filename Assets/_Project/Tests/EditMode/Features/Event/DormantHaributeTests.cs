using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 機能停止したハリボテの置き物で、床に着ける量とブレンドシェイプ名の当たり判定の検証。
    /// </summary>
    public class DormantHaributeTests
    {
        [Test]
        public void LiftToGround_FloatingModel_MovesDown()
        {
            Assert.AreEqual(-2f, RestOnGround.LiftToGround(minY: -42.8f, groundY: -44.8f), 0.0001f);
        }

        [Test]
        public void LiftToGround_SunkModel_MovesUp()
        {
            Assert.AreEqual(
                0.5f,
                RestOnGround.LiftToGround(minY: -45.3f, groundY: -44.8f),
                0.0001f
            );
        }

        [TestCase("電源OFF", "電源OFF", true)]
        [TestCase("球.002.電源OFF", "電源OFF", true)]
        [TestCase("半目", "電源OFF", false)]
        [TestCase("COFF", "OFF", false)]
        [TestCase("", "電源OFF", false)]
        [TestCase("電源OFF", "", false)]
        public void Matches_ByNameOrDottedSuffix(string actual, string wanted, bool expected)
        {
            Assert.AreEqual(expected, BlendShapeSwitch.Matches(actual, wanted));
        }
    }
}
