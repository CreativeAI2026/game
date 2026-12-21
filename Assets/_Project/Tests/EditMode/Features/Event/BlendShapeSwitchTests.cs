using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// ブレンドシェイプ名の当たり判定(BlendShapeSwitch.Matches)の検証。
    /// </summary>
    public class BlendShapeSwitchTests
    {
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
