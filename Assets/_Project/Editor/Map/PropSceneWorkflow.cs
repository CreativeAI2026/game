#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// 小物を複数人で同時に置くための段取り。マップ(<see cref="MapLayoutBuilder"/> の生成物)は触らず、各担当は
    /// 自分の小物シーンだけを Additive で重ねて編集する(同じ .unity を触らないので git 競合が起きない)。
    /// 手順: `雛形を作成` → `実行時に重ねる設定`(<see cref="PropSceneSetup"/>) → `1F を開く` → 置いて保存。
    /// 本棟と研究棟は同じマップシーンに入っているが、小物シーンは建物 × 階で分ける。
    /// 競合が復活するので1枚に畳む手段は置かない。マップがずれても `Rebuild Field_Area01` は `Map` ルートだけ作り直す。
    /// </summary>
    public static class PropSceneWorkflow
    {
        const string SceneDir = "Assets/_Project/Scenes/Field";
        const string Prefix = "Field_Area01_Props_";

        // 柱の区切り。小物を置くときの目安になるので、ほかの区切りを開くときも参照用に重ねる。
        const string PillarsPart = "Pillars";

        // 小物シーンの区切り(シーン名・ルート名に入るキー)。本棟は作成済みのシーン名を変えないよう建物名を付けない。
        // 柱は小物・マップとは担当が別なので、階で分けず1枚の区切りにする(同じ .unity を触らないため)。
        // ここに載せると雛形・Build Settings 登録・実行時の重ね読み・当たり付け・NavMesh ベイクの対象にまとめて入る。
        public static readonly string[] Parts =
        {
            "1F",
            "2F",
            "3F",
            "4F",
            "5F",
            "Lab_1F",
            "Lab_2F",
            "Lab_3F",
            PillarsPart,
        };

        public static string SceneName(string part) => $"{Prefix}{part}";

        public static string ScenePath(string part) => $"{SceneDir}/{SceneName(part)}.unity";

        static string RootName(string part) => $"Props_{part}";

        // ------------------------------------------------------------------ 雛形

        [MenuItem("Tools/CreativeAI/Map/小物シーン/雛形を作成(未作成のぶんだけ)")]
        public static void CreateMissingScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            // 名前の付いていない(未保存の)シーンが開いていると Additive で新規シーンを作れない。
            // Editor を開いた直後やバッチ実行がこれに当たるので、先にマップシーンを開く。
            if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
                EditorSceneManager.OpenScene(MapLayoutBuilder.MapScenePath, OpenSceneMode.Single);

            var created = 0;
            foreach (var part in Parts)
            {
                var path = ScenePath(part);
                if (File.Exists(path))
                    continue;

                // 空シーンを Additive で作り、ルートを1つだけ入れて保存する。
                // (Additive にしないと、いま開いているシーンを閉じてしまう)
                var scene = EditorSceneManager.NewScene(
                    NewSceneSetup.EmptyScene,
                    NewSceneMode.Additive
                );
                var root = new GameObject(RootName(part));
                SceneManager.MoveGameObjectToScene(root, scene); // 新規 GO はアクティブなシーンに入るため
                Directory.CreateDirectory(SceneDir);
                EditorSceneManager.SaveScene(scene, path);
                EditorSceneManager.CloseScene(scene, true);
                created++;
            }

            AssetDatabase.Refresh();
            Debug.Log(
                created == 0
                    ? "[PropScene] 小物シーンはすべて作成済みです。"
                    : $"[PropScene] 小物シーンを {created} 枚作成しました({SceneDir}/{Prefix}*.unity)。"
            );
        }

        // ------------------------------------------------------------------ 開く

        [MenuItem("Tools/CreativeAI/Map/小物シーン/1F を開く")]
        public static void Open1F() => OpenForWork("1F");

        [MenuItem("Tools/CreativeAI/Map/小物シーン/2F を開く")]
        public static void Open2F() => OpenForWork("2F");

        [MenuItem("Tools/CreativeAI/Map/小物シーン/3F を開く")]
        public static void Open3F() => OpenForWork("3F");

        [MenuItem("Tools/CreativeAI/Map/小物シーン/4F を開く")]
        public static void Open4F() => OpenForWork("4F");

        [MenuItem("Tools/CreativeAI/Map/小物シーン/5F を開く")]
        public static void Open5F() => OpenForWork("5F");

        [MenuItem("Tools/CreativeAI/Map/小物シーン/研究棟/1F を開く")]
        public static void OpenLab1F() => OpenForWork("Lab_1F");

        [MenuItem("Tools/CreativeAI/Map/小物シーン/研究棟/2F を開く")]
        public static void OpenLab2F() => OpenForWork("Lab_2F");

        [MenuItem("Tools/CreativeAI/Map/小物シーン/研究棟/3F を開く")]
        public static void OpenLab3F() => OpenForWork("Lab_3F");

        [MenuItem("Tools/CreativeAI/Map/小物シーン/柱を開く")]
        public static void OpenPillars() => OpenForWork(PillarsPart);

        /// <summary>
        /// マップ + 指定した区切りの小物シーンを開き、小物シーンをアクティブにする(しないと小物がマップ側に入る)。
        /// `Map` ルートはピッキング無効にして壁や床を掴めないようにする。
        /// 柱以外の区切りでは柱シーンも重ね、掴めないようにして見るだけにする。
        /// </summary>
        public static void OpenForWork(string part)
        {
            var propPath = ScenePath(part);
            if (!File.Exists(propPath))
            {
                Debug.LogError(
                    $"[PropScene] {propPath} がありません。先に「雛形を作成」を実行してください。"
                );
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var map = EditorSceneManager.OpenScene(
                MapLayoutBuilder.MapScenePath,
                OpenSceneMode.Single
            );
            var props = EditorSceneManager.OpenScene(propPath, OpenSceneMode.Additive);
            EditorSceneManager.SetActiveScene(props);
            LockMap(map);
            var showsPillars = part != PillarsPart && OpenPillarsForReference();

            Debug.Log(
                $"[PropScene] {part} の小物シーンを開きました。\n"
                    + $"・新しく置いたものは「{props.name}」に入ります(アクティブ)。\n"
                    + "・マップは掴めないようにしてあります(Hierarchy の手のアイコンで解除可)。\n"
                    + (
                        showsPillars
                            ? "・柱は目安として重ねてあり、掴めないようにしてあります(触らないでください)。\n"
                            : ""
                    )
                    + "・天井は Scene ビューで隠してあります(Hierarchy の目のアイコンで表示可)。\n"
                    + "・保存(Ctrl+S)すると、変更したシーンだけが保存されます。"
            );
        }

        /// <summary>
        /// 柱シーンを Additive で重ね、Scene ビューで掴めないようにする。柱シーンがなければ何もしない。
        /// </summary>
        static bool OpenPillarsForReference()
        {
            var path = ScenePath(PillarsPart);
            if (!File.Exists(path))
                return false;
            var pillars = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            foreach (var root in pillars.GetRootGameObjects())
                SceneVisibilityManager.instance.DisablePicking(root, true);
            return true;
        }

        /// <summary>
        /// マップを Scene ビューで選択できなくし(誤ドラッグ防止)、天井を隠す(上から見下ろして置けるように)。
        /// どちらも各自の Library に残る表示設定で、シーンには保存されない。
        /// </summary>
        static void LockMap(Scene map)
        {
            var root = map.GetRootGameObjects()
                .FirstOrDefault(g => g.name == MapLayoutBuilder.MapRoot);
            if (root == null)
                return;
            SceneVisibilityManager.instance.DisablePicking(root, true);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == MapLayoutBuilder.CeilingGroup)
                    SceneVisibilityManager.instance.Hide(t.gameObject, true);
        }
    }
}
#endif
