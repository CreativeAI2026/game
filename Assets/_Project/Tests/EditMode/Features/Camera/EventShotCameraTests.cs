using System.Collections;
using System.Text.RegularExpressions;
using CreativeAI.Gameplay;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.TestTools;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// イベントで固定する演出カメラ(目印の位置へ移して優先度を上げる・イベントが終わったら戻す)の検証。
    /// </summary>
    public sealed class EventShotCameraTests
    {
        private readonly TestResidents _residents = new();
        private ProgressManager _progress;
        private GameObject _cameraGo;
        private GameObject _markerGo;
        private CinemachineCamera _camera;
        private EventShotCamera _shot;
        private EventShotPoint _marker;
        private EventDefinition _event;

        [SetUp]
        public void SetUp()
        {
            _progress = _residents.Session().Progress;
            _event = EventDefinition.Create(
                "shot_event",
                null,
                new[] { EventStep.Battle("arena") },
                nextProgress: 1
            );

            _cameraGo = new GameObject("EventShotCamera", typeof(CinemachineCamera));
            _camera = _cameraGo.GetComponent<CinemachineCamera>();
            _shot = _cameraGo.AddComponent<EventShotCamera>();
            TestReflection.Invoke(_shot, "Awake");

            _markerGo = new GameObject("Marker");
            _marker = _markerGo.AddComponent<EventShotPoint>();
            TestReflection.SetField(_marker, "_id", "shot1");
            TestReflection.SetField(_marker, "_fieldOfView", 33f);
            _markerGo.transform.SetPositionAndRotation(
                new Vector3(1f, 2f, 3f),
                Quaternion.Euler(0f, 90f, 0f)
            );
            TestReflection.Invoke(_marker, "Awake");
        }

        [TearDown]
        public void TearDown()
        {
            TestReflection.Invoke(_marker, "OnDestroy");
            TestReflection.Invoke(_shot, "OnDestroy");
            _residents.Clear();
            Object.DestroyImmediate(_markerGo);
            Object.DestroyImmediate(_cameraGo);
            Object.DestroyImmediate(_event);
        }

        // 何かのイベントを再生中にする(command はイベントの再生中にだけ実行される)。
        private EventPlayer StartEvent()
        {
            var player = new EventPlayer(_progress, battle: new EndlessEventBattle());
            player.Play(_event).MoveNext();
            return player;
        }

        [Test]
        public void FixCommand_MovesTheCameraToTheMarkerAndRaisesItsPriority()
        {
            StartEvent();

            EventWorldCommands.Run(EventShotCamera.FixCommand, "shot1", _progress);

            Assert.AreEqual(new Vector3(1f, 2f, 3f), _cameraGo.transform.position);
            Assert.AreEqual(90f, _cameraGo.transform.eulerAngles.y, 0.01f);
            Assert.AreEqual(33f, _camera.Lens.FieldOfView, 0.01f);
            Assert.Greater(_camera.Priority.Value, 0);
        }

        [Test]
        public void FixCommand_HidesTheListedObjectOnlyWhileTheShotIsFixed()
        {
            var prop = new GameObject("shot_hide_prop");
            try
            {
                TestReflection.SetField(_marker, "_hideObjectNames", new[] { "shot_hide_prop" });
                StartEvent();

                EventWorldCommands.Run(EventShotCamera.FixCommand, "shot1", _progress);
                Assert.IsFalse(prop.activeSelf, "映している間は隠す");

                EventWorldCommands.Run(EventShotCamera.ReleaseCommand, "", _progress);
                Assert.IsTrue(prop.activeSelf, "戻したら元に戻す");
            }
            finally
            {
                Object.DestroyImmediate(prop);
            }
        }

        [Test]
        public void TheHiddenObjectComesBackWhenTheEventStopsWithoutReleasing()
        {
            var prop = new GameObject("shot_hide_prop");
            try
            {
                TestReflection.SetField(_marker, "_hideObjectNames", new[] { "shot_hide_prop" });
                var player = StartEvent();
                EventWorldCommands.Run(EventShotCamera.FixCommand, "shot1", _progress);

                player.Abort();
                TestReflection.Invoke(_shot, "Update");

                Assert.IsTrue(prop.activeSelf, "release なしで終わっても、隠したままにしない");
            }
            finally
            {
                Object.DestroyImmediate(prop);
            }
        }

        [Test]
        public void FixCommand_HideObjectNotFound_WarnsAndStillFixesTheShot()
        {
            TestReflection.SetField(_marker, "_hideObjectNames", new[] { "no_such_prop_object" });
            StartEvent();
            LogAssert.Expect(
                LogType.Warning,
                new Regex("隠すオブジェクト no_such_prop_object が見つかりません")
            );

            EventWorldCommands.Run(EventShotCamera.FixCommand, "shot1", _progress);

            Assert.Greater(_camera.Priority.Value, 0);
        }

        [Test]
        public void ReleaseCommand_ReturnsThePriority()
        {
            StartEvent();
            EventWorldCommands.Run(EventShotCamera.FixCommand, "shot1", _progress);

            EventWorldCommands.Run(EventShotCamera.ReleaseCommand, "", _progress);

            Assert.AreEqual(0, _camera.Priority.Value);
        }

        [Test]
        public void TheShotIsReleasedWhenTheEventStopsWithoutReleasing()
        {
            var player = StartEvent();
            EventWorldCommands.Run(EventShotCamera.FixCommand, "shot1", _progress);

            player.Abort();
            TestReflection.Invoke(_shot, "Update");

            Assert.AreEqual(
                0,
                _camera.Priority.Value,
                "イベントが release なしで終わっても、固定したままにしない"
            );
        }

        [Test]
        public void ParseFixArg_SplitsTheIdAndTheMoveSeconds()
        {
            Assert.AreEqual(("shot1", 1.5f), EventShotCamera.ParseFixArg("shot1:1.5"));
            Assert.AreEqual(("shot1", 0f), EventShotCamera.ParseFixArg("shot1"));
            Assert.AreEqual(("shot1", 0f), EventShotCamera.ParseFixArg("shot1:-2"));
            Assert.AreEqual(("shot1:x", 0f), EventShotCamera.ParseFixArg("shot1:x"));
        }

        [Test]
        public void FixCommand_WithSeconds_MovesSlowlyToTheMarker()
        {
            StartEvent();

            EventWorldCommands.Run(EventShotCamera.FixCommand, "shot1:1", _progress);
            var start = _cameraGo.transform.position; // いま映している絵(画面のカメラかこのカメラ)から動き始める
            var target = new Vector3(1f, 2f, 3f);
            Assume.That(Vector3.Distance(start, target), Is.GreaterThan(0.1f));

            TestReflection.Invoke(_shot, "AdvanceMove", 0.5f);
            Assert.That(
                Vector3.Distance(_cameraGo.transform.position, (start + target) / 2f),
                Is.LessThan(0.01f),
                "半分の時間で半分まで来ている"
            );

            TestReflection.Invoke(_shot, "AdvanceMove", 0.6f);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), _cameraGo.transform.position);
            Assert.AreEqual(33f, _camera.Lens.FieldOfView, 0.01f);
        }

        [Test]
        public void FixCommand_CutDuringASlowMove_StopsTheMoveAndStaysOnTheNewShot()
        {
            var otherGo = new GameObject("Marker2");
            try
            {
                var other = otherGo.AddComponent<EventShotPoint>();
                TestReflection.SetField(other, "_id", "shot2");
                otherGo.transform.position = new Vector3(-5f, 0f, 0f);
                TestReflection.Invoke(other, "Awake");
                StartEvent();
                EventWorldCommands.Run(EventShotCamera.FixCommand, "shot1:2", _progress);
                TestReflection.Invoke(_shot, "AdvanceMove", 0.5f);

                EventWorldCommands.Run(EventShotCamera.FixCommand, "shot2", _progress);
                TestReflection.Invoke(_shot, "AdvanceMove", 0.5f);

                Assert.AreEqual(new Vector3(-5f, 0f, 0f), _cameraGo.transform.position);
                TestReflection.Invoke(other, "OnDestroy");
            }
            finally
            {
                Object.DestroyImmediate(otherGo);
            }
        }

        [Test]
        public void FixCommand_WithUnknownMarker_WarnsAndKeepsTheCamera()
        {
            StartEvent();

            LogAssert.Expect(LogType.Warning, new Regex("nowhere"));
            EventWorldCommands.Run(EventShotCamera.FixCommand, "nowhere", _progress);

            Assert.AreEqual(0, _camera.Priority.Value);
        }
    }
}
