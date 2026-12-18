using System.IO;
using System.Text.RegularExpressions;
using CreativeAI.Gameplay;
using CreativeAI.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// セーブ確認ダイアログの「はい」でセーブして閉じ、「いいえ」ではセーブせずに閉じるかの検証。
    /// </summary>
    public class SaveDialogPanelTests
    {
        private string _saveDir;
        private string SavePath => Path.Combine(_saveDir, "save.json");
        private GameObject _root;
        private readonly TestResidents _residents = new();
        private Button _yes;
        private Button _no;
        private GameObject _player;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _saveDir = Path.Combine(
                Path.GetTempPath(),
                "CreativeAI-SaveTests-" + Path.GetRandomFileName()
            );
            Directory.CreateDirectory(_saveDir);
            SaveFile.OverrideDirectoryForTests(_saveDir);
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            SaveFile.OverrideDirectoryForTests(null);
            Directory.Delete(_saveDir, true);
        }

        [SetUp]
        public void SetUp()
        {
            foreach (var path in Directory.GetFiles(_saveDir, "save.json*"))
                File.Delete(path);

            // セーブはプレイ中でプレイヤーが居ないと止まるので、プレイを始めて位置を取れるプレイヤーを置いておく。
            _residents.Session();
            _player = TestPlayer.Create("Player");

            _root = new GameObject("SaveDialog");
            _yes = new GameObject("Yes").AddComponent<Button>();
            _yes.transform.SetParent(_root.transform);
            _no = new GameObject("No").AddComponent<Button>();
            _no.transform.SetParent(_root.transform);

            var controller = _root.AddComponent<SaveDialogPanel>();
            TestReflection.SetField(controller, "_yesButton", _yes);
            TestReflection.SetField(controller, "_noButton", _no);
            // EditMode では Awake が走らないので、ボタンの配線を手動で行う。
            TestReflection.Invoke(controller, "Awake");
        }

        [TearDown]
        public void TearDown()
        {
            _residents.Clear();
            Object.DestroyImmediate(_root);
            TestPlayer.Destroy(_player);
            foreach (var path in Directory.GetFiles(_saveDir, "save.json*"))
                File.Delete(path);
        }

        [Test]
        public void Yes_SavesAndClosesDialog()
        {
            _yes.onClick.Invoke();

            Assert.IsTrue(LoadService.HasSave());
            Assert.IsFalse(_root.activeSelf);
        }

        [Test]
        public void No_ClosesDialogWithoutSaving()
        {
            _no.onClick.Invoke();

            Assert.IsFalse(LoadService.HasSave());
            Assert.IsFalse(_root.activeSelf);
        }

        [Test]
        public void Yes_InBattleMode_DoesNotWriteSaveFile_ButStillClosesDialog()
        {
            var gmm = _residents.Session().GameMode;
            gmm.TryStartBattle();
            LogAssert.Expect(LogType.Warning, new Regex("戦闘モード中"));

            _yes.onClick.Invoke();

            Assert.IsFalse(LoadService.HasSave(), "戦闘中はセーブファイルを作らない");
            Assert.IsFalse(_root.activeSelf);
        }

        [Test]
        public void Yes_WithMessageText_ShowsSavedAndHidesButtonsWhileOpen()
        {
            var message = AttachMessageText();

            _yes.onClick.Invoke();

            Assert.AreEqual("セーブしました", message.text);
            Assert.IsTrue(LoadService.HasSave());
            Assert.IsTrue(_root.activeSelf, "結果を見せるあいだは開いたまま");
            Assert.IsFalse(_yes.gameObject.activeSelf);
            Assert.IsFalse(_no.gameObject.activeSelf);
        }

        [Test]
        public void Yes_WithMessageText_WhenBlocked_ShowsFailure()
        {
            var message = AttachMessageText();
            _residents.Session().GameMode.TryStartBattle();
            LogAssert.Expect(LogType.Warning, new Regex("戦闘モード中"));

            _yes.onClick.Invoke();

            Assert.AreEqual("セーブできませんでした", message.text);
            Assert.IsFalse(LoadService.HasSave());
        }

        [Test]
        public void Reopened_AfterResult_RestoresPromptAndButtons()
        {
            var message = AttachMessageText();
            _yes.onClick.Invoke();

            _root.SetActive(false);
            _root.SetActive(true);
            // EditMode では OnEnable が走らないので、開き直しの処理を手動で呼ぶ。
            TestReflection.Invoke(_root.GetComponent<SaveDialogPanel>(), "OnEnable");

            Assert.AreEqual("セーブしますか?", message.text);
            Assert.IsTrue(_yes.gameObject.activeSelf);
            Assert.IsTrue(_no.gameObject.activeSelf);
        }

        // 確認の文言を持つメッセージ欄を付け、Awake で控えるはずの文言も入れておく
        private TMP_Text AttachMessageText()
        {
            var message = new GameObject("Message").AddComponent<TextMeshProUGUI>();
            message.transform.SetParent(_root.transform);
            message.text = "セーブしますか?";
            var panel = _root.GetComponent<SaveDialogPanel>();
            TestReflection.SetField(panel, "_messageText", message);
            TestReflection.SetField(panel, "_promptText", message.text);
            return message;
        }

        [Test]
        public void Reopened_SavesAgainOnEachYes()
        {
            _yes.onClick.Invoke();
            File.Delete(SavePath);

            _root.SetActive(true);
            _yes.onClick.Invoke();

            Assert.IsTrue(LoadService.HasSave());
        }
    }
}
