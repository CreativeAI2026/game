using CreativeAI.Gameplay;
using CreativeAI.UI;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 会話中の既読行と選択済み選択肢の記録(行の同一判定・既読の記録先)の検証。
    /// </summary>
    public class DialogueSessionStateTests
    {
        [Test]
        public void BeginLine_FirstTime_IsNotRead_AndAfterMarkRead_IsRead()
        {
            var state = new DialogueSessionState();

            state.BeginLine("主人公", "hero_normal", "こんにちは");
            Assert.IsFalse(state.CurrentLineWasRead);

            state.MarkCurrentLineRead();
            state.BeginLine("主人公", "hero_normal", "こんにちは");
            Assert.IsTrue(state.CurrentLineWasRead);
        }

        [TestCase("敵", "hero_normal", "こんにちは")]
        [TestCase("主人公", "hero_smile", "こんにちは")]
        [TestCase("主人公", "hero_normal", "さようなら")]
        public void LineIdentity_DiffersWhenSpeakerPortraitOrTextDiffers(
            string speaker,
            string portrait,
            string text
        )
        {
            var state = new DialogueSessionState();
            state.MarkLineRead("主人公", "hero_normal", "こんにちは");

            Assert.IsFalse(state.IsLineRead(speaker, portrait, text));
            Assert.IsTrue(state.IsLineRead("主人公", "hero_normal", "こんにちは"));
        }

        [Test]
        public void SameLine_InAnotherEvent_IsNotRead()
        {
            var state = new DialogueSessionState();
            state.BeginScope("event_a");
            state.MarkLineRead("主人公", "hero_normal", "…");

            Assert.IsTrue(state.IsLineRead("主人公", "hero_normal", "…"));
            state.BeginScope("event_b");
            Assert.IsFalse(state.IsLineRead("主人公", "hero_normal", "…"));
        }

        [Test]
        public void ReadLines_AreRecordedInTheGivenStore()
        {
            var readLines = new DialogueReadLines();
            var first = new DialogueSessionState(readLines);
            first.BeginScope("event_a");
            first.MarkLineRead("主人公", "hero_normal", "こんにちは");

            // 同じ記録を使う別の会話UI(作り直した UI など)からも既読に見える
            var second = new DialogueSessionState(readLines);
            second.BeginScope("event_a");

            Assert.IsTrue(second.IsLineRead("主人公", "hero_normal", "こんにちは"));
        }

        [Test]
        public void MarkCurrentLineRead_BeforeAnyLine_DoesNothing()
        {
            var state = new DialogueSessionState();

            Assert.DoesNotThrow(state.MarkCurrentLineRead);
            Assert.IsNull(state.CurrentLineId);
        }

        [Test]
        public void BeginReward_IsTrackedAsRewardSpeakerLine()
        {
            var state = new DialogueSessionState();

            state.BeginReward("薬草を手に入れた");
            state.MarkCurrentLineRead();

            Assert.IsTrue(state.IsLineRead("reward", string.Empty, "薬草を手に入れた"));
        }

        [Test]
        public void MarkChoiceSelected_IgnoresEmptyAndDuplicates()
        {
            var state = new DialogueSessionState();

            state.MarkChoiceSelected(null);
            state.MarkChoiceSelected(string.Empty);
            state.MarkChoiceSelected("yes");
            state.MarkChoiceSelected("yes");

            Assert.AreEqual(1, state.SelectedChoiceValues.Count);
        }
    }
}
