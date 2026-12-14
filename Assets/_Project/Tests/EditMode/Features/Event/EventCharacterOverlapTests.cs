using System.Collections.Generic;
using System.Linq;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 同じ人物が、同時に 2 人以上表示されないことの検証。
    /// ボスシーンに置いた人物について、進行度・ルート・再生中のイベントのすべての組み合わせで、同じ人物が重ならないかを見る。
    /// 重なる組み合わせがあれば、どの人物がどの条件で重なるかを一覧で出す。
    /// 本物のシーンを開く(作業中のシーンは触らず、このテストが開いたものだけ最後に閉じる)。
    /// </summary>
    public sealed class EventCharacterOverlapTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Field/Field_Area01_Bosses.unity";
        private const string DataDir = "Assets/_Project/Features/Event/Data";

        // 進行度は、最後のイベントの先まで見る。ルートは、フラグ無し・same・notsame。
        private const int MaxProgress = 30;
        private static readonly string[] Routes = { "", "same", "notsame" };

        private Scene _scene;
        private bool _openedByTest;
        private List<EventCharacterPresence> _presences;
        private List<string> _playingEventIds;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _openedByTest = !_scene.isLoaded;
            if (_openedByTest)
                _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

            _presences = _scene
                .GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<EventCharacterPresence>(true))
                .ToList();

            // 再生中のイベントは「無し」と、全イベントのそれぞれ
            _playingEventIds = AssetDatabase
                .FindAssets("t:EventDefinition", new[] { DataDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<EventDefinition>)
                .Where(e => e != null)
                .Select(e => e.Id)
                .Prepend(null)
                .ToList();
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            if (_openedByTest && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
        }

        [Test]
        public void EveryPresence_HasACharacterId()
        {
            var empty = _presences
                .Where(p => string.IsNullOrEmpty(p.CharacterId))
                .Select(p => p.name)
                .ToList();

            Assert.That(
                _presences,
                Is.Not.Empty,
                $"{ScenePath} に EventCharacterPresence が見つからない"
            );
            Assert.That(
                empty,
                Is.Empty,
                "人物の名前(Character Id)が空の人物(同時に 2 人出る検査から漏れる): "
                    + string.Join(", ", empty)
            );
        }

        [Test]
        public void NoCharacterAppearsTwiceAtTheSameTime()
        {
            // 重なった組み合わせを、人物と重なった 2 つの名前ごとに 1 件だけ(最初に見つかった条件で)記録する
            var overlaps = new Dictionary<string, string>();
            foreach (var route in Routes)
            foreach (var playing in _playingEventIds)
                for (var progressValue = 0; progressValue <= MaxProgress; progressValue++)
                {
                    var progress = new ProgressManager();
                    progress.LoadState(
                        progressValue,
                        route == ""
                            ? new Dictionary<string, string>()
                            : new Dictionary<string, string> { { "hero_choice", route } }
                    );

                    var shown = _presences
                        .Where(p => !string.IsNullOrEmpty(p.CharacterId))
                        .Where(p => p.IsVisibleAt(progress, playing))
                        .GroupBy(p => p.CharacterId);
                    foreach (var group in shown.Where(g => g.Count() > 1))
                    {
                        var names = string.Join(" と ", group.Select(p => p.name).OrderBy(n => n));
                        var key = $"{group.Key}: {names}";
                        if (!overlaps.ContainsKey(key))
                            overlaps[key] =
                                $"進行度 {progressValue}、ルート '{route}'、再生中 '{playing}'";
                    }
                }

            Assert.That(
                overlaps,
                Is.Empty,
                "同じ人物が同時に 2 人以上表示される組み合わせ:\n"
                    + string.Join("\n", overlaps.Select(o => $"{o.Key}(例: {o.Value})"))
            );
        }
    }
}
