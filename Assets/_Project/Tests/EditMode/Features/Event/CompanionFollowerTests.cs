using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Utils;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 同行する人物が追う目標の位置と向き(プレイヤーの斜め後ろの上、水平のみ向く)の検証。
    /// </summary>
    public class CompanionFollowerTests
    {
        private static readonly Vector3 Offset = new(0.9f, 2.8f, -1.8f);

        [Test]
        public void TargetPose_FacingForward_IsBehindRightAndAbove()
        {
            CompanionFollower.TargetPose(
                new Vector3(10f, 0f, 20f),
                Quaternion.identity,
                Offset,
                out var position,
                out _
            );

            Assert.That(
                position,
                Is.EqualTo(new Vector3(10.9f, 2.8f, 18.2f)).Using(Vector3EqualityComparer.Instance)
            );
        }

        [Test]
        public void TargetPose_TurnedAround_FollowsThePlayersFacing()
        {
            CompanionFollower.TargetPose(
                Vector3.zero,
                Quaternion.Euler(0f, 180f, 0f),
                Offset,
                out var position,
                out var rotation
            );

            Assert.That(position.x, Is.EqualTo(-0.9f).Within(0.001f));
            Assert.That(
                position.z,
                Is.EqualTo(1.8f).Within(0.001f),
                "プレイヤーが後ろを向けば、目標も反対側になる"
            );
            Assert.That(rotation.eulerAngles.y, Is.EqualTo(180f).Within(0.01f));
        }

        [Test]
        public void TargetPose_IgnoresThePlayersTilt()
        {
            CompanionFollower.TargetPose(
                Vector3.zero,
                Quaternion.Euler(30f, 90f, 10f),
                Offset,
                out var position,
                out var rotation
            );

            Assert.That(position.y, Is.EqualTo(2.8f).Within(0.001f), "高さは傾きに左右されない");
            Assert.That(rotation.eulerAngles.x, Is.EqualTo(0f).Within(0.01f));
            Assert.That(rotation.eulerAngles.z, Is.EqualTo(0f).Within(0.01f));
        }
    }
}
