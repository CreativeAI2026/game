using System.Collections.Generic;

namespace CreativeAI.UI
{
    /// <summary>会話中に保持する既読行と選択済み選択肢の状態。</summary>
    internal sealed class DialogueSessionState
    {
        private readonly HashSet<string> _readLineIds = new();
        private readonly HashSet<string> _selectedChoiceValues = new();
        private string _scope = string.Empty;

        public ISet<string> SelectedChoiceValues => _selectedChoiceValues;
        public string CurrentLineId { get; private set; }
        public bool CurrentLineWasRead { get; private set; }

        /// <summary>セーブに書く既読行の ID(行の中身そのものではなく、そのハッシュ)。</summary>
        public IReadOnlyCollection<string> ReadLineIds => _readLineIds;

        /// <summary>
        /// 以降の行を、このイベントの行として数える。別のイベントで同じ話者・同じ本文でも、別の行になる。
        /// </summary>
        public void BeginScope(string scope) => _scope = scope ?? string.Empty;

        public void BeginLine(string speaker, string portrait, string text)
        {
            CurrentLineId = BuildLineId(speaker, portrait, text);
            CurrentLineWasRead = _readLineIds.Contains(CurrentLineId);
        }

        public void BeginReward(string message) => BeginLine("reward", string.Empty, message);

        public void MarkCurrentLineRead()
        {
            if (!string.IsNullOrEmpty(CurrentLineId))
                _readLineIds.Add(CurrentLineId);
        }

        public bool IsLineRead(string speaker, string portrait, string text) =>
            _readLineIds.Contains(BuildLineId(speaker, portrait, text));

        public void MarkLineRead(string speaker, string portrait, string text) =>
            _readLineIds.Add(BuildLineId(speaker, portrait, text));

        public void ClearReadHistory() => _readLineIds.Clear();

        /// <summary>セーブから既読行を戻す。今の既読は消さず、足し合わせる。</summary>
        public void RestoreReadLines(IEnumerable<string> lineIds)
        {
            if (lineIds == null)
                return;
            foreach (string id in lineIds)
                if (!string.IsNullOrEmpty(id))
                    _readLineIds.Add(id);
        }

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
