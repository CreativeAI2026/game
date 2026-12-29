using System;
using System.Collections.Generic;

namespace CreativeAI.Gameplay
{
    /// <summary>アンケートの1問。選択肢が無ければ自由記述。</summary>
    public sealed class PanicSurveyQuestion
    {
        private PanicSurveyQuestion(
            string text,
            IReadOnlyList<string> choices,
            bool allowsMultiple,
            string noneChoice
        )
        {
            Text = text;
            Choices = choices;
            AllowsMultiple = allowsMultiple;
            NoneChoice = noneChoice;
        }

        public string Text { get; }
        public IReadOnlyList<string> Choices { get; }
        public bool AllowsMultiple { get; }

        /// <summary>「特にない」のように、選ぶと他の選択が外れる選択肢。無ければ null。</summary>
        public string NoneChoice { get; }

        public bool IsFreeText => Choices.Count == 0;

        /// <summary>複数選べる質問は、選択肢に無いことを書く欄も出す。</summary>
        public bool HasOtherField => AllowsMultiple;

        public static PanicSurveyQuestion FreeText(string text) =>
            new PanicSurveyQuestion(text, Array.Empty<string>(), false, null);

        public static PanicSurveyQuestion ChooseOne(string text, params string[] choices) =>
            new PanicSurveyQuestion(text, choices, false, null);

        public static PanicSurveyQuestion ChooseMany(
            string text,
            string noneChoice,
            params string[] choices
        ) => new PanicSurveyQuestion(text, choices, true, noneChoice);
    }
}
