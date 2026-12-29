using System.Collections.Generic;
using CreativeAI.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// イベント演出をまとめて判定するときの、置き直す順番と画像の名前の検証。
    /// </summary>
    public sealed class EventStagingBatchTests
    {
        private static StagedMoment Moment(string shotId, int part = 1, params string[] actors)
        {
            var placed = new Dictionary<string, StagedActor>();
            foreach (var name in actors)
                placed[name] = new StagedActor(Vector3.zero, 0f);
            return new StagedMoment(shotId, 0, part, placed);
        }

        private static IReadOnlyList<string> NoSubjects(string shotId) => new string[0];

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

            var picked = EventStagingBatch.MomentsToSolve(moments, _ => true, NoSubjects);

            Assert.That(picked, Is.EqualTo(new[] { 0, 2 }));
        }

        [Test]
        public void MomentsToSolve_SkipsShotsThatCannotBeSolved()
        {
            var moments = new List<StagedMoment> { Moment("manual"), Moment("wide") };

            var picked = EventStagingBatch.MomentsToSolve(moments, id => id == "wide", NoSubjects);

            Assert.That(picked, Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void MomentsToSolve_PicksTheMomentWhereTheMostSubjectsAreOut()
        {
            // 途中でハリボテが出てくる場面は、全員がそろったほうで解く(出てくる人が立ち絵の裏に入らないように)。
            var moments = new List<StagedMoment>
            {
                Moment("talk", 1, "Sumire", "Player"),
                Moment("talk", 2, "Sumire", "Player", "Haribote"),
                Moment("talk", 3, "Sumire", "Player", "Haribote"),
            };

            var picked = EventStagingBatch.MomentsToSolve(
                moments,
                _ => true,
                _ => new[] { "Sumire", "Player", "Haribote" }
            );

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
