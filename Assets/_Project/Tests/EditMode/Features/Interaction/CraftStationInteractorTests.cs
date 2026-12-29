using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 合成装置の「合成する」が、範囲内で移動中のときだけ出て、押すと合成画面が開くことの検証。
    /// あわせて、チュートリアルのあと未合成の間だけピンで案内することも見る。
    /// </summary>
    public class CraftStationInteractorTests
    {
        private readonly TestResidents _residents = new();
        private GameObject _go;
        private CraftStationInteractor _interactor;
        private GameObject _craftPanel;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("CraftStation", typeof(BoxCollider));
            _interactor = _go.AddComponent<CraftStationInteractor>();

            // 合成画面だけを持つ UIRoot を立てる
            var ui = _residents.Add<UIRoot>();
            _craftPanel = new GameObject("CraftPanel");
            _craftPanel.transform.SetParent(ui.transform);
            TestReflection.SetField(ui, "_craftUI", _craftPanel);
            TestReflection.Invoke(ui, "Awake"); // パネル登録 + 全閉じ
        }

        [TearDown]
        public void TearDown()
        {
            InteractPromptService.ResetState();
            foreach (var pin in Object.FindObjectsByType<MapPin>())
                Object.DestroyImmediate(pin.gameObject);
            _residents.Clear();
            Object.DestroyImmediate(_go);
        }

        private void PlayerEnters() => TestPlayer.Enter(_interactor);

        [Test]
        public void CanInteract_PlayerTeleportedAway_IsFalse()
        {
            var player = TestPlayer.Create();
            try
            {
                TestPlayer.Enter(_interactor, player);
                Physics.SyncTransforms();
                Assert.IsTrue(_interactor.CanInteract(), "前提: 範囲の中に居る");

                // 瞬間移動では OnTriggerExit が届かない
                SpawnPoint.PlaceAt(player, new Vector3(50f, 0f, 0f), Quaternion.identity);
                Physics.SyncTransforms();

                Assert.IsFalse(_interactor.CanInteract());
            }
            finally
            {
                TestPlayer.Destroy(player);
            }
        }

        private EventDefinition NewGuideEvent()
        {
            var ev = EventDefinition.Create(
                "tutorial",
                null,
                System.Array.Empty<EventStep>(),
                0,
                EventRepeat.Once,
                advancesProgress: false,
                activation: EventActivation.Interact
            );
            TestReflection.SetField(_interactor, "_guideAfterEvent", ev);
            return ev;
        }

        [Test]
        public void Guide_NotSet_ShowsNoPin()
        {
            _residents.Session();

            _interactor.RefreshPin();

            Assert.IsFalse(_interactor.PinVisible);
        }

        [Test]
        public void Guide_EventNotSeenYet_ShowsNoPin()
        {
            _residents.Session();
            NewGuideEvent();

            _interactor.RefreshPin();

            Assert.IsFalse(_interactor.PinVisible);
        }

        [Test]
        public void Guide_AfterTheEvent_ShowsPinUntilCrafted()
        {
            var progress = _residents.Session().Progress;
            var ev = NewGuideEvent();
            progress.SetFlag(ProgressFlags.Seen(ev.Id), ProgressFlags.SeenValue);

            _interactor.RefreshPin();
            Assert.IsTrue(_interactor.PinVisible, "見終えたあと、まだ合成していない間はピンを出す");

            progress.SetFlag(ProgressFlags.Crafted, "1");
            _interactor.RefreshPin();
            Assert.IsFalse(_interactor.PinVisible, "合成したらピンを消す");
        }

        [Test]
        public void Guide_PromptHighlightTracksEventAndCraftedFlags()
        {
            var progress = _residents.Session().Progress;
            var ev = NewGuideEvent();
            PlayerEnters();
            var update = typeof(ProximityInteractor).GetMethod(
                "Update",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            );

            update.Invoke(_interactor, null);
            Assert.IsFalse(InteractPromptService.Highlighted);

            progress.SetFlag(ev.SeenKey, ProgressFlags.SeenValue);
            update.Invoke(_interactor, null);
            Assert.IsTrue(InteractPromptService.Highlighted);

            progress.SetFlag(ProgressFlags.Crafted, "1");
            update.Invoke(_interactor, null);
            Assert.IsFalse(InteractPromptService.Highlighted);
            Object.DestroyImmediate(ev);
        }

        [Test]
        public void Guide_RefreshPin_DoesNotAllocateAfterWarmup()
        {
            _residents.Session();
            var ev = NewGuideEvent();
            for (int i = 0; i < 100; i++)
                _interactor.RefreshPin();

            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                _interactor.RefreshPin();
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.AreEqual(0, allocated);
            Object.DestroyImmediate(ev);
        }

        [Test]
        public void TryInteract_PlayerOutside_DoesNothing()
        {
            Assert.IsFalse(_interactor.TryInteract());
            Assert.IsFalse(_craftPanel.activeSelf);
        }

        [Test]
        public void TryInteract_PlayerInside_OpensCraftUiAndShowsPrompt()
        {
            PlayerEnters();

            Assert.IsTrue(_interactor.TryInteract());

            Assert.IsTrue(_craftPanel.activeSelf, "合成画面が開く");
            // キー表示はプレイヤーの入力設定から付く(このテストにはプレイヤーがいないので文言だけ)
            Assert.AreEqual("合成する", InteractPromptService.Label);
        }

        [Test]
        public void TryInteract_DuringEvent_DoesNothing()
        {
            PlayerEnters();
            _residents.Session().GameMode.TryStartDialogue();

            Assert.IsFalse(_interactor.TryInteract(), "会話イベント中は開けない");
            Assert.IsFalse(_craftPanel.activeSelf);
        }
    }
}
