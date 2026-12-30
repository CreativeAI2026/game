using System.Collections.Generic;
using System.IO;
using System.Linq;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// TBossDemo と MidBossDemo(と、それらが実行時に重ねる小物などのシーン)を入れた「ボス体験用ビルド」を書き出す。
    /// シーン一覧はここで持ち、共有の Build Settings(他の人のフィールドのシーンが並ぶ・CI もこれでビルドする)には触れない。
    /// 開発ビルドにはしない(開発ビルドだと焦り度の CSV 記録やクラゲのデバッグ操作が動き出すため)。
    /// ビルド中だけ <see cref="BossDemoPlaytestSceneStripper"/> がデバッグ用の部品をシーンから外す。
    /// </summary>
    public static class BossDemoPlaytestBuild
    {
        // 先頭のシーンが起動時のシーンになる。
        private static readonly string[] ScenePaths =
        {
            "Assets/_Project/Scenes/Battle/TBossDemo.unity",
            "Assets/_Project/Scenes/Battle/MidBossDemo.unity",
        };

        private const string DefaultOutputFolder = "Build_Windows/BossDemoPlaytest";
        private const string ExecutableName = "BossDemo.exe";

        /// <summary>このビルドの最中か。<see cref="BossDemoPlaytestSceneStripper"/> が他のビルドで部品を外さないために見る。</summary>
        internal static bool IsBuilding { get; private set; }

        [MenuItem("Tools/CreativeAI/Build/ボス体験用ビルドを書き出す")]
        private static void BuildFromMenu()
        {
            foreach (string path in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                {
                    Debug.LogError($"[BossDemoPlaytestBuild] シーンが見つかりません: {path}");
                    return;
                }
            }

            string folder = EditorUtility.SaveFolderPanel(
                "ボス体験用ビルドの書き出し先",
                DefaultOutputFolder,
                ""
            );
            if (string.IsNullOrEmpty(folder))
                return;

            Build(Path.Combine(folder, ExecutableName));
        }

        private static void Build(string executablePath)
        {
            string[] scenes = WithAdditiveScenes(ScenePaths);
            if (scenes == null)
                return;

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = executablePath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };

            BuildReport report;
            IsBuilding = true;
            try
            {
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                IsBuilding = false;
            }

            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log(
                    $"[BossDemoPlaytestBuild] 書き出しました: {executablePath}({summary.totalSize / (1024 * 1024)} MB)"
                );
                EditorUtility.RevealInFinder(executablePath);
            }
            else
            {
                Debug.LogError(
                    $"[BossDemoPlaytestBuild] 失敗しました: {summary.result}(エラー {summary.totalErrors} 件)"
                );
            }
        }

        /// <summary>
        /// 各シーンの <see cref="AdditiveScenes"/> が実行時に重ねるシーン(小物など)を後ろに足す。
        /// ビルドに入っていないシーンは実行時に読めず黙って出なくなるため、一覧を手で保守せずシーンから集める。
        /// 重ねるシーンが見つからなければ null を返す(欠けたビルドを書き出さない)。
        /// </summary>
        private static string[] WithAdditiveScenes(string[] mainScenes)
        {
            var result = new List<string>(mainScenes);
            foreach (string mainPath in mainScenes)
            {
                foreach (string name in AdditiveSceneNamesIn(mainPath))
                {
                    string path = FindScenePath(name);
                    if (path == null)
                    {
                        Debug.LogError(
                            $"[BossDemoPlaytestBuild] {mainPath} が重ねるシーン '{name}' が見つかりません"
                        );
                        return null;
                    }
                    if (!result.Contains(path))
                        result.Add(path);
                }
            }
            return result.ToArray();
        }

        // 開いていなければ一時的に重ねて開いて読み、読み終えたら閉じる(作業中のシーンには触れない)
        private static List<string> AdditiveSceneNamesIn(string scenePath)
        {
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);

            var names = new List<string>();
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (AdditiveScenes additive in root.GetComponentsInChildren<AdditiveScenes>(true))
                names.AddRange(additive.SceneNames.Where(n => !string.IsNullOrWhiteSpace(n)));

            if (openedHere)
                EditorSceneManager.CloseScene(scene, true);
            return names;
        }

        // AdditiveScenes はシーン名(拡張子なし)で持つので、同じ名前のシーンファイルを探す
        private static string FindScenePath(string sceneName) =>
            AssetDatabase
                .FindAssets($"{sceneName} t:SceneAsset")
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == sceneName);
    }
}
