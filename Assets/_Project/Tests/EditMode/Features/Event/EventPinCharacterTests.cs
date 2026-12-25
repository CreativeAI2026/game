using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 人に話しかけるイベントのマップピンが、人物の頭上に出て付いてくることの検証。
    /// </summary>
    public sealed class EventPinCharacterTests
    {
        private readonly TestResidents _residents = new();
        private GameObject _characterGo;
        private GameObject _model;
        private EventCharacterPresence _presence;
        private GameObject _interactorGo;
        private EventInteractor _interactor;
        private EventDefinition _event;

        [SetUp]
        public void SetUp()
        {
            _residents.Session();

            // 高さ 2 の箱を、足元が親の原点に来るように置く(頭の高さは 2)
            _characterGo = new GameObject("Character");
            _model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _model.transform.SetParent(_characterGo.transform);
            _model.transform.localScale = new Vector3(1f, 2f, 1f);
            _model.transform.localPosition = new Vector3(0f, 1f, 0f);
            _presence = _characterGo.AddComponent<EventCharacterPresence>();
            TestReflection.SetField(_presence, "_model", _model);
            _model.SetActive(true);

            // 条件なし(いつでも発火できる)の、話しかけるイベント
            _event = EventDefinition.Create(
                "talk",
                null,
                System.Array.Empty<EventStep>(),
                0,
                EventRepeat.Progress,
                advancesProgress: true,
                activation: EventActivation.Interact
            );
            _interactorGo = new GameObject("Talk", typeof(BoxCollider));
        }

        [TearDown]
        public void TearDown()
        {
            if (_interactor != null)
                TestReflection.Invoke(_interactor, "OnDisable");
            TestReflection.Invoke(_presence, "OnDestroy");
            _residents.Clear();
            Object.DestroyImmediate(_interactorGo);
            Object.DestroyImmediate(_characterGo);
            Object.DestroyImmediate(_event);
            foreach (var pin in Object.FindObjectsByType<MapPin>())
                Object.DestroyImmediate(pin.gameObject);
        }

        private void AddInteractor()
        {
            _interactor = _interactorGo.AddComponent<EventInteractor>();
            TestReflection.SetField(_interactor, "_event", _event);
            TestReflection.SetField(_interactor, "_pinCharacter", _presence);
        }

        [Test]
        public void HeadPosition_IsTheTopOfTheModel_AndFollowsTheCharacter()
        {
            Assert.IsTrue(_presence.TryGetHeadPosition(out var head));
            Assert.That(head.y, Is.EqualTo(2f).Within(0.01f));

            _characterGo.transform.position = new Vector3(4f, 1f, -3f);
            Assert.IsTrue(_presence.TryGetHeadPosition(out head));
            Assert.That(head.x, Is.EqualTo(4f).Within(0.01f));
            Assert.That(head.y, Is.EqualTo(3f).Within(0.01f));
            Assert.That(head.z, Is.EqualTo(-3f).Within(0.01f));
        }

        [Test]
        public void HeadPosition_NotAvailableWhileTheModelIsHidden()
        {
            _model.SetActive(false);

            Assert.IsFalse(_presence.TryGetHeadPosition(out _));
        }

        [Test]
        public void Interactor_ShowsPinAboveTheCharacter_NotAtItsOwnCollider()
        {
            _interactorGo.transform.position = new Vector3(50f, 0f, 50f);
            AddInteractor();

            _interactor.RefreshPin();

            Assert.IsTrue(_interactor.PinVisible);
            var pin = Object.FindAnyObjectByType<MapPin>();
            TestReflection.Invoke(pin, "Update"); // 人物の頭上へ寄せる
            Assert.That(pin.Anchor.y, Is.EqualTo(2f).Within(0.01f));
            Assert.That(pin.Anchor.x, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void Pin_HidesWhileTheCharacterIsHidden()
        {
            AddInteractor();
            _interactor.RefreshPin();
            var pin = Object.FindAnyObjectByType<MapPin>();

            _model.SetActive(false);
            TestReflection.Invoke(pin, "Update");

            Assert.IsFalse(pin.Shown);
        }

        [Test]
        public void Interactor_WithoutACharacter_ShowsPinAtItsOwnCollider()
        {
            _interactorGo.transform.position = new Vector3(3f, 2f, 5f);
            AddInteractor();
            TestReflection.SetField(_interactor, "_pinCharacter", null);
            Physics.SyncTransforms();

            _interactor.RefreshPin();

            var pin = Object.FindAnyObjectByType<MapPin>();
            Assert.That(pin.transform.position, Is.EqualTo(new Vector3(3f, 2f, 5f)));
        }

        [Test]
        public void Interactor_PinOff_NeverShows()
        {
            AddInteractor();
            TestReflection.SetField(_interactor, "_showPin", false);

            _interactor.RefreshPin();

            Assert.IsFalse(_interactor.PinVisible);
        }

        [Test]
        public void Interactor_EventThatDoesNotAdvanceProgress_DoesNotShowPin()
        {
            Object.DestroyImmediate(_event);
            _event = EventDefinition.Create(
                "chat",
                null,
                System.Array.Empty<EventStep>(),
                0,
                EventRepeat.Always,
                advancesProgress: false,
                activation: EventActivation.Interact
            );
            AddInteractor();

            _interactor.RefreshPin();

            Assert.IsFalse(_interactor.PinVisible, "進行度を進めない雑談にはピンを出さない");
        }

        [Test]
        public void Interactor_OnceEventThatKeepsProgress_ShowsPin()
        {
            Object.DestroyImmediate(_event);
            _event = EventDefinition.Create(
                "tutorial",
                null,
                System.Array.Empty<EventStep>(),
                0,
                EventRepeat.Once,
                advancesProgress: false,
                activation: EventActivation.Interact
            );
            AddInteractor();

            _interactor.RefreshPin();

            Assert.IsTrue(
                _interactor.PinVisible,
                "進行度を進めなくても、1回だけの話は先へ進めるのでピンを出す"
            );
        }

        [Test]
        public void Interactor_OnceEvent_PinAndPromptDisappearAfterSeen()
        {
            Object.DestroyImmediate(_event);
            _event = EventDefinition.Create(
                "once",
                null,
                System.Array.Empty<EventStep>(),
                0,
                EventRepeat.Once,
                advancesProgress: false,
                activation: EventActivation.Interact
            );
            AddInteractor();
            TestReflection.SetField(_interactor, "_playerInside", true);
            _interactor.RefreshPin();
            TestReflection.Invoke(_interactor, "Update");
            Assert.IsTrue(_interactor.PinVisible);
            Assert.IsTrue(InteractPromptService.Highlighted);

            SessionState.Current.Progress.SetFlag(_event.SeenKey, ProgressFlags.SeenValue);
            _interactor.RefreshPin();
            TestReflection.Invoke(_interactor, "Update");
            Assert.IsFalse(_interactor.PinVisible);
            Assert.IsFalse(InteractPromptService.Highlighted);
        }

        [Test]
        public void Interactor_OnceEvent_RefreshPinDoesNotAllocateAfterWarmup()
        {
            Object.DestroyImmediate(_event);
            _event = EventDefinition.Create(
                "once",
                null,
                System.Array.Empty<EventStep>(),
                0,
                EventRepeat.Once,
                advancesProgress: false,
                activation: EventActivation.Interact
            );
            AddInteractor();
            for (int i = 0; i < 100; i++)
                _interactor.RefreshPin();

            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                _interactor.RefreshPin();
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.AreEqual(0, allocated);
        }

        [Test]
        public void Interactor_ConditionsNotMet_DoesNotShowPin()
        {
            Object.DestroyImmediate(_event);
            _event = EventDefinition.Create(
                "later",
                new[] { EventCondition.Progress(5) },
                System.Array.Empty<EventStep>(),
                6,
                activation: EventActivation.Interact
            );
            AddInteractor();

            _interactor.RefreshPin();

            Assert.IsFalse(_interactor.PinVisible);
        }
    }
}
