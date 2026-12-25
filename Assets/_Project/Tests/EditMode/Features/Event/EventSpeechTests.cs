using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 会話で話している人の記録と、話す動きの強さ(出だし・話し終わり・送ったあと)の検証。
    /// </summary>
    public sealed class EventSpeechTests
    {
        [Test]
        public void TryGet_SpeakerWithThatPrefix_RisesToFullStrength()
        {
            EventSpeech.Begin("aoi_normal", "よう、元気か", 10f);

            Assert.IsTrue(EventSpeech.TryGet("aoi_", 10.5f, out var weight, out var elapsed));
            Assert.AreEqual(1f, weight, 0.0001f);
            Assert.AreEqual(0.5f, elapsed, 0.0001f);
        }

        [Test]
        public void TryGet_OtherSpeaker_IsFalse()
        {
            EventSpeech.Begin("haribote_normal", "ピピ", 10f);

            Assert.IsFalse(EventSpeech.TryGet("aoi_", 10.5f, out _, out _));
        }

        [Test]
        public void TryGet_NoPortrait_IsFalse()
        {
            EventSpeech.Begin(null, "地の文", 10f);

            Assert.IsFalse(EventSpeech.TryGet("aoi_", 10.5f, out _, out _));
        }

        [Test]
        public void TryGet_StartsFromZero()
        {
            EventSpeech.Begin("aoi_normal", "よう", 10f);

            EventSpeech.TryGet("aoi_", 10f, out var weight, out _);

            Assert.AreEqual(0f, weight, 0.0001f);
        }

        [Test]
        public void TryGet_AfterTheLineIsSpoken_FadesOutWhileStillShown()
        {
            // 短い台詞は、表示が残っていても話し終えたら止まる(送りを待つ間ずっと動き続けない)。
            EventSpeech.Begin("aoi_normal", "よう", 10f);
            var end = 10f + EventSpeech.TalkSeconds("よう");

            Assert.IsFalse(EventSpeech.TryGet("aoi_", end + 1f, out _, out _));
        }

        [Test]
        public void TryGet_RightAfterAdvancing_StillFadingOut()
        {
            // 送った瞬間に止めず、少しかけて戻す(ぱっと止まると不自然)。
            EventSpeech.Begin("aoi_normal", "長めの台詞をしゃべっているところ", 10f);
            EventSpeech.End(11f);

            Assert.IsTrue(EventSpeech.TryGet("aoi_", 11.1f, out var weight, out _));
            Assert.Greater(weight, 0f);
            Assert.Less(weight, 1f);
            Assert.IsNull(EventSpeech.CurrentPortrait);
        }

        [Test]
        public void TalkSeconds_GrowsWithTheTextButStaysWithinLimits()
        {
            Assert.AreEqual(0.8f, EventSpeech.TalkSeconds("あ"), 0.0001f);
            Assert.AreEqual(4f, EventSpeech.TalkSeconds(new string('あ', 200)), 0.0001f);
            Assert.Greater(EventSpeech.TalkSeconds("あいうえおかきくけこさしすせそ"), 0.8f);
        }
    }
}
