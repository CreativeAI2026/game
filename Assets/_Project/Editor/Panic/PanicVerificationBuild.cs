using System.IO;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// 焦り度の検証用ステージ（TBoss・クラゲ）だけを入れた「焦り度検証用ビルド」を書き出す。メンバー内で遊んでもらう用。
    /// 焦り度の記録・録画・振り返りは、このビルドにだけ付ける PANIC_VERIFICATION_BUILD で動く（PanicSessionLogger）。
    /// エディターや他のビルドでは検証しない（環境が実際と違いすぎ、ログも溜まるため）。
    /// 開発ビルドにはしない（動きが遅くなり、遊んだ感触や重さの記録が実際と変わるため）。
    /// 記録の送信先（PanicSubmissionTargetWindow で設定）は、このビルドにだけ入れる（PanicSubmissionTargetEmbedder）。
    /// Windows と macOS のどちらを書き出すかは、今選ばれている Build Profile の OS に合わせる。
    /// シーン一覧はここで持ち、共有の Build Settings には触れない。
    /// </summary>
    public static class PanicVerificationBuild
    {
        // 先頭のシーンが起動時のシーンになる。起動用のシーンで、どちらのボスから遊ぶかを無作為に決める。
        private static readonly string[] ScenePaths =
        {
            "Assets/_Project/Scenes/Battle/PanicVerification/PanicVerify_Boot.unity",
            "Assets/_Project/Scenes/Battle/PanicVerification/PanicVerify_Practice.unity",
            "Assets/_Project/Scenes/Battle/PanicVerification/PanicVerify_TBoss.unity",
            "Assets/_Project/Scenes/Battle/PanicVerification/PanicVerify_Kurage.unity",
            "Assets/_Project/Scenes/Battle/PanicVerification/PanicVerify_Submit.unity",
        };

        private const string DefaultOutputFolder = "Build_Windows/PanicVerification";

        // 遊ぶ人が目にする名前なので、何を測っているかが分かる言葉（焦り度など）を使わない
        private const string ExecutableName = "PlayTest";

        private const string WindowsExtension = ".exe";
        private const string MacExtension = ".app";

        // 焦り度の記録を動かす印。このビルドの時だけ付ける（共有の Player Settings には足さない）
        private const string VerificationDefine = "PANIC_VERIFICATION_BUILD";

        // macOS では、カメラを使うコード（表情の推定）が含まれると、使う理由が空のままでは書き出せない。
        // 検証のシーンにその部品は無く、カメラは動かない
        private const string CameraUsageDescription = "このテストではカメラを使いません。";

        [MenuItem("Tools/CreativeAI/Build/焦り度検証用ビルドを書き出す")]
        private static void BuildFromMenu()
        {
            BuildTarget platform = EditorUserBuildSettings.activeBuildTarget;
            if (
                platform != BuildTarget.StandaloneWindows64
                && platform != BuildTarget.StandaloneOSX
            )
            {
                Debug.LogError(
                    $"[PanicVerificationBuild] {platform} には書き出せません。Build Profiles で Windows か macOS に切り替えてください"
                );
                return;
            }

            foreach (string path in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                {
                    Debug.LogError($"[PanicVerificationBuild] シーンが見つかりません: {path}");
                    return;
                }
            }

            PanicSubmissionTarget target = PanicSubmissionTargetWindow.LoadSaved();
            if (
                target == null
                && !EditorUtility.DisplayDialog(
                    "焦り度検証用ビルド",
                    "記録の送信先が設定されていません。\n"
                        + "このまま書き出すと、遊ぶ人に手で提出してもらうビルドになります。",
                    "このまま書き出す",
                    "やめる"
                )
            )
                return;

            string folder = EditorUtility.SaveFolderPanel(
                $"焦り度検証用ビルドの書き出し先（{(platform == BuildTarget.StandaloneOSX ? "macOS" : "Windows")}）",
                DefaultOutputFolder,
                ""
            );
            if (string.IsNullOrEmpty(folder))
                return;

            string extension =
                platform == BuildTarget.StandaloneOSX ? MacExtension : WindowsExtension;
            Build(Path.Combine(folder, ExecutableName + extension), platform, target);
        }

        private static void Build(
            string executablePath,
            BuildTarget platform,
            PanicSubmissionTarget target
        )
        {
            // 同じ場所へ前に書き出した時の送信先が残らないようにする
            foreach (string old in FindSubmissionTargets(executablePath))
                File.Delete(old);

            var options = new BuildPlayerOptions
            {
                scenes = ScenePaths,
                locationPathName = executablePath,
                target = platform,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { VerificationDefine },
            };

            BuildSummary summary;
            string originalCameraUsage = PlayerSettings.macOS.cameraUsageDescription;
            PanicSubmissionTargetEmbedder.IsEnabled = target != null;
            try
            {
                // 共有の Player Settings を変えないよう、書き出しの間だけ入れる
                PlayerSettings.macOS.cameraUsageDescription = CameraUsageDescription;
                summary = BuildPipeline.BuildPlayer(options).summary;
            }
            finally
            {
                PanicSubmissionTargetEmbedder.IsEnabled = false;
                RestoreCameraUsageDescription(originalCameraUsage);
            }

            if (summary.result == BuildResult.Succeeded)
            {
                if (target != null && FindSubmissionTargets(executablePath).Length == 0)
                    Debug.LogError(
                        "[PanicVerificationBuild] 記録の送信先がビルドに入っていません。このビルドは配らないでください"
                    );
                WarnIfLogsRemain(executablePath);
                Debug.Log(
                    $"[PanicVerificationBuild] 書き出しました: {executablePath}({summary.totalSize / (1024 * 1024)} MB)"
                );
                EditorUtility.RevealInFinder(executablePath);
            }
            else
            {
                Debug.LogError(
                    $"[PanicVerificationBuild] 失敗しました: {summary.result}(エラー {summary.totalErrors} 件)"
                );
                // 失敗しても途中までのファイルが残り、書き出せたように見えるので、必ず気付けるようにする
                EditorUtility.DisplayDialog(
                    "焦り度検証用ビルド",
                    "書き出しに失敗しました。書き出し先に残ったファイルは途中までの物なので、配らないでください。\n"
                        + "原因は Console の赤いエラーに出ています。",
                    "OK"
                );
            }
        }

        // 書き出しの途中で Player Settings がファイルに保存されるので、値を戻した後にファイルも保存し直す
        private static void RestoreCameraUsageDescription(string original)
        {
            PlayerSettings.macOS.cameraUsageDescription = original;
            // SaveAssetIfDirty では ProjectSettings のファイルに書かれない
            AssetDatabase.SaveAssets();
        }

        // 書き出したビルドの中の、送信先のファイル。StreamingAssets の場所は OS で違うので、名前で探す
        private static string[] FindSubmissionTargets(string executablePath)
        {
            string contents =
                Path.GetExtension(executablePath) == MacExtension
                    ? executablePath
                    : Path.Combine(
                        Path.GetDirectoryName(executablePath),
                        Path.GetFileNameWithoutExtension(executablePath) + "_Data"
                    );
            return Directory.Exists(contents)
                ? Directory.GetFiles(
                    contents,
                    PanicSubmissionTarget.FileName,
                    SearchOption.AllDirectories
                )
                : new string[0];
        }

        // 自分で試した記録が残ったまま配ると、全員が同じ参加者 ID になり、その記録も一緒に送られてしまう
        private static void WarnIfLogsRemain(string executablePath)
        {
            string logs = Path.Combine(
                Path.GetDirectoryName(executablePath),
                PanicLogLocation.BuildFolderName
            );
            if (!Directory.Exists(logs))
                return;

            EditorUtility.DisplayDialog(
                "焦り度検証用ビルド",
                "書き出し先に、前に遊んだ記録が残っています。配る前にこのフォルダを消してください。\n\n"
                    + logs,
                "OK"
            );
        }
    }
}
