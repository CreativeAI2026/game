using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 戦闘の制限時間の数え方と、残り時間の表示の検証。
    /// 始めてから決めた秒数で1回だけ時間切れになり、止めたら残りはそのまま残り、表示は分:秒.ミリ秒になる。
    /// </summary>
    public class BattleTimeLimitTests
    {
        [Test]
        public void 始めるまでは数えず決めた秒数で1回だけ時間切れになる()
        {
            var countdown = new TimeLimitCountdown(10f);

            Assert.That(countdown.Tick(100f), Is.False, "始める前は数えない");
            Assert.That(countdown.Remaining, Is.EqualTo(10f));

            countdown.Start();
            Assert.That(countdown.Tick(9.5f), Is.False);
            Assert.That(countdown.Tick(1f), Is.True);
            Assert.That(countdown.Remaining, Is.EqualTo(0f));
            Assert.That(countdown.Tick(1f), Is.False, "時間切れは1回だけ");

            countdown.Start();
            Assert.That(countdown.IsRunning, Is.False, "時間切れの後は数え直さない");
        }

        [Test]
        public void 止めたら残り時間はそのまま残り数えない()
        {
            var countdown = new TimeLimitCountdown(10f);
            countdown.Start();
            countdown.Tick(3f);
            countdown.Stop();

            Assert.That(countdown.Tick(100f), Is.False);
            Assert.That(countdown.Remaining, Is.EqualTo(7f).Within(0.0001f));
        }

        [Test]
        public void 残り時間は分と秒とミリ秒で表示する()
        {
            Assert.That(BattleTimeLimitView.Format(179.4815f), Is.EqualTo("02:59.481"));
            Assert.That(BattleTimeLimitView.Format(0f), Is.EqualTo("00:00.000"));
            Assert.That(BattleTimeLimitView.Format(-1f), Is.EqualTo("00:00.000"));
        }
    }
}
