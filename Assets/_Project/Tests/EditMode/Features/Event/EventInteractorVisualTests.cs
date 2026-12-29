using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 調べるイベントの見た目(拾えるもののキラキラなど)を、発火できる間だけ出すことの検証。
    /// </summary>
    public sealed class EventInteractorVisualTests
    {
        private readonly TestResidents _residents = new();
        private SessionState _session;
        private GameObject _go;
        private GameObject _visual;
        private EventInteractor _interactor;
        private EventDefinition _event;

        [SetUp]
        public void SetUp()
        {
            _session = _residents.Session();
            // 進行度 4 で1回だけ拾えるイベント
            _event = EventDefinition.Create(
                "pick",
                new[] { EventCondition.Progress(4) },
                System.Array.Empty<EventStep>(),
                0,
                EventRepeat.Once,
                advancesProgress: false,
                activation: EventActivation.Interact
            );
            _go = new GameObject("Pickup", typeof(BoxCollider));
            _visual = new GameObject("Sparkle");
            _visual.transform.SetParent(_go.transform);
            _interactor = _go.AddComponent<EventInteractor>();
            TestReflection.SetField(_interactor, "_event", _event);
            TestReflection.SetField(_interactor, "_shownWhileAvailable", _visual);
        }

        [TearDown]
        public void TearDown()
        {
            TestReflection.Invoke(_interactor, "OnDisable");
            _residents.Clear();
            Object.DestroyImmediate(_go);
            Object.DestroyImmediate(_event);
            foreach (var pin in Object.FindObjectsByType<MapPin>())
                Object.DestroyImmediate(pin.gameObject);
        }

        [Test]
        public void Visual_HiddenUntilTheEventCanFire()
        {
            TestReflection.Invoke(_interactor, "LateUpdate");
            Assert.IsFalse(_visual.activeSelf, "まだ拾えないのに見えている");

            _session.Progress.AdvanceTo(4);
            TestReflection.Invoke(_interactor, "LateUpdate");

            Assert.IsTrue(_visual.activeSelf);
        }

        [Test]
        public void Visual_HiddenAfterItWasPickedUp()
        {
            _session.Progress.AdvanceTo(4);
            _session.Progress.SetFlag(ProgressFlags.Seen("pick"), ProgressFlags.SeenValue);

            TestReflection.Invoke(_interactor, "LateUpdate");

            Assert.IsFalse(_visual.activeSelf, "拾ったあとも見えている");
        }

        [Test]
        public void Visual_HiddenAsSoonAsTheEventHandsItOver()
        {
            // 会話の途中で手に入れたら、イベントの終わりを待たずにキラキラを消す。
            var give = EventDefinition.Create(
                "pick_give",
                new[] { EventCondition.Progress(4) },
                new[] { EventStep.GiveItem("apple") },
                0,
                EventRepeat.Once,
                advancesProgress: false,
                activation: EventActivation.Interact
            );
            TestReflection.SetField(_interactor, "_event", give);
            _session.Progress.AdvanceTo(4);
            TestReflection.Invoke(_interactor, "LateUpdate");
            Assert.IsTrue(_visual.activeSelf);

            var play = TestReflection.GetField<EventPlayer>(_interactor, "_player").Play(give);
            play.MoveNext(); // 手に入れる演出で止まる
            TestReflection.Invoke(_interactor, "LateUpdate");

            Assert.IsFalse(_visual.activeSelf, "手に入れたのにまだ見えている");
            while (play.MoveNext()) { }
            Object.DestroyImmediate(give);
        }
    }
}
