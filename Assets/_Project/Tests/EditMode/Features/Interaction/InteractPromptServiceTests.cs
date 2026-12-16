using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 操作プロンプトの「目立つ色で出すか」が、出す側の指定どおりに伝わり、消すと戻ることの検証。
    /// </summary>
    public class InteractPromptServiceTests
    {
        [SetUp]
        public void SetUp() => InteractPromptService.ResetState();

        [TearDown]
        public void TearDown() => InteractPromptService.ResetState();

        [Test]
        public void Show_DefaultsToNormalColor()
        {
            var owner = new object();

            InteractPromptService.Show(owner, "[E] 調べる");

            Assert.IsFalse(InteractPromptService.Highlighted);
        }

        [Test]
        public void Show_Highlighted_IsKeptUntilHidden()
        {
            var owner = new object();

            InteractPromptService.Show(owner, "[E] 調べる", highlighted: true);
            Assert.IsTrue(InteractPromptService.Highlighted);

            InteractPromptService.Hide(owner);
            Assert.IsFalse(InteractPromptService.Highlighted);
        }

        [Test]
        public void Show_ChangingOnlyTheHighlight_NotifiesAgain()
        {
            var owner = new object();
            var notified = 0;
            InteractPromptService.LabelChanged += _ => notified++;

            InteractPromptService.Show(owner, "[E] 調べる");
            InteractPromptService.Show(owner, "[E] 調べる", highlighted: true);

            Assert.AreEqual(2, notified, "文言が同じでも、色の指定が変われば描き直させる");
        }
    }
}
