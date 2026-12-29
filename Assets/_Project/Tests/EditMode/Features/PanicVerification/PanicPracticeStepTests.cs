using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 操作の練習の課題が、実際に操作した分だけで達成になるかの検証。
    /// </summary>
    public class PanicPracticeStepTests
    {
        [Test]
        public void 続ける課題は操作している時間だけを合計する()
        {
            bool isHeld = false;
            var step = new PanicPracticeHoldStep("歩く", 1f, () => isHeld);
            step.Begin();

            Assert.That(step.Tick(5f), Is.False);
            isHeld = true;
            Assert.That(step.Tick(0.6f), Is.False);
            isHeld = false;
            Assert.That(step.Tick(5f), Is.False);
            isHeld = true;
            Assert.That(step.Tick(0.6f), Is.True);
        }

        [Test]
        public void 回数の課題は始まる前の分を数えない()
        {
            int total = 3;
            var step = new PanicPracticeCountStep("攻撃", 2, () => total);
            step.Begin();

            Assert.That(step.Tick(0f), Is.False);
            total = 4;
            Assert.That(step.Tick(0f), Is.False);
            total = 5;
            Assert.That(step.Tick(0f), Is.True);
        }

        [Test]
        public void できなくても先へ進めてよい時は終わる()
        {
            bool canMoveOn = false;
            bool hasPrepared = false;
            var step = new PanicPracticeCountStep(
                "パリィ",
                1,
                () => 0,
                onBegin: () => hasPrepared = true,
                canMoveOn: () => canMoveOn
            );
            step.Begin();

            Assert.That(hasPrepared, Is.True);
            Assert.That(step.Tick(0f), Is.False);
            canMoveOn = true;
            Assert.That(step.Tick(0f), Is.True);
        }
    }
}
