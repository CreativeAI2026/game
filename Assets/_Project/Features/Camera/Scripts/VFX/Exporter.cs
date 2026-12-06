using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace CreativeAI.VisualTeam
{
    /// <summary>
    /// Sight情報と、表情から推定した感情（学習用のラベル）を、csvに1行ずつ追記する。
    /// 1回の記録 = &lt;親フォルダ&gt;/&lt;日時&gt;/joined.csv（train.py が読む形式）
    /// </summary>
    public class Exporter : MonoBehaviour
    {
        private const string FILE_NAME = "joined.csv";

        private static Exporter instance;

        [Tooltip(
            "記録の保存先の親フォルダ。ChangePath のたびに、この下に <日時> フォルダを作り、その中に joined.csv を作る"
        )]
        [SerializeField]
        private string directory = @"Assets/_Project/Features/Camera/Data/VFX/Dataset";

        [SerializeField]
        private Sight sight;

        private string currentPath; // いま Append している先

        /// <summary>いまの Sight と、渡された valence / arousal（学習用のラベル）を、1行追記する</summary>
        public static void Request(float valence, float arousal)
        {
            if (instance == null)
                return;

            if (File.Exists(instance.currentPath))
                instance.Append(valence, arousal);
        }

        /// <summary>
        /// 一意な名前の空のcsvを作って、以後の Append 先にする。録画を始めるたびに呼ぶ。
        /// 作ったファイルのパスを返す（作れなければ null）
        /// </summary>
        public static string ChangePath()
        {
            if (instance == null)
                return null;

            return instance.CreateNewFile();
        }

        private string CreateNewFile()
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");

            try
            {
                // 同じ秒に何度呼ばれても、重ならないように、_1, _2 ... を付ける
                for (int n = 0; ; ++n)
                {
                    string folder = Path.Combine(this.directory, n == 0 ? stamp : $"{stamp}_{n}");
                    string candidate = Path.Combine(folder, FILE_NAME);

                    Directory.CreateDirectory(folder);

                    try
                    {
                        // 既にあれば失敗する。確認と作成を同時に行うので、取り合いにならない
                        using var stream = new FileStream(candidate, FileMode.CreateNew);
                        using var writer = new StreamWriter(stream);

                        writer.WriteLine(Header());

                        this.currentPath = candidate;
                        return candidate;
                    }
                    catch (IOException) when (File.Exists(candidate)) { }
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"cannot create csv: {this.directory}\n{e.Message}");
                return null;
            }
        }

        /// <summary>unix_ms、Sightの各列（Append と同じ並び）、valence、arousal</summary>
        private static string Header()
        {
            var names = Array.ConvertAll(typeof(Sight).GetFields(), field => field.Name);

            return "unix_ms," + string.Join(",", names) + ",valence,arousal";
        }

        private void Append(float valence, float arousal)
        {
            var sightAsArray = (float[])this.sight;

            // 列の並び: unix_ms → Sight の各列 → valence → arousal
            var row = new StringBuilder();
            row.Append(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

            foreach (float value in sightAsArray)
                row.Append(',').Append(Format(value));

            row.Append(',').Append(Format(valence));
            row.Append(',').Append(Format(arousal));

            using StreamWriter writer = new(this.currentPath, append: true);
            writer.WriteLine(row.ToString());
        }

        private static string Format(float value) =>
            value.ToString("G6", CultureInfo.InvariantCulture);

        void Start()
        {
            instance = this;

            ChangePath();
        }
    }
}
