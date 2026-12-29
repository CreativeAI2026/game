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

            _motion.ApplyPose(0f, 1f, 0f);

            Assert.AreEqual(hand, _hand.position);
            Assert.AreEqual(head, _head.rotation);
            Assert.AreEqual(new Vector3(0f, 1f, 0f), _body.localPosition);
        }

        // 0〜6 秒を細かく刻んで、手がいちばん前へ出たときの前後・上下のずれを測る。
        private (float forward, float up) MostRaisedHand(float seed)
        {
            var rest = _hand.position;
            var best = (forward: 0f, up: 0f);
            for (var t = 0f; t < 6f; t += 0.05f)
            {
                _forearm.localRotation = Quaternion.identity;
                _motion.ApplyPose(1f, t, seed);
                var d = _hand.position - rest;
                if (d.z > best.forward)
                    best = (d.z, d.y);
            }
            _forearm.localRotation = Quaternion.identity;
            return best;
        }

        [Test]
        public void ApplyPose_WhileTalking_RaisesTheHandInFrontAtSomePoint()
        {
            var (forward, up) = MostRaisedHand(0f);

            Assert.Greater(forward, 0.05f, "手が体の前へ出る");
            Assert.Greater(up, 0f, "手が上がる");
        }

        [Test]
        public void ApplyPose_DifferentLines_GestureDifferently()
        {
            // 台詞ごとに身振りの出方を変える(同じ調子の繰り返しに見えないように)。
            var a = new System.Collections.Generic.List<Vector3>();
            var b = new System.Collections.Generic.List<Vector3>();
            for (var t = 0.5f; t < 4f; t += 0.5f)
            {
                _forearm.localRotation = Quaternion.identity;
                _motion.ApplyPose(1f, t, 0f);
                a.Add(_hand.position);
                _forearm.localRotation = Quaternion.identity;
                _motion.ApplyPose(1f, t, 37.3f);
                b.Add(_hand.position);
            }

            CollectionAssert.AreNotEqual(a, b);
        }

        [Test]
        public void ApplyPose_DoesNotRepeatEveryFewSeconds()
        {
            var same = 0;
            for (var t = 0.2f; t < 2f; t += 0.2f)
            {
                _forearm.localRotation = Quaternion.identity;
                _motion.ApplyPose(1f, t, 0f);
                var first = _hand.position;
                _forearm.localRotation = Quaternion.identity;
                _motion.ApplyPose(1f, t + 2f, 0f);
                if (Vector3.Distance(first, _hand.position) < 0.01f)
                    same++;
            }

            Assert.Less(same, 5, "2 秒ずらすと同じ姿勢が並ぶ");
        }

        [Test]
        public void ApplyPose_ArmsHeld_KeepsTheHandStillButMovesTheHead()
        {
            // 剣を構えている間は、構えた手がぶれないよう腕を動かさない。頭は動かす。
            var hand = _hand.position;
            var head = _head.rotation;

            for (var t = 0f; t < 6f; t += 0.05f)
            {
                _motion.ApplyPose(1f, t, 0f, moveArms: false);
                Assert.AreEqual(hand, _hand.position, $"{t:F2} 秒で手が動いた");
            }

            Assert.Greater(Quaternion.Angle(head, _head.rotation), 0.5f);
        }

        [Test]
        public void ApplyPose_BodyHeld_KeepsTheBodyStill()
        {
            // 体を揺らさない台詞(喜んでいない台詞)では、体は元の姿勢のまま。
            _motion.ApplyPose(1f, 0.3f, 0f, moveBody: false);

            Assert.AreEqual(new Vector3(0f, 1f, 0f), _body.localPosition);
            Assert.AreEqual(Quaternion.identity, _body.localRotation);
        }

        [Test]
        public void MovesBodyFor_ListedPortraits_OnlyThoseLines()
        {
            TestReflection.SetField(_motion, "_bodyPortraits", new[] { "haribote_happy" });

            Assert.IsTrue(_motion.MovesBodyFor("haribote_happy"));
            Assert.IsFalse(_motion.MovesBodyFor("haribote_normal"));
        }

        [Test]
        public void MovesBodyFor_NoList_EveryLine()
        {
            Assert.IsTrue(_motion.MovesBodyFor("aoi_normal"));
        }

        [Test]
        public void LateUpdate_AnimatorNotUpdatingBones_LeavesTheBonesAlone()
        {
            // 映っていない・止まっている Animator は骨を書き直さないので、上乗せすると回転が積み重なる。
            var animator = _root.AddComponent<Animator>();
            animator.enabled = false;
            var mesh = new GameObject("mesh", typeof(MeshRenderer));
            mesh.transform.SetParent(_root.transform, false);
            TestReflection.SetField(_motion, "_animator", animator);
            TestReflection.SetField(_motion, "_portraitPrefix", "aoi_");
            TestReflection.Invoke(_motion, "Awake");
            EventSpeech.Begin("aoi_normal", "とても長い台詞をしゃべっているところ", Time.time - 1f);
            var head = _head.rotation;

            TestReflection.Invoke(_motion, "LateUpdate");

            Assert.AreEqual(head, _head.rotation);
            EventSpeech.ResetState();
        }

        [Test]
        public void ApplyPose_MovesTheHead()
        {
            var before = _head.rotation;

            _motion.ApplyPose(1f, 0.1f, 0f);

            Assert.Greater(Quaternion.Angle(before, _head.rotation), 0.5f);
        }

        [Test]
        public void ApplyPose_Repeated_DoesNotPileUpOnTheBody()
        {
            // 体は Animator が毎フレーム戻さないので、元の姿勢から付け直す(足し続けるとずれていく)。
            _motion.ApplyPose(1f, 0.3f, 0f);
            var once = (_body.localPosition, _body.localRotation);

            _motion.ApplyPose(1f, 0.3f, 0f);

            Assert.AreEqual(once.localPosition, _body.localPosition);
            Assert.AreEqual(once.localRotation, _body.localRotation);
        }

        [Test]
        public void ApplyPose_BackToNoWeight_ReturnsTheBody()
        {
            _motion.ApplyPose(1f, 0.3f, 0f);

            _motion.ApplyPose(0f, 0.3f, 0f);

            Assert.AreEqual(new Vector3(0f, 1f, 0f), _body.localPosition);
            Assert.AreEqual(Quaternion.identity, _body.localRotation);
        }

        [Test]
        public void GesturesNow_NoList_Always()
        {
            Assert.IsTrue(_motion.GesturesNow());
        }

        [Test]
        public void GesturesNow_Alone_IsFalse()
        {
            // 一人で話している(独り言)ときは、手振りをしない。
            TestReflection.SetField(_motion, "_gestureWith", new[] { "NobodyHere" });

            Assert.IsFalse(_motion.GesturesNow());
        }
    }
}
