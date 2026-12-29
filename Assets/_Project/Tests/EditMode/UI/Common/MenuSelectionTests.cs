using CreativeAI.UI;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// メニューの項目を動かすときの、押せない項目の飛ばし方と端での回り方の検証。
    /// </summary>
    public sealed class MenuSelectionTests
    {
        [Test]
        public void Move_Down_GoesToTheNextItem()
        {
            Assert.AreEqual(1, MenuSelection.Move(new[] { true, true }, 0, 1));
        }

        [Test]
        public void Move_Up_FromTheTop_WrapsToTheBottom()
        {
            Assert.AreEqual(1, MenuSelection.Move(new[] { true, true }, 0, -1));
        }

        [Test]
        public void Move_SkipsItemsThatCannotBePressed()
        {
            Assert.AreEqual(2, MenuSelection.Move(new[] { true, false, true }, 0, 1));
        }

        [Test]
        public void Move_WhenNoOtherItemIsAvailable_StaysOnTheCurrentOne()
        {
            Assert.AreEqual(0, MenuSelection.Move(new[] { true, false }, 0, 1));
        }

        [Test]
        public void Move_WhenNothingIsAvailable_ReturnsMinusOne()
        {
            Assert.AreEqual(-1, MenuSelection.Move(new[] { false, false }, 0, 1));
        }
    }
}
