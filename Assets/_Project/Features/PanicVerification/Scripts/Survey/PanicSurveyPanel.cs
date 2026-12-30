using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static CreativeAI.Gameplay.PanicUiFactory;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// アンケートを1問ずつ出す画面。記録を送っている間に答えてもらうので、下に送信の進み具合も出す。
    /// 後の質問の選択肢を見てから自由記述を書き直せないよう、前の質問には戻れない。答えずに進むこともできる。
    /// </summary>
    public sealed class PanicSurveyPanel : MonoBehaviour
    {
        // 送信の案内の画面（310）より手前に出す
        private const int SortingOrder = 320;

        private const int TextLimit = 500;
        private const int ChoiceColumns = 2;
        private const float ChoiceTop = 220f;
        private const float InputPadding = 16f;

        private static readonly Vector2 ChoiceSize = new Vector2(780f, 66f);
        private static readonly Vector2 ChoiceSpacing = new Vector2(20f, 12f);
        private static readonly Color BackgroundColor = new Color(0.04f, 0.04f, 0.05f, 1f);
        private static readonly Color SelectedColor = new Color(0.2f, 0.42f, 0.7f, 1f);
        private static readonly Color InputColor = new Color(0.13f, 0.13f, 0.16f, 1f);
        private static readonly Color PlaceholderColor = new Color(0.6f, 0.6f, 0.65f, 1f);

        private readonly Dictionary<string, Image> _choiceImages = new Dictionary<string, Image>();
        private List<PanicSurveyAnswer> _answers;
        private Action<IReadOnlyList<PanicSurveyAnswer>> _onAnswered;
        private int _current;
        private GameObject _canvasObject;
        private GameObject _page;
        private TextMeshProUGUI _statusText;
        private TMP_InputField _input;

        /// <summary>最後の質問まで進んだか。</summary>
        public bool IsFinished { get; private set; }

        /// <summary>アンケートを始める。1問進むたびに、全部の答えを渡して onAnswered を呼ぶ。</summary>
        public void Open(
            IReadOnlyList<PanicSurveyQuestion> questions,
            Action<IReadOnlyList<PanicSurveyAnswer>> onAnswered
        )
        {
            _answers = questions.Select(question => new PanicSurveyAnswer(question)).ToList();
            _onAnswered = onAnswered;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            CreateEventSystem();

            _canvasObject = CreateCanvas(transform, "PanicSurveyCanvas", SortingOrder);
            Stretch(
                CreateImage(_canvasObject.transform, "Background", BackgroundColor).rectTransform
            );
            _statusText = CreateText(
                _canvasObject.transform,
                "Status",
                string.Empty,
                24f,
                new Vector2(0f, -500f),
                new Vector2(1600f, 40f)
            );
            ShowCurrent();
        }

        /// <summary>画面の下に出す、送信の進み具合を差し替える。</summary>
        public void SetStatus(string status) => _statusText.text = status;

        // 戦闘から残っている EventSystem は、UI の操作が止められていることがあるので使わず、専用のものを作る
        private void CreateEventSystem()
        {
            if (EventSystem.current != null)
                EventSystem.current.enabled = false;

            var eventSystemObject = new GameObject("SurveyEventSystem");
            eventSystemObject.transform.SetParent(transform, false);
            eventSystemObject.AddComponent<EventSystem>();
            eventSystemObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private void ShowCurrent()
        {
            PanicSurveyAnswer answer = _answers[_current];
            PanicSurveyQuestion question = answer.Question;
            _choiceImages.Clear();
            _input = null;

            _page = new GameObject("Page", typeof(RectTransform));
            _page.transform.SetParent(_canvasObject.transform, false);
            CreateText(
                _page.transform,
                "Progress",
                $"アンケート　{_current + 1} / {_answers.Count}",
                28f,
                new Vector2(0f, 440f),
                new Vector2(1600f, 50f)
            );
            CreateText(
                _page.transform,
                "Question",
                question.Text,
                36f,
                new Vector2(0f, 340f),
                new Vector2(1700f, 120f)
            );

            if (question.IsFreeText)
            {
                _input = CreateInput(
                    "ここに書いてください（思い付かなければ、そのまま次へ進めます）",
                    new Vector2(0f, 40f),
                    new Vector2(1400f, 360f),
                    isMultiLine: true
                );
            }
            else
            {
                float bottom = CreateChoices(answer);
                if (question.HasOtherField)
                {
                    _input = CreateInput(
                        "その他（あれば書いてください）",
                        new Vector2(0f, bottom - 46f),
                        new Vector2(1580f, 66f),
                        isMultiLine: false
                    );
                }
            }

            bool isLast = _current == _answers.Count - 1;
            CreateButton(
                _page.transform,
                isLast ? "終わる" : "次へ",
                new Vector2(0f, -410f),
                GoNext
            );
        }

        /// <summary>選択肢のボタンを並べ、一番下の位置を返す。</summary>
        private float CreateChoices(PanicSurveyAnswer answer)
        {
            PanicSurveyQuestion question = answer.Question;
            List<string> choices = question.Choices.ToList();
            // 上にあるものほど選ばれやすいので、種類を選ぶ質問では人ごとに並びを変える（程度を選ぶ質問は順番に意味がある）
            if (question.AllowsMultiple)
                Shuffle(choices);
            if (question.NoneChoice != null)
                choices.Add(question.NoneChoice);

            int columns = question.AllowsMultiple ? ChoiceColumns : 1;
            Vector2 step = ChoiceSize + ChoiceSpacing;
            for (int i = 0; i < choices.Count; i++)
            {
                string choice = choices[i];
                float x = (i % columns - (columns - 1) * 0.5f) * step.x;
                float y = ChoiceTop - i / columns * step.y;
                GameObject button = CreateButton(
                    _page.transform,
                    choice,
                    new Vector2(x, y),
                    () =>
                    {
                        answer.Toggle(choice);
                        RefreshChoices(answer);
                    },
                    ChoiceSize,
                    26f
                );
                _choiceImages.Add(choice, button.GetComponent<Image>());
            }
            int rows = (choices.Count + columns - 1) / columns;
            return ChoiceTop - (rows - 1) * step.y - ChoiceSize.y * 0.5f;
        }

        private void RefreshChoices(PanicSurveyAnswer answer)
        {
            foreach (KeyValuePair<string, Image> pair in _choiceImages)
                pair.Value.color = answer.IsSelected(pair.Key) ? SelectedColor : ButtonColor;
        }

        private void GoNext()
        {
            if (_input != null)
                _answers[_current].Text = _input.text;
            _onAnswered(_answers);

            Destroy(_page);
            _current++;
            if (_current < _answers.Count)
            {
                ShowCurrent();
                return;
            }
            IsFinished = true;
            Destroy(_canvasObject);
        }

        private TMP_InputField CreateInput(
            string placeholder,
            Vector2 position,
            Vector2 size,
            bool isMultiLine
        )
        {
            Image frame = CreateImage(_page.transform, "Input", InputColor);
            frame.rectTransform.anchoredPosition = position;
            frame.rectTransform.sizeDelta = size;

            var viewportObject = new GameObject("Viewport", typeof(RectTransform));
            viewportObject.transform.SetParent(frame.transform, false);
            viewportObject.AddComponent<RectMask2D>();
            var viewport = (RectTransform)viewportObject.transform;
            Stretch(viewport);
            viewport.offsetMin = Vector2.one * InputPadding;
            viewport.offsetMax = Vector2.one * -InputPadding;

            TextAlignmentOptions alignment = isMultiLine
                ? TextAlignmentOptions.TopLeft
                : TextAlignmentOptions.Left;
            TextMeshProUGUI placeholderText = CreateInputText(viewport, placeholder, alignment);
            placeholderText.color = PlaceholderColor;

            // 部品がそろう前に動き出さないよう、止めてから付ける
            frame.gameObject.SetActive(false);
            var input = frame.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = frame;
            input.textViewport = viewport;
            input.textComponent = CreateInputText(viewport, string.Empty, alignment);
            input.placeholder = placeholderText;
            input.richText = false;
            input.characterLimit = TextLimit;
            input.lineType = isMultiLine
                ? TMP_InputField.LineType.MultiLineNewline
                : TMP_InputField.LineType.SingleLine;
            input.customCaretColor = true;
            input.caretColor = TextColor;
            frame.gameObject.SetActive(true);
            return input;
        }

        private static TextMeshProUGUI CreateInputText(
            Transform parent,
            string content,
            TextAlignmentOptions alignment
        )
        {
            TextMeshProUGUI text = CreateText(
                parent,
                "Text",
                content,
                28f,
                Vector2.zero,
                Vector2.zero
            );
            text.alignment = alignment;
            Stretch(text.rectTransform);
            return text;
        }

        private static void Shuffle(List<string> items)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }
    }
}
