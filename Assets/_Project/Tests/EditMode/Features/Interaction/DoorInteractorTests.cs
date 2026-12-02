using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 解錠イベントを持つ扉が、見終えるまで鍵がかかり、見終えると普通の扉になることの検証。
    /// </summary>
    public class DoorInteractorTests
    {
        private const string EventId = "door_event";

        private readonly TestResidents _residents = new();
        private GameObject _go;
        private DoorInteractor _interactor;
        private ProgressManager _progress;

        [SetUp]
        public void SetUp()
        {
            _progress = _residents.Add<ProgressManager>();
            _go = new GameObject("Door", typeof(BoxCollider));
            _interactor = _go.AddComponent<DoorInteractor>();
        }

        [TearDown]
        public void TearDown()
        {
            _residents.Clear();
            Object.DestroyImmediate(_go);
        }

        private void SetUnlockEvent() =>
            TestReflection.SetField(
                _interactor,
                "_unlockEvent",
                EventDefinition.Create(
                    EventId,
                    new[] { EventCondition.Progress(5) },
                    System.Array.Empty<EventStep>(),
                    6,
                    EventRepeat.Once,
                    advancesProgress: true,
                    activation: EventActivation.Interact
                )
            );

        [Test]
        public void IsLocked_NoUnlockEvent_IsFalse()
        {
            Assert.IsFalse(_interactor.IsLocked);
        }

        [Test]
        public void IsLocked_EventNotSeen_IsTrue()
        {
            SetUnlockEvent();

            Assert.IsTrue(_interactor.IsLocked);
        }

        [Test]
        public void IsLocked_EventSeen_IsFalse()
        {
            SetUnlockEvent();
            _progress.SetFlag(ProgressFlags.Seen(EventId), ProgressFlags.SeenValue);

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
