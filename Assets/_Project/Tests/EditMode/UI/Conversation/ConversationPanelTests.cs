using System;
using System.Collections;
using System.Collections.Generic;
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
    /// 会話UIの検証(話者名・本文・立ち絵キーの反映と選択肢の並び)。
    /// 送り入力と選択後の後片付けは ConversationPanelPlayModeTests 側。
    /// </summary>
    public class ConversationPanelTests
    {
        private GameObject _viewGo;
        private ConversationPanel _view;
        private DialoguePortraitView _portraits;
        private DialogueChoiceView _choices;
        private TMP_Text _nameText;
        private TMP_Text _bodyText;
        private Image _portrait;
        private Button _choiceTemplate;
        private RectTransform _choiceContainer;
        private readonly List<UnityEngine.Object> _assets = new();

        [SetUp]
        public void SetUp()
        {
            _viewGo = new GameObject("ConversationView", typeof(RectTransform));

            var nameGo = new GameObject("Name", typeof(RectTransform));
            nameGo.transform.SetParent(_viewGo.transform);
            _nameText = nameGo.AddComponent<TextMeshProUGUI>();

            var bodyGo = new GameObject("Body", typeof(RectTransform));
            bodyGo.transform.SetParent(_viewGo.transform);
            _bodyText = bodyGo.AddComponent<TextMeshProUGUI>();

            var portraitGo = new GameObject("Portrait", typeof(RectTransform));
            portraitGo.transform.SetParent(_viewGo.transform);
            _portrait = portraitGo.AddComponent<Image>();

            var containerGo = new GameObject("Choices", typeof(RectTransform));
            containerGo.transform.SetParent(_viewGo.transform);
            _choiceContainer = containerGo.GetComponent<RectTransform>();

            var templateGo = new GameObject("ChoiceButton", typeof(RectTransform));
            templateGo.transform.SetParent(containerGo.transform);
            templateGo.AddComponent<Image>();
            _choiceTemplate = templateGo.AddComponent<Button>();
            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(templateGo.transform);
            labelGo.AddComponent<TextMeshProUGUI>();
            templateGo.SetActive(false);

            var rightGo = new GameObject("PortraitRight", typeof(RectTransform));
            rightGo.transform.SetParent(_viewGo.transform);
            var rightPortrait = rightGo.AddComponent<Image>();
            rightPortrait.enabled = false;

            _portraits = _viewGo.AddComponent<DialoguePortraitView>();
            TestReflection.SetField(_portraits, "_left", _portrait);
            TestReflection.SetField(_portraits, "_right", rightPortrait);
            _choices = _viewGo.AddComponent<DialogueChoiceView>();
            TestReflection.SetField(_choices, "_buttonTemplate", _choiceTemplate);
            TestReflection.SetField(_choices, "_container", _choiceContainer);

            var textPlayer = _viewGo.AddComponent<DialogueTextPlayer>();
            TestReflection.SetField(textPlayer, "_charInterval", 0f); // タイプ演出を待たない

            _view = _viewGo.AddComponent<ConversationPanel>();
            TestReflection.SetField(_view, "_portraits", _portraits);
            TestReflection.SetField(_view, "_choices", _choices);
            TestReflection.SetField(_view, "_rewards", _viewGo.AddComponent<DialogueRewardView>());
            TestReflection.SetField(_view, "_chrome", _viewGo.AddComponent<ConversationChrome>());
            TestReflection.SetField(_view, "_textPlayer", textPlayer);
            TestReflection.SetField(_view, "_nameText", _nameText);
            TestReflection.SetField(_view, "_bodyText", _bodyText);
            ConversationTestControls.Attach(_view);
            TestReflection.Invoke(_view, "Awake"); // EditMode では Awake が走らないので、本番と同じ初期化を通す
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_viewGo);
            foreach (var a in _assets)
                UnityEngine.Object.DestroyImmediate(a);
            _assets.Clear();
        }

        /// <summary>入れ子の IEnumerator を展開しつつ、最大 maxSteps だけ進める(送り待ちで止まる想定)。</summary>
        private static void Drive(IEnumerator routine, int maxSteps = 500)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            for (int i = 0; i < maxSteps && stack.Count > 0; i++)
            {
                var top = stack.Peek();
                if (top.MoveNext())
                {
                    if (top.Current is IEnumerator nested)
                        stack.Push(nested);
                }
                else
                {
                    stack.Pop();
                }
            }
        }

        private List<GameObject> SpawnedChoices =>
            TestReflection.GetField<List<GameObject>>(_choices, "_spawned");

        private void DriveUntilChoicesSpawn(IEnumerator routine)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            for (int i = 0; i < 500 && stack.Count > 0; i++)
            {
                var top = stack.Peek();
                if (top.MoveNext())
                {
                    if (top.Current is IEnumerator nested)
                        stack.Push(nested);
                }
                else
                    stack.Pop();
                if (SpawnedChoices is { Count: > 0 })
                    break;
            }
        }

        private Sprite MakeSprite()
        {
            var tex = new Texture2D(4, 4);
            var sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            _assets.Add(tex);
            _assets.Add(sprite);
            return sprite;
        }

        private void SetPortraitCatalog(
            DialoguePortraitSide side = DialoguePortraitSide.Left,
            params (string key, Sprite sprite)[] entries
        )
        {
            var definition = ScriptableObject.CreateInstance<DialogueCharacterDefinition>();
            var expressions = new List<DialogueCharacterDefinition.Expression>();
            foreach (var (key, sprite) in entries)
                expressions.Add(
                    new DialogueCharacterDefinition.Expression
                    {
                        PortraitKey = key,
                        Sprite = sprite,
                        Icon = sprite,
                    }
                );
            TestReflection.SetField(definition, "_side", side);
            TestReflection.SetField(definition, "_expressions", expressions.ToArray());
            TestReflection.SetField(_portraits, "_characters", new[] { definition });
            _assets.Add(definition);
        }

        [Test]
        public void ShowLine_SetsSpeakerAndBody()
        {
            Drive(_view.ShowLine("主人公", null, "…誰だ?"));

            Assert.AreEqual("主人公", _nameText.text);
            Assert.AreEqual("…誰だ?", _bodyText.text);
        }

        [Test]
        public void ShowLine_NullSpeakerAndText_AreTreatedAsEmpty()
        {
            Drive(_view.ShowLine(null, null, null));

            Assert.AreEqual(string.Empty, _nameText.text);
            Assert.AreEqual(string.Empty, _bodyText.text);
        }

        [Test]
        public void ShowLine_AfterWindowHide_ShowsTheWindowAndWaitsForAdvance()
        {
            _view.SetWindowHidden(true);

            Drive(_view.ShowLine("主人公", null, "見えている?"));

            Assert.AreEqual(ConversationPanel.ConversationState.WaitingForAdvance, _view.State);
        }

        [Test]
        public void CycleTextSpeed_GoesThroughOneTwoThreeTimesAndBack()
        {
            var textPlayer = _viewGo.GetComponent<DialogueTextPlayer>();
            var speeds = new List<float>();
            for (int i = 0; i < 3; i++)
            {
                _view.CycleTextSpeed();
                speeds.Add(_view.TextSpeed);
                Assert.AreEqual(_view.TextSpeed, textPlayer.SpeedMultiplier);
            }

            CollectionAssert.AreEqual(new[] { 2f, 3f, 1f }, speeds);
        }

        [Test]
        public void ShowLine_KnownPortraitKey_AppliesThatSprite()
        {
            var hero = MakeSprite();
            var girl = MakeSprite();
            SetPortraitCatalog(entries: new[] { ("aoi_normal", hero), ("sumire_fear", girl) });

            Drive(_view.ShowLine("はかなげ少女", "sumire_fear", "来ないで……っ"));

            Assert.AreSame(girl, _portrait.sprite);
            Assert.IsTrue(_portrait.enabled, "立ち絵は表示される");
        }

        [Test]
        public void ShowLine_UnknownPortraitKey_HidesThePortraitInsteadOfThrowing()
        {
            SetPortraitCatalog(entries: new[] { ("aoi_normal", MakeSprite()) });

            Assert.DoesNotThrow(() => Drive(_view.ShowLine("主人公", "aoi_smirk", "…")));

            Assert.IsFalse(_portrait.enabled, "カタログに無いキーは立ち絵なし扱い");
        }

        [Test]
        public void ShowLine_EmptyPortraitKey_HidesThePortrait()
        {
            SetPortraitCatalog(entries: new[] { ("aoi_normal", MakeSprite()) });

            Drive(_view.ShowLine("ナレーション", "", "……"));

            Assert.IsFalse(_portrait.enabled);
        }

        [Test]
        public void ShowLine_PlacesProtagonistLeftAndOtherCharactersRight_AndMovesTheListenerToTheEdge()
        {
            var protagonist = MakeSprite();
            var otherCharacter = MakeSprite();
            SetPortraitCatalog(DialoguePortraitSide.Left, ("protagonist", protagonist));
            var protagonistDefinition = TestReflection.GetField<DialogueCharacterDefinition[]>(
                _portraits,
                "_characters"
            )[0];
            SetPortraitCatalog(DialoguePortraitSide.Right, ("other", otherCharacter));
            var otherDefinition = TestReflection.GetField<DialogueCharacterDefinition[]>(
                _portraits,
                "_characters"
            )[0];
            TestReflection.SetField(
                _portraits,
                "_characters",
                new[] { protagonistDefinition, otherDefinition }
            );

            Drive(_view.ShowLine("主人公", "protagonist", "左側"));
            Assert.AreEqual(0.12f, _portrait.rectTransform.anchorMin.x, 0.001f);
            Assert.AreEqual(0.12f, _portrait.rectTransform.anchorMax.x, 0.001f);
            Assert.AreEqual(1.03f, _portrait.rectTransform.localScale.x, 0.001f);

            Drive(_view.ShowLine("相手", "other", "右側"));
            var rightPortrait = TestReflection.GetField<Image>(_portraits, "_right");
            Assert.AreEqual(0.88f, rightPortrait.rectTransform.anchorMin.x, 0.001f);
            Assert.AreEqual(0.88f, rightPortrait.rectTransform.anchorMax.x, 0.001f);
            Assert.AreEqual(-1.03f, rightPortrait.rectTransform.localScale.x, 0.001f);
            Assert.AreEqual(0.92f, _portrait.rectTransform.localScale.x, 0.001f);
            Assert.AreEqual(0.45f, _portrait.color.r, 0.001f);
            // 話していない側は画面の端へ寄る
            Assert.AreEqual(0.03f, _portrait.rectTransform.anchorMin.x, 0.001f);

            Drive(_view.ShowLine("主人公", "protagonist", "もう一度左側"));
            Assert.AreEqual(1.03f, _portrait.rectTransform.localScale.x, 0.001f);
            Assert.AreEqual(-0.92f, rightPortrait.rectTransform.localScale.x, 0.001f);
            Assert.AreEqual(0.45f, rightPortrait.color.r, 0.001f);
            Assert.AreEqual(0.12f, _portrait.rectTransform.anchorMin.x, 0.001f);
            Assert.AreEqual(0.97f, rightPortrait.rectTransform.anchorMin.x, 0.001f);
        }

        // 名前欄つきの背景と名前欄なしの背景を割り当て、それぞれのスプライトを返す
        private (Sprite named, Sprite nameless) SetWindowSprites()
        {
            var windowGo = new GameObject("Window", typeof(RectTransform));
            windowGo.transform.SetParent(_viewGo.transform);
            var window = windowGo.AddComponent<Image>();
            var named = MakeSprite();
            var nameless = MakeSprite();
            window.sprite = named;
            TestReflection.SetField(_view, "_windowImage", window);
            TestReflection.SetField(_view, "_narrationWindowSprite", nameless);
            return (named, nameless);
        }

        private Image WindowImage => TestReflection.GetField<Image>(_view, "_windowImage");

        [Test]
        public void ShowLine_Narration_UsesTheWindowWithoutNameTab()
        {
            var (_, nameless) = SetWindowSprites();
            Drive(_view.ShowLine(null, null, "地の文"));
            Assert.AreSame(nameless, WindowImage.sprite);
        }

        [Test]
        public void ShowLine_Dialogue_UsesTheWindowWithNameTab()
        {
            var (named, _) = SetWindowSprites();
            SetPortraitCatalog(entries: new[] { ("aoi_normal", MakeSprite()) });
            Drive(_view.ShowLine("主人公", "aoi_normal", "台詞"));
            Assert.AreSame(named, WindowImage.sprite);
        }

        [Test]
        public void ShowLine_DialogueAfterNarration_BringsBackTheNameTab()
        {
            var (named, _) = SetWindowSprites();
            SetPortraitCatalog(entries: new[] { ("aoi_normal", MakeSprite()) });
            Drive(_view.ShowLine(null, null, "地の文"));
            Drive(_view.ShowLine("主人公", "aoi_normal", "台詞"));
            Assert.AreSame(named, WindowImage.sprite);
        }

        [Test]
        public void ShowItemGet_AfterDialogue_UsesTheWindowWithoutNameTab()
        {
            var (_, nameless) = SetWindowSprites();
            SetPortraitCatalog(entries: new[] { ("aoi_normal", MakeSprite()) });
            Drive(_view.ShowLine("主人公", "aoi_normal", "台詞"));
            Drive(_view.ShowItemGet(null, "入手した"));
            Assert.AreSame(nameless, WindowImage.sprite);
        }

        [Test]
        public void ShowLine_NarrationAfterClosedConversation_NeverShowsThePreviousPortrait()
        {
            SetPortraitCatalog(entries: new[] { ("aoi_normal", MakeSprite()) });
            Drive(_view.ShowLine("主人公", "aoi_normal", "前の会話"));
            Drive(_view.Close());

            AssertPortraitStaysHidden(_view.ShowLine(null, null, "地の文から始まる会話"));
        }

        [Test]
        public void ShowLine_NarrationAfterAbortedConversation_NeverShowsThePreviousPortrait()
        {
            SetPortraitCatalog(entries: new[] { ("aoi_normal", MakeSprite()) });
            Drive(_view.ShowLine("主人公", "aoi_normal", "打ち切られる会話"));
            _view.HideImmediate();

            Assert.IsFalse(_portrait.enabled, "打ち切ったら立ち絵も消す");
            AssertPortraitStaysHidden(_view.ShowLine(null, null, "地の文から始まる会話"));
        }

        [Test]
        public void ShowLine_AfterClosedConversation_DoesNotBringBackTheOtherSide()
        {
            SetPortraitCatalog(DialoguePortraitSide.Left, ("protagonist", MakeSprite()));
            var protagonist = TestReflection.GetField<DialogueCharacterDefinition[]>(
                _portraits,
                "_characters"
            )[0];
            SetPortraitCatalog(DialoguePortraitSide.Right, ("other", MakeSprite()));
            var other = TestReflection.GetField<DialogueCharacterDefinition[]>(
                _portraits,
                "_characters"
            )[0];
            TestReflection.SetField(_portraits, "_characters", new[] { protagonist, other });
            Drive(_view.ShowLine("主人公", "protagonist", "前の会話"));
            Drive(_view.Close());

            AssertPortraitStaysHidden(_view.ShowLine("相手", "other", "右だけが話す会話"));
        }

        // 左の立ち絵が、コルーチンの途中も含めて一度も見えないことを確かめる
        private void AssertPortraitStaysHidden(IEnumerator routine)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            for (int i = 0; i < 500 && stack.Count > 0; i++)
            {
                var top = stack.Peek();
                if (!top.MoveNext())
                    stack.Pop();
                else if (top.Current is IEnumerator nested)
                    stack.Push(nested);

                Assert.IsFalse(
                    _portrait.enabled && _portrait.color.a > 0f,
                    $"{i} ステップ目で前の会話の立ち絵が見えた (alpha={_portrait.color.a})"
                );
            }
        }

        [Test]
        public void SetPortraitObscured_PersistsUntilReveal()
        {
            var sprite = MakeSprite();
            SetPortraitCatalog(entries: new[] { ("mystery", sprite) });
            Drive(_view.ShowLine("？？？", "mystery", "……"));

            var portraits = TestReflection.GetField<DialoguePortraitView>(_view, "_portraits");
            Drive(portraits.SetObscured(DialoguePortraitSide.Left, true, 0.01f));
            Assert.Less(_portrait.color.r, 0.1f);

            Drive(portraits.SetObscured(DialoguePortraitSide.Left, false, 0.01f));
            Assert.Greater(_portrait.color.r, 0.9f);
        }

        [Test]
        public void ShowChoice_SpawnsAButtonPerOption()
        {
            var options = new List<ChoiceOption>
            {
                new("一緒に行く", "together"),
                new("ひとりで行く", "alone"),
            };

            var routine = _view.ShowChoice(options, _ => { });
            DriveUntilChoicesSpawn(routine);

            Assert.AreEqual(2, SpawnedChoices.Count);
            Assert.AreEqual(ConversationPanel.ConversationState.ShowingChoices, _view.State);
        }

        [Test]
        public void ShowChoice_NoValidOptions_CompletesSafely()
        {
            string picked = "not-called";
            var routine = _view.ShowChoice(Array.Empty<ChoiceOption>(), value => picked = value);

            LogAssert.Expect(
                LogType.Warning,
                "[DialogueChoiceView] 表示できる選択肢がありません。"
            );
            Drive(routine);
            Assert.IsNull(picked);
            Assert.AreEqual(ConversationPanel.ConversationState.Entering, _view.State);
        }

        [TestCase(2, 178f, 124f)]
        [TestCase(3, 286f, 70f)]
        public void ShowChoice_AdjustsContainerAboveWindow(
            int choiceCount,
            float expectedHeight,
            float expectedBottom
        )
        {
            var options = new List<ChoiceOption>();
            for (int i = 0; i < choiceCount; i++)
                options.Add(new ChoiceOption($"選択肢{i + 1}", $"choice_{i + 1}"));

            var routine = _view.ShowChoice(options, _ => { });
            DriveUntilChoicesSpawn(routine);

            Assert.AreEqual(565f, _choiceContainer.rect.width, 0.01f);
            Assert.AreEqual(expectedHeight, _choiceContainer.rect.height, 0.01f);
            Assert.AreEqual(new Vector2(0.5f, 1f), _choiceContainer.anchorMin);
            Assert.AreEqual(new Vector2(0.5f, 1f), _choiceContainer.anchorMax);
            Assert.AreEqual(new Vector2(0.5f, 0f), _choiceContainer.pivot);
            Assert.AreEqual(new Vector2(0f, expectedBottom), _choiceContainer.anchoredPosition);
        }

        [Test]
        public void NextIndicator_BouncesUpAndReturnsToBasePosition()
        {
            Assert.AreEqual(0f, ConversationChrome.CalculateIndicatorBounceOffset(0f, 8f), 0.001f);
            Assert.AreEqual(
                8f,
                ConversationChrome.CalculateIndicatorBounceOffset(0.5f, 8f),
                0.001f
            );
            Assert.AreEqual(0f, ConversationChrome.CalculateIndicatorBounceOffset(1f, 8f), 0.001f);
        }

        [Test]
        public void SetAutoMode_TogglesModeWithoutAdvancingChoices()
        {
            Assert.IsFalse(_view.IsAutoMode);

            _view.SetAutoMode(true);
            Assert.IsTrue(_view.IsAutoMode);

            _view.SetAutoMode(false);
            Assert.IsFalse(_view.IsAutoMode);
        }

        [Test]
        public void UIRoot_FindsConversationPanelAsDialogueView()
        {
            // EventPlayer は UIRoot.DialogueView 経由で会話UIを見つける。
            var root = new GameObject("UIRoot");
            try
            {
                var ui = root.AddComponent<UIRoot>();
                var go = new GameObject("ConversationView2", typeof(RectTransform));
                go.transform.SetParent(root.transform);
                var view = go.AddComponent<ConversationPanel>();
                TestReflection.Invoke(ui, "Awake");

                Assert.AreSame(view, ui.DialogueView);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
