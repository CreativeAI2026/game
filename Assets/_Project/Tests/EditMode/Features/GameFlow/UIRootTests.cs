using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// UIRoot で、操作で開く UI(キャラ / インベ / セーブ / 調合)が1つずつしか開かないことの検証。
    /// 開くのは常に1つで、別のを開くと前のが閉じる。
    /// どれかが開いている間はメニュー中(<see cref="GameModeManager.IsMenuOpen"/>)になる(プレイヤーの操作を止めるため)。
    /// </summary>
    public class UIRootTests
    {
        private readonly TestResidents _residents = new();
        private GameModeManager _gmm;
        private GameObject _rootGo;
        private UIRoot _uiRoot;
        private GameObject _character;
        private GameObject _inventory;
        private GameObject _save;
        private GameObject _craft;

        [SetUp]
        public void SetUp()
        {
            _gmm = _residents.Session().GameMode;
            _rootGo = new GameObject("UIRoot");
            _uiRoot = _rootGo.AddComponent<UIRoot>();

            _character = new GameObject("CharacterUI");
            _inventory = new GameObject("InventoryUI");
            _save = new GameObject("SaveUI");
            _craft = new GameObject("CraftUI");

            TestReflection.SetField(_uiRoot, "_characterUI", _character);
            TestReflection.SetField(_uiRoot, "_inventoryUI", _inventory);
            TestReflection.SetField(_uiRoot, "_saveUI", _save);
            TestReflection.SetField(_uiRoot, "_craftUI", _craft);

            // EditMode では Awake が走らないので、パネル登録を明示的に行う。
            TestReflection.Invoke(_uiRoot, "Awake");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_craft);
            Object.DestroyImmediate(_save);
            Object.DestroyImmediate(_inventory);
            Object.DestroyImmediate(_character);
            Object.DestroyImmediate(_rootGo);
            _residents.Clear();
        }

        [Test]
        public void Awake_ClosesEverything()
        {
            Assert.IsFalse(_character.activeSelf);
            Assert.IsFalse(_inventory.activeSelf);
            Assert.IsFalse(_save.activeSelf);
            Assert.IsFalse(_craft.activeSelf);
            Assert.IsFalse(_uiRoot.IsAnyPanelOpen);
        }

        [Test]
        public void Open_ShowsOnlyTheRequestedPanel()
        {
            _uiRoot.Open(UIRoot.UIId.Inventory);

            Assert.IsTrue(_inventory.activeSelf);
            Assert.IsFalse(_character.activeSelf);
            Assert.IsFalse(_save.activeSelf);
            Assert.IsFalse(_craft.activeSelf);
            Assert.IsTrue(_uiRoot.IsAnyPanelOpen);
        }

        [Test]
        public void Open_Another_ClosesThePrevious()
        {
            _uiRoot.Open(UIRoot.UIId.Inventory);
            _uiRoot.Open(UIRoot.UIId.Save);

            Assert.IsFalse(_inventory.activeSelf, "排他: 前のパネルは閉じる");
            Assert.IsTrue(_save.activeSelf);
        }

        [Test]
        public void CloseAll_ClosesEveryPanel()
        {
            _uiRoot.Open(UIRoot.UIId.Character);

            _uiRoot.CloseAll();

            Assert.IsFalse(_uiRoot.IsAnyPanelOpen);
        }

        [Test]
        public void Toggle_OpensThenClosesTheSamePanel()
        {
            _uiRoot.Toggle(UIRoot.UIId.Character);
            Assert.IsTrue(_character.activeSelf);

            _uiRoot.Toggle(UIRoot.UIId.Character);
            Assert.IsFalse(_character.activeSelf, "同じものを押したら閉じる");
        }

        [Test]
        public void Toggle_SwitchesWhenAnotherPanelIsOpen()
        {
            _uiRoot.Open(UIRoot.UIId.Character);

            _uiRoot.Toggle(UIRoot.UIId.Inventory);

            Assert.IsFalse(_character.activeSelf);
            Assert.IsTrue(_inventory.activeSelf);
        }

        [Test]
        public void Toggle_AfterPanelClosedItself_ReopensIt()
        {
            // パネル側の戻るボタンで閉じた状態(activeSelf=false)からでも整合する。
            _uiRoot.Open(UIRoot.UIId.Save);
            _save.SetActive(false);

            _uiRoot.Toggle(UIRoot.UIId.Save);

            Assert.IsTrue(_save.activeSelf);
        }

        // 合成装置の範囲内で「合成する」を押す
        private static void PressCraftStation()
        {
            var go = new GameObject("CraftStation", typeof(BoxCollider));
            try
            {
                var station = go.AddComponent<CraftStationInteractor>();
                TestPlayer.Enter(station);
                Assert.IsTrue(station.TryInteract());
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CraftUiRequest_OpensCraftPanel()
        {
            TestReflection.Invoke(_uiRoot, "OnEnable");
            try
            {
                PressCraftStation();

                Assert.IsTrue(_craft.activeSelf);
                Assert.IsTrue(_gmm.IsMenuOpen);
            }
            finally
            {
                TestReflection.Invoke(_uiRoot, "OnDisable");
            }
        }

        [Test]
        public void CraftUiRequest_WithoutCraftPanel_DoesNothing()
        {
            var noCraftGo = new GameObject("UIRootWithoutCraft");
            try
            {
                var uiRoot = noCraftGo.AddComponent<UIRoot>(); // 調合パネル未割当のルーター
                TestReflection.SetStaticProperty<UIRoot>("Instance", null); // 2つ目として捨てられないように
                TestReflection.SetField(uiRoot, "_inventoryUI", _inventory);
                TestReflection.Invoke(uiRoot, "Awake");
                TestReflection.Invoke(uiRoot, "OnEnable");

                PressCraftStation();

                Assert.IsFalse(uiRoot.IsAnyPanelOpen);
                Assert.IsFalse(_gmm.IsMenuOpen);
                TestReflection.Invoke(uiRoot, "OnDisable");
            }
            finally
            {
                Object.DestroyImmediate(noCraftGo);
            }
        }

        [Test]
        public void Open_OpensMenu()
        {
            _uiRoot.Open(UIRoot.UIId.Character);

            Assert.IsTrue(_gmm.IsMenuOpen);
        }

        [Test]
        public void CloseAll_ClosesMenu()
        {
            _uiRoot.Open(UIRoot.UIId.Character);

            _uiRoot.CloseAll();

            Assert.IsFalse(_gmm.IsMenuOpen);
        }

        [Test]
        public void Toggle_Closing_ClosesMenu()
        {
            _uiRoot.Toggle(UIRoot.UIId.Inventory);
            _uiRoot.Toggle(UIRoot.UIId.Inventory);

            Assert.IsFalse(_gmm.IsMenuOpen);
        }

        [Test]
        public void SwitchingPanels_StaysInMenu()
        {
            var changes = new System.Collections.Generic.List<bool>();
            _gmm.Changed += () => changes.Add(_gmm.IsMenuOpen);

            _uiRoot.Open(UIRoot.UIId.Character);
            _uiRoot.Open(UIRoot.UIId.Inventory); // 開いたまま切り替えてもモードは変わらない
            _uiRoot.CloseAll();

            CollectionAssert.AreEqual(new[] { true, false }, changes);
        }

        [Test]
        public void ClosingPanel_DuringBattle_KeepsBattleMode()
        {
            _uiRoot.Open(UIRoot.UIId.Inventory);
            _gmm.TryStartBattle(); // 戦闘が始まった(アイコンバーがパネルを閉じる)

            _uiRoot.CloseAll();

            Assert.AreEqual(GameMode.Battle, _gmm.Mode, "閉じても戦闘を Field に戻さない");
        }

        [Test]
        public void PanelClosedItself_IsPickedUpByActivityRelay()
        {
            // 戻るボタンはルータを通らずに SetActive(false) で閉じる。
            _uiRoot.Open(UIRoot.UIId.Save);
            _save.SetActive(false);

            // EditMode では OnDisable が自動で走らないので、パネルに付いた通知役を明示的に呼ぶ。
            TestReflection.Invoke(_save.GetComponent<UIPanelActivityRelay>(), "OnDisable");

            Assert.IsFalse(_gmm.IsMenuOpen);
        }

        [Test]
        public void UnassignedPanel_IsIgnored()
        {
            // 調合UI 未割当(_craftUI = null)でも例外にならない。
            var go = new GameObject("Router2");
            try
            {
                var uiRoot = go.AddComponent<UIRoot>();
                TestReflection.SetStaticProperty<UIRoot>("Instance", null); // 2つ目として捨てられないように
                TestReflection.SetField(uiRoot, "_characterUI", _character);
                TestReflection.Invoke(uiRoot, "Awake");

                Assert.DoesNotThrow(() => uiRoot.Open(UIRoot.UIId.Craft));
                Assert.IsFalse(uiRoot.IsAnyPanelOpen);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void OpenPanel_HidesHud_ButSaveKeepsIt()
        {
            var hud = _rootGo.AddComponent<CanvasGroup>();
            TestReflection.SetField(_uiRoot, "_hudGroups", new[] { hud });

            _uiRoot.Open(UIRoot.UIId.Save);
            Assert.AreEqual(1f, hud.alpha);

            _uiRoot.Open(UIRoot.UIId.Craft);
            Assert.AreEqual(0f, hud.alpha);
            Assert.IsFalse(hud.blocksRaycasts);

            _uiRoot.CloseAll();
            Assert.AreEqual(1f, hud.alpha);
            Assert.IsTrue(hud.blocksRaycasts);
        }

        [Test]
        public void Open_DuringDialogue_DoesNotOpen()
        {
            _gmm.TryStartDialogue();

            _uiRoot.Open(UIRoot.UIId.Character);

            Assert.IsFalse(_uiRoot.IsAnyPanelOpen, "会話中はメニューを開けない");
            Assert.IsFalse(_gmm.IsMenuOpen);
        }
    }
}
