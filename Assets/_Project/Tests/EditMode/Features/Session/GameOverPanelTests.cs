using CreativeAI.Gameplay;
using CreativeAI.Session;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// ゲームオーバー画面の、ゆっくり見えてくる動きと、最初の選択・「続ける」「終わる」が失敗したときの扱いの検証。
    /// </summary>
    public sealed class GameOverPanelTests
    {
        private GameObject _root;
        private GameOverPanel _panel;
        private Button _continue;
        private Button _quit;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("GameOver", typeof(Canvas));
            _continue = NewButton("Continue");
            _quit = NewButton("Quit");
            _panel = _root.AddComponent<GameOverPanel>();
            TestReflection.SetField(_panel, "_continueButton", _continue);
            TestReflection.SetField(_panel, "_quitButton", _quit);
            // EditMode では Awake が自動で走らないので、自分で呼ぶ。
            TestReflection.Invoke(_panel, "Awake");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        private Button NewButton(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_root.transform, false);
            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            return button;
        }

        [Test]
        public void FadeAlpha_GrowsFromInvisibleToVisible()
        {
            Assert.AreEqual(0f, GameOverPanel.FadeAlpha(0f, 2f));
            Assert.AreEqual(0.5f, GameOverPanel.FadeAlpha(1f, 2f));
            Assert.AreEqual(1f, GameOverPanel.FadeAlpha(2f, 2f));
        }

        [Test]
        public void FadeAlpha_PastTheEnd_StaysAtOne()
        {
            Assert.AreEqual(1f, GameOverPanel.FadeAlpha(10f, 2f));
        }

        [Test]
        public void FadeAlpha_NoDuration_IsVisibleFromTheStart()
        {
            Assert.AreEqual(1f, GameOverPanel.FadeAlpha(0f, 0f));
        }

        [Test]
        public void Awake_StartsInvisibleWhenFadingIn()
        {
            Assert.AreEqual(0f, _root.GetComponent<CanvasGroup>().alpha);
        }

        [Test]
        public void Awake_SelectsContinueFirst()
        {
            Assert.Greater(_continue.transform.localScale.x, _quit.transform.localScale.x);
        }

        [Test]
        public void Continue_WithoutSceneLoader_KeepsTheButtonsPressable()
        {
            // 読み込めなかったときに画面が固まらないよう、押せる状態のままにする。
            LogAssert.ignoreFailingMessages = true;
            try
            {
                _continue.onClick.Invoke();
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }

            Assert.IsTrue(_continue.interactable);
            Assert.IsTrue(_quit.interactable);
        }

        [Test]
        public void Quit_WithoutSceneLoader_KeepsTheButtonsPressable()
        {
            // タイトルへ戻れなかったのに押せなくすると、画面が固まる。
            LogAssert.ignoreFailingMessages = true;
            try
            {
                _quit.onClick.Invoke();
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }

            Assert.IsTrue(_continue.interactable);
            Assert.IsTrue(_quit.interactable);
        }
    }
}
