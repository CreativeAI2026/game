using System.Collections.Generic;
using CreativeAI.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 演出カメラの構図ルール(頭切れ・重なり・肩越し・引きの探し方)の検証。
    /// </summary>
    public sealed class ShotFramingRulesTests
    {
        private static FramingSubject Person(
            string name,
            float x,
            float z,
            float height = 4.3f,
            float yaw = 180f
        ) => new(name, new Vector3(x, 0f, z), 0f, height, 1.3f, yaw);

        private static bool NeverBlocked(Vector3 from, Vector3 to) => false;

        private static bool AlwaysFree(Vector3 position) => true;

        [Test]
        public void Viewport_PointStraightAhead_IsAtCenter()
        {
            var pose = new ShotPose(Vector3.zero, 0f, 0f, 40f);

            var v = ShotFramingRules.Viewport(pose, new Vector3(0f, 0f, 10f));

            Assert.That(v.x, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(v.y, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(v.z, Is.EqualTo(10f).Within(1e-4f));
        }

        [Test]
        public void FindIssues_CameraTooClose_ReportsHeadCut()
        {
            // 目の高さから 3m で、4.3m の人物を画角 40 で映すと頭が入らない。
            var pose = new ShotPose(new Vector3(0f, 2f, -3f), 0f, 0f, 40f);
            var subjects = new List<FramingSubject> { Person("Aoi", 0f, 0f) };

            var issues = ShotFramingRules.FindIssues(pose, subjects);

            Assert.That(issues, Has.Some.Contains("頭が切れている"));
        }

        [Test]
        public void FindIssues_ForegroundOfOverShoulder_IgnoresHeadCut()
        {
            var pose = new ShotPose(new Vector3(0f, 2f, -3f), 0f, 0f, 40f);
            var subjects = new List<FramingSubject> { Person("Aoi", 0f, 0f) };

            var issues = ShotFramingRules.FindIssues(pose, subjects, foreground: 0);

            Assert.That(issues, Is.Empty);
        }

        [Test]
        public void FindIssues_TwoPeopleInLine_ReportsOverlap()
        {
            var pose = new ShotPose(new Vector3(0f, 3f, -15f), 0f, 5f, 45f);
            var subjects = new List<FramingSubject>
            {
                Person("Aoi", 0f, 0f),
                Person("Sumire", 0.2f, 3f),
            };

            var issues = ShotFramingRules.FindIssues(pose, subjects);

            Assert.That(issues, Has.Some.Contains("重なっている"));
        }

        [Test]
        public void SolveWide_ThreePeople_FindsShotWithoutIssues()
        {
            var subjects = new List<FramingSubject>
            {
                Person("Aoi", 0f, 0f, yaw: 90f),
                Person("Sumire", 3.2f, 0.5f, 4f, 270f),
                Person("Gramophone", 1.6f, 3f, 4.8f, 180f),
            };

            var pose = ShotFramingRules.SolveWide(subjects, 0, NeverBlocked, AlwaysFree);

            Assert.That(pose, Is.Not.Null);
            Assert.That(pose.Value.Pitch, Is.InRange(20f, 30f));
            Assert.That(
                ShotFramingRules.FindIssues(pose.Value, subjects, -1, NeverBlocked),
                Is.Empty
            );
        }

        [Test]
        public void SolveOverShoulder_PutsForegroundLeftAndTargetAtSixTenths()
        {
            var subjects = new List<FramingSubject>
            {
                Person("Aoi", 0f, 0f, yaw: 0f),
                Person("Gramophone", 0.5f, 3.5f, 4.8f, 180f),
            };

            var pose = ShotFramingRules.SolveOverShoulder(subjects, 0, 1, NeverBlocked, AlwaysFree);

            Assert.That(pose, Is.Not.Null);
            var fg = ShotFramingRules.Viewport(pose.Value, subjects[0].At(0.75f));
            var target = ShotFramingRules.Rect(pose.Value, subjects[1]);
            Assert.That(fg.x, Is.InRange(0.12f, 0.28f));
            Assert.That(
                ShotFramingRules.Rect(pose.Value, subjects[0]).XMax,
                Is.LessThanOrEqualTo(ShotFramingRules.ForegroundMaxX)
            );
            Assert.That(target.XCenter, Is.EqualTo(0.6f).Within(0.03f));
            Assert.That(target.YMax, Is.LessThanOrEqualTo(ShotFramingRules.TopLimit));
        }

        [Test]
        public void SolveOverShoulder_CrouchingTarget_LooksDownAndKeepsTargetInFrame()
        {
            // かがんだ相手(2.8m)は、手前の肩の上から深く見下ろして映す。
            var subjects = new List<FramingSubject>
            {
                Person("Aoi", 0f, 0f, yaw: 0f),
                Person("Sumire", 0.8f, 3.2f, 2.8f, 180f),
            };

            var pose = ShotFramingRules.SolveOverShoulder(subjects, 0, 1, NeverBlocked, AlwaysFree);

            Assert.That(pose, Is.Not.Null);
            Assert.That(pose.Value.Pitch, Is.GreaterThan(12f));
            var target = ShotFramingRules.Rect(pose.Value, subjects[1]);
            Assert.That(target.YMax, Is.InRange(0.5f, ShotFramingRules.TopLimit));
            Assert.That(target.YMin, Is.GreaterThan(-0.25f));
        }

        [Test]
        public void SolveWide_WithSide_KeepsCameraOnThatSide()
        {
            var subjects = new List<FramingSubject>
            {
                Person("Aoi", 0f, 0f, yaw: 90f),
                Person("Sumire", 3.2f, 0f, 4f, 270f),
            };
            var from = subjects[0].Feet;
            var to = subjects[1].Feet;

            var pose = ShotFramingRules.SolveWide(
                subjects,
                0,
                NeverBlocked,
                AlwaysFree,
                from,
                to,
                -1
            );

            Assert.That(pose, Is.Not.Null);
            Assert.That(ShotFramingRules.SideOf(from, to, pose.Value.Position), Is.EqualTo(-1));
        }

        // 画面の真ん中を縦に覆う UI。
        private static ScreenCover CenterCover(string owner = null) =>
            new(new ScreenRect(0.4f, 0.6f, 0f, 1f, 0f), "立ち絵", owner);

        [Test]
        public void FindIssues_FaceUnderSomeoneElsesPortrait_ReportsHiddenFace()
        {
            var pose = new ShotPose(new Vector3(0f, 2f, -15f), 0f, 0f, 45f);
            var subjects = new List<FramingSubject> { Person("Aoi", 0f, 0f) };

            var issues = ShotFramingRules.FindIssues(
                pose,
                subjects,
                covers: new[] { CenterCover("Sumire") }
            );

            Assert.That(issues, Has.Some.Contains("顔が立ち絵に隠れる"));
        }

        [Test]
        public void FindIssues_FaceUnderOwnPortrait_IsAllowedExceptForTheMain()
        {
            var pose = new ShotPose(new Vector3(0f, 2f, -15f), 0f, 0f, 45f);
            var subjects = new List<FramingSubject> { Person("Aoi", 0f, 0f) };
            var covers = new[] { CenterCover("Aoi") };

            Assert.That(ShotFramingRules.FindIssues(pose, subjects, covers: covers), Is.Empty);
            Assert.That(
                ShotFramingRules.FindIssues(pose, subjects, covers: covers, main: 0),
                Has.Some.Contains("顔が立ち絵に隠れる")
            );
        }

        [Test]
        public void SolveOverShoulder_TargetSpotCovered_FindsNothing()
        {
            // 相手を置く x 0.6 が UI でふさがっていれば、案は無い。
            var subjects = new List<FramingSubject>
            {
                Person("Aoi", 0f, 0f, yaw: 0f),
                Person("Gramophone", 0.5f, 3.5f, 4.8f, 180f),
            };
            var covers = new[]
            {
                new ScreenCover(new ScreenRect(0.5f, 0.7f, 0f, 1f, 0f), "立ち絵"),
            };

            var pose = ShotFramingRules.SolveOverShoulder(
                subjects,
                0,
                1,
                NeverBlocked,
                AlwaysFree,
                covers: covers
            );

            Assert.That(pose, Is.Null);
        }

        [Test]
        public void SolveWide_WithPortraitsOnBothSides_KeepsEveryFaceClear()
        {
            var subjects = new List<FramingSubject>
            {
                Person("Aoi", 0f, 0f, yaw: 90f),
                Person("Sumire", 3.2f, 0.5f, 4f, 270f),
            };
            var covers = new[]
            {
                new ScreenCover(
                    new ScreenRect(-0.05f, 0.28f, -0.1f, 1f, 0f),
                    "左の立ち絵",
                    "Haribote"
                ),
                new ScreenCover(
                    new ScreenRect(0.72f, 1.05f, -0.1f, 1f, 0f),
                    "右の立ち絵",
                    "Haribote"
                ),
            };

            var pose = ShotFramingRules.SolveWide(
                subjects,
                0,
                NeverBlocked,
                AlwaysFree,
                covers: covers
            );

            Assert.That(pose, Is.Not.Null);
            Assert.That(
                ShotFramingRules.FindIssues(pose.Value, subjects, -1, NeverBlocked, covers, 0),
                Is.Empty
            );
        }

        [Test]
        public void SolveWide_EverythingBlocked_ReturnsNull()
        {
            var subjects = new List<FramingSubject> { Person("Aoi", 0f, 0f) };

            var pose = ShotFramingRules.SolveWide(subjects, 0, (_, _) => true, AlwaysFree);

            Assert.That(pose, Is.Null);
        }
    }
}
