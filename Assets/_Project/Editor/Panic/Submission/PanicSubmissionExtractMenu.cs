using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// 自動送信で届いた zip（参加者 ID ごとのフォルダに、小分けで入っている）を、まとめて元の形に展開する。
    /// 展開した後は「ログを集計」と録画の動画化に、そのままフォルダを渡せる。
    /// </summary>
    public static class PanicSubmissionExtractMenu
    {
        private const string Title = "届いた記録の展開";

        [MenuItem("Tools/CreativeAI/焦り度/届いた記録を展開…")]
        private static void ExtractFromMenu()
        {
            string folder = EditorUtility.OpenFolderPanel(
                "ドライブから落とした記録のフォルダを選ぶ",
                string.Empty,
                string.Empty
            );
            if (string.IsNullOrEmpty(folder))
                return;

            string[] zips = Directory
                .GetFiles(folder, "*of*.zip", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
            int failed = 0;
            try
            {
                for (int i = 0; i < zips.Length; i++)
                {
                    EditorUtility.DisplayProgressBar(
                        Title,
                        Path.GetFileName(zips[i]),
                        (float)i / zips.Length
                    );
                    if (!TryExtract(zips[i]))
                        failed++;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            EditorUtility.DisplayDialog(
                Title,
                zips.Length == 0
                    ? $"{folder} に、自動で送られた zip がありません。"
                    : $"{zips.Length - failed} 個を展開しました。失敗 {failed} 個（Console に理由があります）。",
                "OK"
            );
        }

        // zip と同じフォルダ（参加者ごと）に展開する。小分けの zip が合わさって元のフォルダに戻る
        private static bool TryExtract(string zipPath)
        {
            try
            {
                ZipFile.ExtractToDirectory(
                    zipPath,
                    Path.GetDirectoryName(zipPath),
                    overwriteFiles: true
                );
                return true;
            }
            catch (Exception e)
                when (e is IOException
                    || e is UnauthorizedAccessException
                    || e is InvalidDataException
                )
            {
                Debug.LogError($"[届いた記録の展開] 展開できませんでした: {zipPath}\n{e.Message}");
                return false;
            }
        }
    }
}
