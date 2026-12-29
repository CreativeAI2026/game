using System.Collections.Generic;

namespace CreativeAI.Gameplay
{
    /// <summary>1回で送る分のファイルのまとまり。1つの zip になる。</summary>
    public sealed class PanicSubmissionPart
    {
        private readonly List<string> _files = new List<string>();

        /// <summary>記録のフォルダから見たファイルの場所（区切りは /）。</summary>
        public IReadOnlyList<string> Files => _files;

        /// <summary>zip にする前の合計の大きさ（バイト）。</summary>
        public long Bytes { get; private set; }

        public void Add(string file, long bytes)
        {
            _files.Add(file);
            Bytes += bytes;
        }
    }
}
