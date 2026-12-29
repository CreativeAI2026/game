using CreativeAI.EditorTools;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 会話の立ち絵とウィンドウが画面を覆う範囲を、UIRoot のプレハブから測る処理の検証。
    /// </summary>
    public sealed class ConversationUiLayoutTests
    {
        [Test]
        public void Load_MeasuresPortraitsOnEachSideAndTheWindowAtTheBottom()
        {
            var layout = ConversationUiLayout.Load();

            Assert.That(layout, Is.Not.Null);
            Assert.That(layout.IsLeft("aoi_normal"), Is.True);
            Assert.That(layout.IsLeft("sumire_normal"), Is.False);
            Assert.That(layout.Portrait("aoi_normal").XCenter, Is.LessThan(0.5f));
            Assert.That(layout.Portrait("sumire_normal").XCenter, Is.GreaterThan(0.5f));
            Assert.That(layout.Window.XCenter, Is.EqualTo(0.5f).Within(0.05f));
            Assert.That(layout.Window.YMin, Is.InRange(0f, 0.2f));
            Assert.That(layout.Window.YMax, Is.LessThan(0.5f));
        }
    }
}
