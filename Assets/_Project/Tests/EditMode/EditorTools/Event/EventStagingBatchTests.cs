using System.Collections.Generic;
using CreativeAI.EditorTools;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// イベント演出をまとめて判定するときの、置き直す順番と画像の名前の検証。
    /// </summary>
    public sealed class EventStagingBatchTests
    {
        private static StagedMoment Moment(string shotId, int part = 1) =>
            new(shotId, 0, part, new Dictionary<string, StagedActor>());

        [Test]
        public void MomentsToSolve_PicksTheFirstMomentOfEachShotInOrder()
        {
            var moments = new List<StagedMoment>
            {
                Moment("talk"),
                Moment("talk", 2),
                Moment("close"),
                Moment("talk"),
            };

            var picked = EventStagingBatch.MomentsToSolve(moments, _ => true);

            Assert.That(picked, Is.EqualTo(new[] { 0, 2 }));
        }

        [Test]
        public void MomentsToSolve_SkipsShotsThatCannotBeSolved()
        {
            var moments = new List<StagedMoment> { Moment("manual"), Moment("wide") };

            var picked = EventStagingBatch.MomentsToSolve(moments, id => id == "wide");

            Assert.That(picked, Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void ImageName_JoinsEventShotAndPart()
        {
            Assert.That(
                EventStagingBatch.ImageName("9_battle_jellyfish", "9_talk_shot", 2),
                Is.EqualTo("9_battle_jellyfish_9_talk_shot_2.png")
            );
        }
    }
}
