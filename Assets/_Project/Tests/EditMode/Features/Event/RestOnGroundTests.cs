using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 置き物を床に着けるために動かす量(RestOnGround.LiftToGround)の検証。
    /// </summary>
    public class RestOnGroundTests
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
    }
}
