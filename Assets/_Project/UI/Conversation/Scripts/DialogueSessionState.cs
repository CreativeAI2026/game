using System.Collections.Generic;
using CreativeAI.Gameplay;

namespace CreativeAI.UI
{
    /// <summary>会話中に保持する既読行と選択済み選択肢の状態。既読の記録そのものはプレイの状態(<see cref="DialogueReadLines"/>)が持つ。</summary>
    internal sealed class DialogueSessionState
    {
        private readonly DialogueReadLines _readLines;
        private readonly HashSet<string> _selectedChoiceValues = new();
        private string _scope = string.Empty;

        public ISet<string> SelectedChoiceValues => _selectedChoiceValues;
        public string CurrentLineId { get; private set; }
        public bool CurrentLineWasRead { get; private set; }

        /// <summary>
        /// <paramref name="readLines"/> に既読を記録する。null なら(プレイ中でないプレビューなど)この会話UIだけの記録を持つ。
        /// </summary>
        public DialogueSessionState(DialogueReadLines readLines = null) =>
            _readLines = readLines ?? new DialogueReadLines();

        /// <summary>
        /// 以降の行を、このイベントの行として数える。別のイベントで同じ話者・同じ本文でも、別の行になる。
        /// </summary>
        public void BeginScope(string scope) => _scope = scope ?? string.Empty;

        public void BeginLine(string speaker, string portrait, string text)
        {
            CurrentLineId = BuildLineId(speaker, portrait, text);
            CurrentLineWasRead = _readLines.Contains(CurrentLineId);
        }

        public void BeginReward(string message) => BeginLine("reward", string.Empty, message);

        public void MarkCurrentLineRead() => _readLines.Add(CurrentLineId);

        public bool IsLineRead(string speaker, string portrait, string text) =>
            _readLines.Contains(BuildLineId(speaker, portrait, text));

        public void MarkLineRead(string speaker, string portrait, string text) =>
            _readLines.Add(BuildLineId(speaker, portrait, text));

        public void MarkChoiceSelected(string value)
        {
            if (!string.IsNullOrEmpty(value))
                _selectedChoiceValues.Add(value);
        }

        // 行の中身をそのままセーブに書くと大きいので、64bit のハッシュ(FNV-1a)にして持つ
        private string BuildLineId(string speaker, string portrait, string text)
        {
            const ulong offsetBasis = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offsetBasis;
            foreach (char c in $"{_scope}\n{speaker}\n{portrait}\n{text}")
            {
                hash ^= c;
                hash *= prime;
            }
            return hash.ToString("x16");
        }
    }
}
