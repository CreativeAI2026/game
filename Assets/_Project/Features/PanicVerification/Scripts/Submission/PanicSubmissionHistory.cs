using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// どのファイルまで送り終えたかを、記録のフォルダに残す。
    /// 途中で切れた時や、もう一度遊んだ時に、送り終えた分を送り直さないため。
    /// </summary>
    public sealed class PanicSubmissionHistory
    {
        private const string FileName = "送信済み.txt";

        private readonly string _path;
        private readonly HashSet<string> _sentFiles;

        public PanicSubmissionHistory(string directory)
        {
            _path = Path.Combine(directory, FileName);
            _sentFiles = File.Exists(_path)
                ? new HashSet<string>(File.ReadAllLines(_path))
                : new HashSet<string>();
        }

        /// <summary>送らないファイル。送り終えたものと、記録ではないもの。</summary>
        public ICollection<string> ExcludedFiles =>
            new HashSet<string>(_sentFiles)
            {
                FileName,
                PanicLogLocation.GuideFileName,
                PanicParticipantId.FileName,
            };

        /// <summary>まとまり1つを送り終えたことを残す。</summary>
        public void MarkSent(PanicSubmissionPart part)
        {
            _sentFiles.UnionWith(part.Files);
            File.AppendAllLines(_path, part.Files, new UTF8Encoding(false));
        }
    }
}
