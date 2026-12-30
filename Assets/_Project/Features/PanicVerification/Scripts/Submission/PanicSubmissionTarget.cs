using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 記録の送信先（受付口の URL と合言葉）。git には入れず、ビルドを書き出す時に
    /// ビルドの StreamingAssets へファイルとして置く。エディターには置かれないので、エディターからは送らない。
    /// </summary>
    [Serializable]
    public sealed class PanicSubmissionTarget
    {
        /// <summary>ビルドの StreamingAssets に置くファイルの名前。</summary>
        public const string FileName = "submission.json";

        // Apps Script のウェブアプリの URL の形。編集画面の URL などを間違えて入れた時に気付けるようにする
        private const string UrlPrefix = "https://script.google.com/";
        private const string UrlSuffix = "/exec";

        [SerializeField]
        private string _url = string.Empty;

        [SerializeField]
        private string _passphrase = string.Empty;

        public PanicSubmissionTarget(string url, string passphrase)
        {
            _url = url.Trim();
            _passphrase = passphrase;
        }

        public string Url => _url;
        public string Passphrase => _passphrase;

        /// <summary>送れる形になっているか（URL が受付口のもので、合言葉がある）。</summary>
        public bool IsValid =>
            !string.IsNullOrEmpty(_passphrase)
            && !string.IsNullOrEmpty(_url)
            && _url.StartsWith(UrlPrefix, StringComparison.Ordinal)
            && _url.EndsWith(UrlSuffix, StringComparison.Ordinal);

        /// <summary>このビルドに入っている送信先を読む。無い・使えない時は null（手動で提出してもらう）。</summary>
        public static PanicSubmissionTarget LoadFromBuild() =>
            Load(Path.Combine(Application.streamingAssetsPath, FileName));

        /// <summary>ファイルから読む。無い・使えない時は null。</summary>
        public static PanicSubmissionTarget Load(string path)
        {
            if (!File.Exists(path))
                return null;

            try
            {
                var target = JsonUtility.FromJson<PanicSubmissionTarget>(File.ReadAllText(path));
                return target != null && target.IsValid ? target : null;
            }
            catch (Exception e)
                when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException
                )
            {
                Debug.LogWarning($"[記録の送信] 送信先を読めませんでした: {path}\n{e.Message}");
                return null;
            }
        }

        /// <summary>ファイルに書く。フォルダが無ければ作る。</summary>
        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(this, true), new UTF8Encoding(false));
        }
    }
}
