using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using CreativeAI.Gameplay;
using CreativeAI.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// セーブ確認ダイアログの「はい」でセーブして結果を見せ、「いいえ」ではセーブせずに閉じるかの検証。
    /// </summary>
    public class SaveDialogPanelTests
    {
        private string _saveDir;
        private string SavePath => Path.Combine(_saveDir, "save.json");
        private GameObject _root;
        private SaveDialogPanel _panel;
        private TMP_Text _resultText;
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

            // 本番と同じ Prefab を読み、EditMode では走らない Awake と OnEnable を通す
            _root = PrefabUtility.LoadPrefabContents(
                "Assets/_Project/UI/SaveDialog/Prefabs/SaveDialog.prefab"
            );
            _panel = _root.GetComponent<SaveDialogPanel>();
            _yes = TestReflection.GetField<Button>(_panel, "_yesButton");
            _no = TestReflection.GetField<Button>(_panel, "_noButton");
            _resultText = TestReflection.GetField<TMP_Text>(_panel, "_resultText");
            _root.SetActive(true);
            TestReflection.Invoke(_panel, "Awake");
            TestReflection.Invoke(_panel, "OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            _residents.Clear();
            PrefabUtility.UnloadPrefabContents(_root);
            TestPlayer.Destroy(_player);
            foreach (var path in Directory.GetFiles(_saveDir, "save.json*"))
                File.Delete(path);
        }

        // 「はい」のあとの流れ(セーブ中 → 結果 → 閉じる)を1段ずつ進める
        private IEnumerator Progress(bool saved) =>
            (IEnumerator)TestReflection.Invoke(_panel, "ShowProgress", saved);

        [Test]
        public void Yes_SavesAndShowsProgressInsteadOfPrompt()
        {
            _yes.onClick.Invoke();

            Assert.IsTrue(LoadService.HasSave());
            Assert.IsTrue(_root.activeSelf, "結果を見せるあいだは開いたまま");
            Assert.AreEqual("セーブ中", _resultText.text);
            Assert.IsTrue(_resultText.gameObject.activeInHierarchy);
            Assert.IsFalse(_yes.gameObject.activeInHierarchy, "二重に押せない");
            Assert.IsFalse(_no.gameObject.activeInHierarchy);
        }

        [Test]
        public void Progress_ShowsCompletionThenCloses()
        {
            var spinner = TestReflection.GetField<RectTransform>(_panel, "_spinner");
            var progress = Progress(saved: true);

            Assert.IsTrue(progress.MoveNext());
            Assert.IsTrue(spinner.gameObject.activeInHierarchy);

            Assert.IsTrue(progress.MoveNext());
            Assert.AreEqual("セーブ完了", _resultText.text);
            Assert.IsFalse(spinner.gameObject.activeInHierarchy);

            Assert.IsFalse(progress.MoveNext());
            Assert.IsFalse(_root.activeSelf);
        }

        [Test]
        public void Progress_WhenSaveFailed_ShowsFailure()
        {
            var progress = Progress(saved: false);
            progress.MoveNext();
            progress.MoveNext();

            Assert.AreEqual("セーブできませんでした", _resultText.text);
        }

        [Test]
        public void Yes_InBattleMode_DoesNotWriteSaveFile()
        {
            _residents.Session().GameMode.TryStartBattle();
            LogAssert.Expect(LogType.Warning, new Regex("戦闘モード中"));

            _yes.onClick.Invoke();

            Assert.IsFalse(LoadService.HasSave(), "戦闘中はセーブファイルを作らない");
        }

        [Test]
        public void No_ClosesDialogWithoutSaving()
        {
            _no.onClick.Invoke();

            Assert.IsFalse(LoadService.HasSave());
            Assert.IsFalse(_root.activeSelf);
        }

        [Test]
        public void Reopened_AfterResult_ShowsPromptAndSavesAgain()
        {
            _yes.onClick.Invoke();
            File.Delete(SavePath);

            _root.SetActive(false);
            _root.SetActive(true);
            TestReflection.Invoke(_panel, "OnEnable");
            Assert.IsTrue(_yes.gameObject.activeInHierarchy);
            Assert.IsFalse(_resultText.gameObject.activeInHierarchy);

            _yes.onClick.Invoke();
            Assert.IsTrue(LoadService.HasSave());
        }
    }
}
