using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 検証用ビルドの記録を小分けの zip にする処理と、受付口の返事の読み取りの検証。
    /// </summary>
    public class PanicSubmissionTests
    {
        private const string FramesFolder = "play_1_frames";

        private string _directory;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(Path.Combine(_directory, FramesFolder));
            Write("play_1.csv", 30);
            Write(FramesFolder + "/000001.jpg", 60);
            Write(FramesFolder + "/000002.jpg", 60);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, recursive: true);

        [TestCase("D:/Test/PlayTest_Data", false, "D:/Test")]
        [TestCase("/Users/a/Test/PlayTest.app/Contents", true, "/Users/a/Test")]
        public void 記録は実行ファイルと同じフォルダに置く(
            string dataPath,
            bool isMac,
            string expected
        )
        {
            string folder = PanicLogLocation.ExecutableFolder(dataPath, isMac);

            Assert.That(folder.Replace('\\', '/'), Is.EqualTo(expected));
        }

        [Test]
        public void 上限を超えないように分け_録画は後に回す()
        {
            List<PanicSubmissionPart> parts = Plan(maxPartBytes: 100);

            Assert.That(parts.Count, Is.EqualTo(2));
            CollectionAssert.AreEqual(
                new[] { "play_1.csv", FramesFolder + "/000001.jpg" },
                parts[0].Files
            );
            CollectionAssert.AreEqual(new[] { FramesFolder + "/000002.jpg" }, parts[1].Files);
        }

        [Test]
        public void 上限より大きいファイルも抜けずに単独で入る()
        {
            List<PanicSubmissionPart> parts = Plan(maxPartBytes: 10);

            Assert.That(parts.Count, Is.EqualTo(3));
            Assert.That(parts.All(part => part.Files.Count == 1));
        }

        [Test]
        public void 全部のzipを展開すると元のファイルに戻る()
        {
            string restored = Path.Combine(_directory, "restored");
            foreach (PanicSubmissionPart part in Plan(maxPartBytes: 100))
            {
                using var stream = new MemoryStream(PanicSubmissionPackager.Zip(_directory, part));
                using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
                archive.ExtractToDirectory(restored);
            }

            foreach (string file in new[] { "play_1.csv", FramesFolder + "/000002.jpg" })
            {
                CollectionAssert.AreEqual(
                    File.ReadAllBytes(Path.Combine(_directory, file)),
                    File.ReadAllBytes(Path.Combine(restored, file))
                );
            }
        }

        [Test]
        public void 送り終えた分と案内のファイルは次に送らない()
        {
            Write(PanicLogLocation.GuideFileName, 5);
            Write(PanicParticipantId.FileName, 5);
            new PanicSubmissionHistory(_directory).MarkSent(Plan(maxPartBytes: 100)[0]);

            // 起動し直した時と同じく、控えのファイルから読み直す
            List<PanicSubmissionPart> remaining = PanicSubmissionPackager.Plan(
                _directory,
                new PanicSubmissionHistory(_directory).ExcludedFiles,
                100
            );

            CollectionAssert.AreEqual(
                new[] { FramesFolder + "/000002.jpg" },
                remaining.SelectMany(part => part.Files)
            );
        }

        [TestCase("{\"ok\":true,\"fatal\":false,\"bytes\":10,\"error\":\"\"}", true, false)]
        [TestCase("{\"ok\":true,\"fatal\":false,\"bytes\":9,\"error\":\"\"}", false, true)]
        [TestCase("{\"ok\":false,\"fatal\":true,\"bytes\":0,\"error\":\"x\"}", false, false)]
        [TestCase("{\"ok\":false,\"fatal\":false,\"bytes\":0,\"error\":\"x\"}", false, true)]
        [TestCase("<!DOCTYPE html><html></html>", false, true)]
        [TestCase("", false, true)]
        public void 大きさまで一致した返事だけを届いたとみなす(
            string reply,
            bool isAccepted,
            bool canRetry
        )
        {
            PanicSubmissionResult result = PanicSubmissionRequest.ReadReply(reply, 10);

            Assert.That(result.IsAccepted, Is.EqualTo(isAccepted));
            Assert.That(result.CanRetry, Is.EqualTo(canRetry));
        }

        [TestCase("https://script.google.com/macros/s/abc/exec", "pass", true)]
        [TestCase("https://script.google.com/macros/s/abc/dev", "pass", false)]
        [TestCase("https://example.com/exec", "pass", false)]
        [TestCase("https://script.google.com/macros/s/abc/exec", "", false)]
        public void 受付口のURLと合言葉がそろった送信先だけを使う(
            string url,
            string passphrase,
            bool isUsable
        )
        {
            string path = Path.Combine(_directory, PanicSubmissionTarget.FileName);
            new PanicSubmissionTarget(url, passphrase).Save(path);

            Assert.That(PanicSubmissionTarget.Load(path) != null, Is.EqualTo(isUsable));
        }

        private List<PanicSubmissionPart> Plan(long maxPartBytes) =>
            PanicSubmissionPackager.Plan(_directory, new HashSet<string>(), maxPartBytes);

        private void Write(string file, int bytes) =>
            File.WriteAllBytes(
                Path.Combine(_directory, file),
                Enumerable.Range(0, bytes).Select(i => (byte)i).ToArray()
            );
    }
}
