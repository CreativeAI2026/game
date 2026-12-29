using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 記録のフォルダを、1回で送れる大きさのまとまりに分けて zip にする。
    /// 受付口（Apps Script）は1回の処理時間に限りがあり、録画は数百 MB になりうるので、まとめて1つにはしない。
    /// それぞれが単独で開ける zip なので、途中で切れても届いた分は使える。同じ場所へ全部展開すると元のフォルダに戻る。
    /// </summary>
    public static class PanicSubmissionPackager
    {
        private const string FramesFolderMark = "_frames/";
        private const string JpegExtension = ".jpg";

        /// <summary>まだ送っていないファイルを、送る順にまとまりへ分ける。</summary>
        /// <param name="excluded">送らないファイル（送信済みのものと、送っても意味のないもの）。</param>
        /// <param name="maxPartBytes">1つのまとまりの大きさの上限。1つで超えるファイルは単独で1つにする。</param>
        public static List<PanicSubmissionPart> Plan(
            string directory,
            ICollection<string> excluded,
            long maxPartBytes
        )
        {
            // 途中で切れても分析に必要なものが先に届くよう、録画は後に回す
            IEnumerable<string> files = Directory
                .GetFiles(directory, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(directory, path).Replace('\\', '/'))
                .Where(file => !excluded.Contains(file))
                .OrderBy(file => file.Contains(FramesFolderMark))
                .ThenBy(file => file, StringComparer.Ordinal);

            var parts = new List<PanicSubmissionPart>();
            PanicSubmissionPart current = null;
            foreach (string file in files)
            {
                long bytes = new FileInfo(Path.Combine(directory, file)).Length;
                if (current == null || current.Bytes + bytes > maxPartBytes)
                {
                    current = new PanicSubmissionPart();
                    parts.Add(current);
                }
                current.Add(file, bytes);
            }
            return parts;
        }

        /// <summary>まとまり1つを zip にして返す。</summary>
        public static byte[] Zip(string directory, PanicSubmissionPart part)
        {
            using var buffer = new MemoryStream();
            using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (string file in part.Files)
                {
                    // JPEG は圧縮しても縮まないので、時間をかけずそのまま入れる
                    bool isJpeg = file.EndsWith(JpegExtension, StringComparison.OrdinalIgnoreCase);
                    ZipArchiveEntry entry = archive.CreateEntry(
                        file,
                        isJpeg ? CompressionLevel.NoCompression : CompressionLevel.Optimal
                    );
                    using Stream destination = entry.Open();
                    using FileStream source = File.OpenRead(Path.Combine(directory, file));
                    source.CopyTo(destination);
                }
            }
            return buffer.ToArray();
        }
    }
}
