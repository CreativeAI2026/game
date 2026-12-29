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
        private GameObject _eventsGo;
        private DoorEvents _events;
        private ProgressManager _progress;
        private EventDefinition _unlockEvent;
        private EventDefinition _lockedEvent;
        private EventDefinition _blockEvent;

        [SetUp]
        public void SetUp()
        {
            _progress = _residents.Session().Progress;
            _go = new GameObject("Door", typeof(BoxCollider));
            _interactor = _go.AddComponent<DoorInteractor>();
            // 扉のイベントはイベントシーン側の DoorEvents に置き、扉のパスで結び付ける
            _eventsGo = new GameObject("DoorEvents");
            _eventsGo.SetActive(false);
            _events = _eventsGo.AddComponent<DoorEvents>();
            TestReflection.SetField(_events, "_door", _interactor.Path);
            _eventsGo.SetActive(true);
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
            Object.DestroyImmediate(_eventsGo);
            Object.DestroyImmediate(_go);
            Object.DestroyImmediate(_unlockEvent);
            Object.DestroyImmediate(_lockedEvent);
            if (_blockEvent != null)
                Object.DestroyImmediate(_blockEvent);
        }

        private void SetEvents(bool withLockedEvent = true)
        {
            TestReflection.SetField(_events, "_unlockEvent", _unlockEvent);
            if (withLockedEvent)
                TestReflection.SetField(_events, "_lockedEvent", _lockedEvent);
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
            // 進行度が足りていても、プレイの状態が無ければ鍵がかかったままにする
            _progress.AdvanceTo(6);
            Assert.IsFalse(_interactor.IsLocked, "前提: プレイ中なら開いている");
            SessionState.End();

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

        // 進行度5で、まだ合成していない間だけ成立するブロックイベントを扉に付ける。
        private void SetBlockEvent()
        {
            _blockEvent = EventDefinition.Create(
                "block_event",
                new[]
                {
                    EventCondition.Progress(5),
                    EventCondition.Flag("crafted", "1", not: true),
                },
                System.Array.Empty<EventStep>(),
                0,
                EventRepeat.Always,
                advancesProgress: false,
                activation: EventActivation.Interact
            );
            TestReflection.SetField(_events, "_blockEvent", _blockEvent);
        }

        [Test]
        public void ActiveEvent_BlockConditionsMet_IsTheBlockEvent()
        {
            SetBlockEvent();
            _progress.AdvanceTo(5);

            Assert.IsFalse(_interactor.IsLocked);
            Assert.AreSame(_blockEvent, _interactor.ActiveEvent);
        }

        [Test]
        public void ActiveEvent_AfterCrafting_IsNull()
        {
            SetBlockEvent();
            _progress.AdvanceTo(5);
            _progress.SetFlag("crafted", "1");

            Assert.IsNull(_interactor.ActiveEvent);
        }

        [Test]
        public void ActiveEvent_BlockEventBeforeItsProgress_IsNull()
        {
            SetBlockEvent();
            _progress.AdvanceTo(4);

            Assert.IsNull(_interactor.ActiveEvent);
        }

        [Test]
        public void ActiveEvent_LockedDoor_PrefersTheUnlockEventOverTheBlockEvent()
        {
            SetBlockEvent();
            SetEvents();
            _progress.AdvanceTo(5);

            Assert.AreSame(_unlockEvent, _interactor.ActiveEvent);
        }
    }
}
