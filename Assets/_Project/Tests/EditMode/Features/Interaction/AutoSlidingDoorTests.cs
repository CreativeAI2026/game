using System.Linq;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 玄関の自動ドアが、近づくと左右に開いて離れると閉まることの検証。
    /// </summary>
    public class AutoSlidingDoorTests
    {
        private GameObject _root;
        private AutoSlidingDoor _door;
        private Transform _left;
        private Transform _right;
        private Transform _frame;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("genkan");
            _left = Part("Door_Front_B_Glass", -0.5f);
            _right = Part("Door_Front_A_Glass", 0.5f);
            _frame = Part("DoorHeader_Front", 0f);
            _door = _root.AddComponent<AutoSlidingDoor>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        private Transform Part(string name, float x)
        {
            var part = new GameObject(name).transform;
            part.SetParent(_root.transform, false);
            part.localPosition = new Vector3(x, 0f, 0f);
            return part;
        }

        [Test]
        public void Tick_PlayerNear_SlidesLeavesApart()
        {
            _door.Tick(new Vector3(0f, 0f, 3f), 10f);

            Assert.That(_left.localPosition.x, Is.EqualTo(-1.54f).Within(0.001f));
            Assert.That(_right.localPosition.x, Is.EqualTo(1.54f).Within(0.001f));
            Assert.That(_frame.localPosition.x, Is.Zero);
        }

        [Test]
        public void Tick_PlayerLeaves_Closes()
        {
            _door.Tick(new Vector3(0f, 0f, 3f), 10f);

            _door.Tick(new Vector3(0f, 0f, 30f), 10f);

            Assert.That(_left.localPosition.x, Is.EqualTo(-0.5f).Within(0.001f));
            Assert.That(_right.localPosition.x, Is.EqualTo(0.5f).Within(0.001f));
        }

        [Test]
        public void Tick_PlayerOnAnotherFloor_StaysClosed()
        {
            _door.Tick(new Vector3(0f, 16f, 0f), 10f);

            Assert.That(_left.localPosition.x, Is.EqualTo(-0.5f).Within(0.001f));
        }

        [TestCase("1F")]
        [TestCase("3F")]
        public void Genkan_InTheScene_Opens(string floor)
        {
            // 部品の付け忘れやスクリプトの参照切れ(Missing)は、エラーが出ないまま扉が開かないだけになる。
            var path = $"Assets/_Project/Scenes/Field/Field_Area01_Props_{floor}.unity";
            var scene = SceneManager.GetSceneByPath(path);
            var openedByTest = !scene.isLoaded;
            if (openedByTest)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var door = scene
                    .GetRootGameObjects()
                    .Select(root => root.GetComponentInChildren<AutoSlidingDoor>(true))
                    .FirstOrDefault(found => found != null);
                Assert.That(door, Is.Not.Null, $"{floor} の玄関に AutoSlidingDoor がありません。");

                var leaf = door.transform.Find("Door_Front_A_Glass");
                var closed = leaf.position;
                var front = door.transform.Find("DoorSensor_Front").position;

                door.Tick(front, 10f);
                var moved = Vector3.Distance(closed, leaf.position);
                door.Tick(front + Vector3.forward * 100f, 10f);

                Assert.That(moved, Is.GreaterThan(2f), "扉板が開きません。");
            }
            finally
            {
                if (openedByTest)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
