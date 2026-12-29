using System.Collections.Generic;

namespace CreativeAI.Gameplay
{
    /// <summary>アンケートの1問への答え。選んだ選択肢と、書いてもらった文。</summary>
    public sealed class PanicSurveyAnswer
    {
        private readonly HashSet<string> _selected = new HashSet<string>();

        public PanicSurveyAnswer(PanicSurveyQuestion question)
        {
            Question = question;
        }

        public PanicSurveyQuestion Question { get; }

        /// <summary>自由記述の答え、または選択肢に無いことを書く欄の文。</summary>
        public string Text { get; set; } = string.Empty;

        public bool IsSelected(string choice) => _selected.Contains(choice);

        /// <summary>選択肢を押した時に呼ぶ。1つだけ選ぶ質問と「特にない」では、他の選択を外す。</summary>
        public void Toggle(string choice)
        {
            if (_selected.Remove(choice))
                return;

            if (!Question.AllowsMultiple || choice == Question.NoneChoice)
                _selected.Clear();
            else
                _selected.Remove(Question.NoneChoice);
            _selected.Add(choice);
        }

        /// <summary>何も答えていないか。</summary>
        public bool IsEmpty => _selected.Count == 0 && string.IsNullOrWhiteSpace(Text);
    }
}
