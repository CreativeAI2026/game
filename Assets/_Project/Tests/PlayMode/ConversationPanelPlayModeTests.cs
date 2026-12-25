using System.Collections;
using System.Collections.Generic;
using CreativeAI.Gameplay;
using CreativeAI.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CreativeAI.Tests.PlayMode
{
    /// <summary>
    /// 会話UIの選択肢の検証(提示 → 選択 → 後片付け)。
    /// 選び終わったあとの後片付けが Destroy を使うので、EditMode ではなくここで回す。
    /// </summary>
    public class ConversationPanelPlayModeTests
    {
        private GameObject _viewGo;
        private ConversationPanel _view;
        private DialogueChoiceView _choices;
        private RectTransform _choiceContainer;

        [SetUp]
        public void SetUp()
        {
            _viewGo = new GameObject(
                "ConversationView",
                typeof(RectTransform),
                typeof(CanvasGroup)
            );
            _viewGo.SetActive(false);

            var nameGo = new GameObject("Name", typeof(RectTransform));
            nameGo.transform.SetParent(_viewGo.transform);
            var nameText = nameGo.AddComponent<TextMeshProUGUI>();

            var bodyGo = new GameObject("Body", typeof(RectTransform));
            bodyGo.transform.SetParent(_viewGo.transform);
            var bodyText = bodyGo.AddComponent<TextMeshProUGUI>();

            var containerGo = new GameObject("Choices", typeof(RectTransform));
            containerGo.transform.SetParent(_viewGo.transform);
            _choiceContainer = containerGo.GetComponent<RectTransform>();

            var templateGo = new GameObject("ChoiceButton", typeof(RectTransform));
            templateGo.transform.SetParent(containerGo.transform);
            templateGo.AddComponent<Image>();
            var template = templateGo.AddComponent<Button>();
            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(templateGo.transform);
            labelGo.AddComponent<TextMeshProUGUI>();
            templateGo.SetActive(false);

            _choices = _viewGo.AddComponent<DialogueChoiceView>();
            TestReflection.SetField(_choices, "_buttonTemplate", template);
            TestReflection.SetField(_choices, "_container", _choiceContainer);

            var chrome = _viewGo.AddComponent<ConversationChrome>();
            TestReflection.SetField(chrome, "_root", _viewGo.GetComponent<CanvasGroup>());
            TestReflection.SetField(chrome, "_window", _viewGo.GetComponent<RectTransform>());
            var textPlayer = _viewGo.AddComponent<DialogueTextPlayer>();
            TestReflection.SetField(textPlayer, "_charInterval", 0f);

            _view = _viewGo.AddComponent<ConversationPanel>();
            TestReflection.SetField(
                _view,
                "_portraits",
                _viewGo.AddComponent<DialoguePortraitView>()
            );
            TestReflection.SetField(_view, "_choices", _choices);
            TestReflection.SetField(_view, "_rewards", _viewGo.AddComponent<DialogueRewardView>());
            TestReflection.SetField(_view, "_chrome", chrome);
            TestReflection.SetField(_view, "_textPlayer", textPlayer);
            TestReflection.SetField(_view, "_nameText", nameText);
            TestReflection.SetField(_view, "_bodyText", bodyText);
            ConversationTestControls.Attach(_view);
            _viewGo.SetActive(true);
            _viewGo.GetComponent<CanvasGroup>().alpha = 1f;
        }

        [UnityTearDown]
        public IEnumerator TearDownRoutine()
        {
            Object.Destroy(_viewGo);
            // Destroy が効くまで待つ。残っていると次のテストで会話UIが2つ並ぶ。
            yield return null;
        }

        private List<GameObject> Spawned =>
            TestReflection.GetField<List<GameObject>>(_choices, "_spawned");

        private void AdvanceUntilChoicesSpawned(NestedCoroutineDriver routine)
        {
            for (int i = 0; i < 10 && Spawned.Count == 0; i++)
                Assert.IsTrue(routine.MoveNext(), "選択肢が生成される前にコルーチンが終了した");
        }

        private sealed class NestedCoroutineDriver
        {
            private readonly Stack<IEnumerator> _stack = new();

            public NestedCoroutineDriver(IEnumerator routine) => _stack.Push(routine);

            public bool MoveNext()
            {
                while (_stack.Count > 0)
                {
                    var current = _stack.Peek();
                    if (!current.MoveNext())
                    {
                        _stack.Pop();
                        continue;
                    }

                    if (current.Current is IEnumerator nested)
                    {
                        _stack.Push(nested);
                        continue;
                    }

                    return true;
                }

                return false;
            }
        }

        private static List<ChoiceOption> TwoOptions() =>
            new()
            {
                new ChoiceOption("一緒に行く", "together"),
                new ChoiceOption("ひとりで行く", "alone"),
            };

        [UnityTest]
        public IEnumerator ShowLine_SkipButtonFinishesFirstTimeLineDuringTyping()
        {
            var textPlayer = _viewGo.GetComponent<DialogueTextPlayer>();
            TestReflection.SetField(textPlayer, "_charInterval", 1f);
            var skip = TestReflection.GetField<ConversationControlButton>(_view, "_skipControl");
            var body = TestReflection.GetField<TMP_Text>(_view, "_bodyText");
            bool finished = false;
            _view.StartCoroutine(ShowFirstLine());

            yield return PlayModeWait.Until(
                () => _view.State == ConversationPanel.ConversationState.Typing,
                "初めての行の文字送りが始まる"
            );
            var button = skip.GetComponent<Button>();
            Assert.IsTrue(button.IsInteractable());
            Assert.IsFalse(finished);
            button.OnPointerClick(new PointerEventData(EventSystem.current));

            yield return PlayModeWait.Until(() => finished, "SKIP で文字送りと送り待ちが終わる");
            Assert.AreEqual(body.textInfo.characterCount, body.maxVisibleCharacters);

            IEnumerator ShowFirstLine()
            {
                yield return _view.ShowLine(null, null, "This dialogue line has never been shown.");
                finished = true;
            }
        }

        [UnityTest]
        public IEnumerator ShowWeaponGet_SkipButtonAdvancesFirstTimeMessage()
        {
            var skip = TestReflection.GetField<ConversationControlButton>(_view, "_skipControl");
            var button = skip.GetComponent<Button>();
            bool finished = false;
            _view.StartCoroutine(ShowFirstReward());

            yield return PlayModeWait.Until(
                () => _view.State == ConversationPanel.ConversationState.WaitingForAdvance,
                "初めての入手メッセージが送り待ちになる"
            );
            Assert.IsTrue(button.IsInteractable());
            button.OnPointerClick(new PointerEventData(EventSystem.current));

            yield return PlayModeWait.Until(() => finished, "SKIP で入手メッセージが終わる");

            IEnumerator ShowFirstReward()
            {
                yield return _view.ShowWeaponGet(null, "A new weapon was acquired.");
                finished = true;
            }
        }

        [UnityTest]
        public IEnumerator ShowLine_SkipRequestedDuringEntrance_AdvancesFirstTimeLine()
        {
            _viewGo.GetComponent<CanvasGroup>().alpha = 0f;
            bool finished = false;
            _view.StartCoroutine(ShowFirstLine());
            Assert.AreEqual(ConversationPanel.ConversationState.Entering, _view.State);

            _view.RequestLineSkip();

            yield return PlayModeWait.Until(
                () => finished,
                "登場演出中の SKIP 要求で初見の行が進む"
            );

            IEnumerator ShowFirstLine()
            {
                yield return _view.ShowLine(null, null, "<wait=5>First time dialogue.");
                finished = true;
            }
        }

        [UnityTest]
        public IEnumerator ShowChoice_TurnsOffSkipMode()
        {
            var textPlayer = _viewGo.GetComponent<DialogueTextPlayer>();
            TestReflection.SetField(textPlayer, "_charInterval", 1f);
            var skip = TestReflection.GetField<ConversationControlButton>(_view, "_skipControl");
            _view.StartCoroutine(ShowLineThenChoice());

            yield return PlayModeWait.Until(
                () => _view.State == ConversationPanel.ConversationState.Typing,
                "選択肢の前の行の文字送りが始まる"
            );
            skip.GetComponent<Button>().OnPointerClick(new PointerEventData(EventSystem.current));
            Assert.IsTrue(TestReflection.GetField<bool>(_view, "_skipMode"));

            yield return PlayModeWait.Until(
                () => Spawned.Count > 0,
                "SKIP で行が飛び、選択肢が出る"
            );
            Assert.IsFalse(TestReflection.GetField<bool>(_view, "_skipMode"));

            IEnumerator ShowLineThenChoice()
            {
                yield return _view.ShowLine(null, null, "A line before the choice.");
                yield return _view.ShowChoice(TwoOptions(), _ => { });
            }
        }

        [UnityTest]
        public IEnumerator ShowChoice_ClickingAnOption_ReturnsItsValueAndCleansUp()
        {
            string picked = null;
            var routine = new NestedCoroutineDriver(
                _view.ShowChoice(TwoOptions(), v => picked = v)
            );
            AdvanceUntilChoicesSpawned(routine);
            Assert.AreEqual(2, Spawned.Count);

            Spawned[1].GetComponent<Button>().onClick.Invoke(); // 「ひとりで行く」
            while (routine.MoveNext())
                yield return null;

            Assert.AreEqual("alone", picked, "選んだ値が flag に書かれる値として返る");
            Assert.AreEqual(0, Spawned.Count, "選び終わったら選択肢は片付ける");
        }

        [UnityTest]
        public IEnumerator ShowChoice_FirstOption_ReturnsItsValue()
        {
            string picked = null;
            var routine = new NestedCoroutineDriver(
                _view.ShowChoice(TwoOptions(), v => picked = v)
            );
            AdvanceUntilChoicesSpawned(routine);

            Spawned[0].GetComponent<Button>().onClick.Invoke();
            while (routine.MoveNext())
                yield return null;

            Assert.AreEqual("together", picked);
        }

        [UnityTest]
        public IEnumerator ShowPrompt_ShowsTheQuestionWithChoices_AndLeavesNoHistory()
        {
            var history = _viewGo.AddComponent<DialogueHistoryPanel>();
            TestReflection.SetField(_view, "_historyPanel", history);
            string picked = null;
            _view.StartCoroutine(_view.ShowPrompt("何階へ？", TwoOptions(), v => picked = v));

            float timeout = Time.realtimeSinceStartup + 5f;
            while (Spawned.Count == 0 && Time.realtimeSinceStartup < timeout)
                yield return null;
            Assert.AreEqual(2, Spawned.Count, "送り入力なしで選択肢まで進む");
            var body = TestReflection.GetField<TMP_Text>(_view, "_bodyText");
            Assert.AreEqual("何階へ？", body.text, "選んでいる間も質問を出しておく");

            Spawned[1].GetComponent<Button>().onClick.Invoke();
            while (picked == null && Time.realtimeSinceStartup < timeout)
                yield return null;

            Assert.AreEqual("alone", picked);
            Assert.AreEqual(0, history.EntryCount, "質問も選択もログに残さない");
        }

        [UnityTest]
        public IEnumerator ShowChoice_WaitsUntilSomethingIsPicked()
        {
            bool called = false;
            var routine = new NestedCoroutineDriver(
                _view.ShowChoice(TwoOptions(), _ => called = true)
            );

            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(routine.MoveNext(), "選ぶまで進行は止まる");
                yield return null;
            }

            Assert.IsFalse(called, "未選択のうちはコールバックしない");
            Spawned[0].GetComponent<Button>().onClick.Invoke();
            while (routine.MoveNext())
                yield return null;
            Assert.IsTrue(called);
        }

        [UnityTest]
        public IEnumerator ShowChoice_AfterEntranceAnimation_ButtonsAreVisible()
        {
            string picked = null;
            _view.StartCoroutine(_view.ShowChoice(TwoOptions(), value => picked = value));

            yield return PlayModeWait.Until(
                () =>
                    Spawned.Count == 2
                    && Spawned.TrueForAll(c => c.GetComponent<CanvasGroup>().alpha > 0.99f),
                "選択肢の登場演出が終わる"
            );

            Spawned[0].GetComponent<Button>().onClick.Invoke();
            yield return PlayModeWait.Until(() => picked != null, "選んだ値が返る");
            Assert.AreEqual("together", picked);
        }
    }
}
