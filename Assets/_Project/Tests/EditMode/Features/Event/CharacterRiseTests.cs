using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 倒れて止まっていた人物が起動して起き上がる動きで、顔の点滅と位置・向きの変わり方の検証。
    /// </summary>
    public class CharacterRiseTests
    {
        private static readonly Vector3 Start = new(1f, 0f, 2f);
        private static readonly Vector3 End = new(1f, 3f, 2f);
        private static readonly Quaternion StartRotation = Quaternion.Euler(-30f, 223f, 0f);
        private static readonly Quaternion EndRotation = Quaternion.Euler(0f, 223f, 0f);

        private static void Pose(float t, out Vector3 position, out Quaternion rotation) =>
            CharacterRise.PoseAt(
                t,
                Start,
                StartRotation,
                End,
                EndRotation,
                out position,
                out rotation
            );

        [Test]
        public void FaceOffWeight_StartsOff_FlickersThenStaysOn()
        {
            Assert.AreEqual(100f, CharacterRise.FaceOffWeight(0f), "最初は顔が消えている");
            Assert.AreEqual(0f, CharacterRise.FaceOffWeight(0.25f), "一瞬点く");
            Assert.AreEqual(100f, CharacterRise.FaceOffWeight(0.35f), "また消える");
            Assert.AreEqual(0f, CharacterRise.FaceOffWeight(0.5f), "そのあとは点いたまま");
            Assert.AreEqual(0f, CharacterRise.FaceOffWeight(10f));
        }

        [Test]
        public void PoseAt_BeforeLiftDelay_StaysAtStart()
        {
            Pose(CharacterRise.LiftDelay * 0.5f, out var position, out var rotation);

            Assert.That(position, Is.EqualTo(Start));
            Assert.That(Quaternion.Angle(rotation, StartRotation), Is.LessThan(0.01f));
        }

        [Test]
        public void PoseAt_AfterTheRise_IsAtEnd()
        {
            Pose(
                CharacterRise.LiftDelay + CharacterRise.LiftSeconds + 1f,
                out var position,
                out var rotation
            );

            Assert.That(position, Is.EqualTo(End));
            Assert.That(Quaternion.Angle(rotation, EndRotation), Is.LessThan(0.01f));
        }

        [Test]
        public void PoseAt_Midway_IsBetweenAndRising()
        {
            Pose(
                CharacterRise.LiftDelay + CharacterRise.LiftSeconds * 0.5f,
                out var halfway,
                out _
            );
            Pose(CharacterRise.LiftDelay + CharacterRise.LiftSeconds * 0.75f, out var later, out _);

            Assert.That(
                halfway.y,
                Is.EqualTo(1.5f).Within(0.01f),
                "半分の時点は、なめらかな動きのちょうど真ん中"
            );
            Assert.Greater(later.y, halfway.y, "上がり続ける");
        }
    }
}
