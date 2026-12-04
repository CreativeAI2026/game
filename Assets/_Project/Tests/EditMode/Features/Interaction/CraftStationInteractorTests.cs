using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 合成装置の「合成する」が、範囲内で移動中のときだけ出て、押すと合成画面が開くことの検証。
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

            // 合成画面だけを持つ UIManager を立てる
            var ui = _residents.Add<UIManager>();
            _craftPanel = new GameObject("CraftPanel");
            _craftPanel.transform.SetParent(ui.transform);
            TestReflection.SetField(ui, "_craftUI", _craftPanel);
            TestReflection.Invoke(ui, "Awake"); // パネル登録 + 全閉じ
        }

        [TearDown]
        public void TearDown()
        {
            InteractPromptService.ResetState();
            _residents.Clear();
            Object.DestroyImmediate(_go);
        }

        private void PlayerEnters() => TestReflection.SetField(_interactor, "_playerInside", true);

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
