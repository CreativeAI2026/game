using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 解錠イベントを持つ扉が、イベントで進行度が進むまで鍵がかかり、進むと普通の扉になることの検証。
    /// </summary>
    public class DoorInteractorTests
    {
        private readonly TestResidents _residents = new();
        private GameObject _go;
        private DoorInteractor _interactor;
        private ProgressManager _progress;
        private EventDefinition _unlockEvent;

        [SetUp]
        public void SetUp()
        {
            _progress = _residents.Add<ProgressManager>();
            _go = new GameObject("Door", typeof(BoxCollider));
            _interactor = _go.AddComponent<DoorInteractor>();
            _unlockEvent = EventDefinition.Create(
                "door_event",
                new[] { EventCondition.Progress(5) },
                System.Array.Empty<EventStep>(),
                6,
                activation: EventActivation.Interact
            );
        }

        [TearDown]
        public void TearDown()
        {
            _residents.Clear();
            Object.DestroyImmediate(_go);
            Object.DestroyImmediate(_unlockEvent);
        }

        private void SetUnlockEvent() =>
            TestReflection.SetField(_interactor, "_unlockEvent", _unlockEvent);

        [Test]
        public void IsLocked_NoUnlockEvent_IsFalse()
        {
            Assert.IsFalse(_interactor.IsLocked);
        }

        [Test]
        public void IsLocked_BeforeTheEventEnds_IsTrue()
        {
            SetUnlockEvent();
            _progress.AdvanceTo(5);

            Assert.IsTrue(_interactor.IsLocked);
        }

        [Test]
        public void IsLocked_AfterTheEventAdvancesProgress_IsFalse()
        {
            SetUnlockEvent();
            _progress.AdvanceTo(6);

            Assert.IsFalse(_interactor.IsLocked);
        }

        [Test]
        public void IsLocked_NoProgressManager_IsTrue()
        {
            SetUnlockEvent();
            _residents.Clear();

            Assert.IsTrue(_interactor.IsLocked);
        }
    }
}
