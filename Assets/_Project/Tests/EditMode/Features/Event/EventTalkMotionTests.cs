using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 話している間の動き(頭・腕の身振り、骨の無い人物の体の揺れ)の付け方の検証。
    /// </summary>
    public sealed class EventTalkMotionTests
    {
        private GameObject _root;
        private Transform _head;
        private Transform _forearm;
        private Transform _hand;
        private Transform _body;
        private EventTalkMotion _motion;

        [SetUp]
        public void SetUp()
        {
            // +Z を向いて立つ人。右の前腕は真下へ垂れ、その先に手がある。
            _root = new GameObject("person");
            _head = new GameObject("head").transform;
            _head.SetParent(_root.transform, false);
            _head.localPosition = new Vector3(0f, 1.7f, 0f);
            _forearm = new GameObject("forearm").transform;
            _forearm.SetParent(_root.transform, false);
            _forearm.localPosition = new Vector3(0.3f, 1.1f, 0f);
            _hand = new GameObject("hand").transform;
            _hand.SetParent(_forearm, false);
            _hand.localPosition = new Vector3(0f, -0.3f, 0f);
            _body = new GameObject("body").transform;
            _body.SetParent(_root.transform, false);
            _body.localPosition = new Vector3(0f, 1f, 0f);

            _motion = _root.AddComponent<EventTalkMotion>();
            TestReflection.SetField(_motion, "_head", _head);
            TestReflection.SetField(_motion, "_rightForearm", _forearm);
            TestReflection.SetField(_motion, "_body", _body);
            TestReflection.Invoke(_motion, "Awake");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        [Test]
        public void ApplyPose_NoWeight_LeavesThePoseAlone()
        {
            var hand = _hand.position;
            var head = _head.rotation;

            _motion.ApplyPose(0f, 1f);

            Assert.AreEqual(hand, _hand.position);
            Assert.AreEqual(head, _head.rotation);
            Assert.AreEqual(new Vector3(0f, 1f, 0f), _body.localPosition);
        }

        [Test]
        public void ApplyPose_AtTheGesturePeak_RaisesTheHandInFront()
        {
            var before = _hand.position;

            _motion.ApplyPose(1f, EventTalkMotion.GesturePeakSeconds);

            Assert.Greater(_hand.position.z, before.z + 0.05f, "手が体の前へ出る");
            Assert.Greater(_hand.position.y, before.y, "手が上がる");
        }

        [Test]
        public void ApplyPose_MovesTheHead()
        {
            var before = _head.rotation;

            _motion.ApplyPose(1f, 0.1f);

            Assert.Greater(Quaternion.Angle(before, _head.rotation), 0.5f);
        }

        [Test]
        public void ApplyPose_Repeated_DoesNotPileUpOnTheBody()
        {
            // 体は Animator が毎フレーム戻さないので、元の姿勢から付け直す(足し続けるとずれていく)。
            _motion.ApplyPose(1f, 0.3f);
            var once = (_body.localPosition, _body.localRotation);

            _motion.ApplyPose(1f, 0.3f);

            Assert.AreEqual(once.localPosition, _body.localPosition);
            Assert.AreEqual(once.localRotation, _body.localRotation);
        }

        [Test]
        public void ApplyPose_BackToNoWeight_ReturnsTheBody()
        {
            _motion.ApplyPose(1f, 0.3f);

            _motion.ApplyPose(0f, 0.3f);

            Assert.AreEqual(new Vector3(0f, 1f, 0f), _body.localPosition);
            Assert.AreEqual(Quaternion.identity, _body.localRotation);
        }
    }
}
