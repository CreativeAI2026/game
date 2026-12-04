using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 解錠イベントを持つ扉が、進行度が進むまで鍵がかかり、鍵がかかっている間は状況に合う調べるイベントを選ぶことの検証。
    /// </summary>
    public class DoorInteractorTests
    {
        private readonly TestResidents _residents = new();
        private GameObject _go;
        private DoorInteractor _interactor;
        private ProgressManager _progress;
        private EventDefinition _unlockEvent;
        private EventDefinition _lockedEvent;

        [SetUp]
        public void SetUp()
        {
            _progress = _residents.Add<ProgressManager>();
            _go = new GameObject("Door", typeof(BoxCollider));
            _interactor = _go.AddComponent<DoorInteractor>();
            _unlockEvent = EventDefinition.Create(
                "unlock_event",
                new[] { EventCondition.Progress(5) },
                System.Array.Empty<EventStep>(),
                6,
                activation: EventActivation.Interact
            );
            _lockedEvent = EventDefinition.Create(
                "locked_event",
                new[] { EventCondition.ProgressRange(null, 4) },
                System.Array.Empty<EventStep>(),
                0,
                EventRepeat.Always,
                advancesProgress: false,
                activation: EventActivation.Interact
            );
        }

        [TearDown]
        public void TearDown()
        {
            _residents.Clear();
            Object.DestroyImmediate(_go);
            Object.DestroyImmediate(_unlockEvent);
            Object.DestroyImmediate(_lockedEvent);
        }

        private void SetEvents(bool withLockedEvent = true)
        {
            TestReflection.SetField(_interactor, "_unlockEvent", _unlockEvent);
            if (withLockedEvent)
                TestReflection.SetField(_interactor, "_lockedEvent", _lockedEvent);
        }

        [Test]
        public void IsLocked_NoUnlockEvent_IsFalse()
        {
            Assert.IsFalse(_interactor.IsLocked);
            Assert.IsNull(_interactor.ActiveEvent);
        }

        [Test]
        public void IsLocked_BeforeTheEventEnds_IsTrue()
        {
            SetEvents();
            _progress.AdvanceTo(5);

            Assert.IsTrue(_interactor.IsLocked);
        }

        [Test]
        public void IsLocked_AfterTheEventAdvancesProgress_IsFalse()
        {
            SetEvents();
            _progress.AdvanceTo(6);

            Assert.IsFalse(_interactor.IsLocked);
        }

        [Test]
        public void IsLocked_NoProgressManager_IsTrue()
        {
            SetEvents();
            _residents.Clear();

            Assert.IsTrue(_interactor.IsLocked);
        }

        [Test]
        public void ActiveEvent_AtTheUnlockProgress_IsTheUnlockEvent()
        {
            SetEvents();
            _progress.AdvanceTo(5);

            Assert.AreSame(_unlockEvent, _interactor.ActiveEvent);
        }

        [Test]
        public void ActiveEvent_BeforeTheUnlockProgress_IsTheLockedEvent()
        {
            SetEvents();
            _progress.AdvanceTo(3);

            Assert.AreSame(_lockedEvent, _interactor.ActiveEvent);
        }

        [Test]
        public void ActiveEvent_BeforeTheUnlockProgressWithoutLockedEvent_IsNull()
        {
            SetEvents(withLockedEvent: false);
            _progress.AdvanceTo(3);

            Assert.IsNull(_interactor.ActiveEvent);
        }

        [Test]
        public void ActiveEvent_AfterUnlocked_IsNull()
        {
            SetEvents();
            _progress.AdvanceTo(6);

            Assert.IsNull(_interactor.ActiveEvent);
        }
    }
}
