using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>主人公の構えの command が、主人公がいなくても落ちないことを確かめる。</summary>
    public class EventPlayerStanceTests
    {
        [Test]
        public void GuardAndEnd_WithoutPlayer_DoNothing()
        {
            Assert.DoesNotThrow(EventPlayerStance.Guard);
            Assert.DoesNotThrow(EventPlayerStance.GuardEnd);
        }

        [Test]
        public void ReadyAndEnd_WithoutPlayer_DoNothing()
        {
            Assert.DoesNotThrow(EventPlayerStance.Ready);
            Assert.DoesNotThrow(EventPlayerStance.ReadyEnd);
        }
    }
}
