using System.Collections.Generic;
using System.Linq;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// <c>Field_Area01_Events</c> に置いたイベントの配置ミスの検証。
    /// 付け忘れ・Is Trigger の入れ忘れは、どれもエラーが出ないまま発火しないだけになる。
    /// 発火のしかた自体は EventTriggerTests が見る。ここは「シーンに正しく置けているか」だけを見る。
    /// 鍵扉の解錠イベントは扉のある Field_Area01 の DoorInteractor から、話しかけて始めるイベントはボスシーンの EventInteractor から数える。
    /// 本物のシーンを開く(作業中のシーンは触らず、このテストが開いたものだけ最後に閉じる)。
    /// </summary>
    public class EventPlacementTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Field/Field_Area01_Events.unity";
        private const string DataDir = "Assets/_Project/Features/Event/Data";

        // 鍵扉(DoorInteractor の解錠・ブロックイベント)は扉のある本体のシーンに置く。
        private const string DoorScenePath = "Assets/_Project/Scenes/Field/Field_Area01.unity";

        // 人物に話しかけて始めるイベント(EventInteractor)は、人物を置いたボスシーンに置く。
        private const string BossScenePath =
            "Assets/_Project/Scenes/Field/Field_Area01_Bosses.unity";

        private Scene _scene;
        private bool _openedByTest;
        private Scene _doorScene;
        private bool _doorSceneOpenedByTest;
        private Scene _bossScene;
        private bool _bossSceneOpenedByTest;
        private List<EventTrigger> _triggers;
        private List<EventDefinition> _events;
        private List<EventDefinition> _doorEvents;
        private List<EventDefinition> _interactEvents;

        private static Scene OpenOrGet(string path, out bool openedByTest)
        {
            var scene = SceneManager.GetSceneByPath(path);
            openedByTest = !scene.isLoaded;
            return scene.isLoaded
                ? scene
                : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _scene = OpenOrGet(ScenePath, out _openedByTest);
            _doorScene = OpenOrGet(DoorScenePath, out _doorSceneOpenedByTest);
            _bossScene = OpenOrGet(BossScenePath, out _bossSceneOpenedByTest);

            _interactEvents = _bossScene
                .GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<EventInteractor>(true))
                .Select(interactor =>
                    new SerializedObject(interactor).FindProperty("_event").objectReferenceValue
                    as EventDefinition
                )
                .Where(e => e != null)
                .ToList();

            _doorEvents = _doorScene
                .GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<DoorInteractor>(true))
                .SelectMany(door =>
                {
                    var serialized = new SerializedObject(door);
                    return new[] { "_unlockEvent", "_lockedEvent", "_blockEvent" }.Select(field =>
                    {
                        var property = serialized.FindProperty(field);
                        Assert.IsNotNull(property, $"DoorInteractor に {field} がありません。");
                        return property.objectReferenceValue as EventDefinition;
                    });
                })
                .Where(e => e != null)
                .ToList();

            _triggers = _scene
                .GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<EventTrigger>(true))
                .ToList();

            _events = AssetDatabase
                .FindAssets("t:EventDefinition", new[] { DataDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<EventDefinition>)
                .Where(e => e != null)
                .OrderBy(e => e.Id)
                .ToList();
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            if (_openedByTest && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
            if (_doorSceneOpenedByTest && _doorScene.isLoaded)
                EditorSceneManager.CloseScene(_doorScene, true);
            if (_bossSceneOpenedByTest && _bossScene.isLoaded)
                EditorSceneManager.CloseScene(_bossScene, true);
        }

        private static SerializedObject Serialize(EventTrigger trigger) => new(trigger);

        private static EventDefinition EventOf(EventTrigger trigger) =>
            Serialize(trigger).FindProperty("_event").objectReferenceValue as EventDefinition;

        [Test]
        public void EventAssets_AreFound()
        {
            Assert.That(_events, Is.Not.Empty, $"{DataDir} にイベントの .asset がありません。");
        }

        [Test]
        public void EveryEventAsset_HasATriggerInTheScene()
        {
            // 入ると発火するもの(EventTrigger)のほか、扉の解錠イベント・話しかけて始めるイベント(EventInteractor)として置いたものも「置いた」に数える。
            var placed = new HashSet<EventDefinition>(_triggers.Select(EventOf));
            placed.UnionWith(_doorEvents);
            placed.UnionWith(_interactEvents);
            var missing = _events.Where(e => !placed.Contains(e)).Select(e => e.Id).ToList();

            Assert.That(
                missing,
                Is.Empty,
                "シーンに置かれていないイベント: " + string.Join(", ", missing)
            );
        }

        [Test]
        public void EveryTrigger_HasAnEventAssigned()
        {
            var empty = _triggers.Where(t => EventOf(t) == null).Select(t => t.name).ToList();

            Assert.That(
                empty,
                Is.Empty,
                "Event 欄が空(Missing 含む)のトリガー: " + string.Join(", ", empty)
            );
        }

        [Test]
        public void EveryTrigger_ColliderIsTrigger()
        {
            var solid = _triggers
                .Where(t =>
                {
                    var col = t.GetComponent<Collider>();
                    return col == null || !col.isTrigger;
                })
                .Select(t => t.name)
                .ToList();

            Assert.That(
                solid,
                Is.Empty,
                "Collider が無い、または Is Trigger がオフのトリガー(壁になって発火しない): "
                    + string.Join(", ", solid)
            );
        }

        [Test]
        public void EveryTrigger_PlayerTagExists()
        {
            var bad = new List<string>();
            foreach (var t in _triggers)
            {
                var tag = Serialize(t).FindProperty("_playerTag").stringValue;
                if (
                    string.IsNullOrEmpty(tag)
                    || !UnityEditorInternal.InternalEditorUtility.tags.Contains(tag)
                )
                    bad.Add($"{t.name}(tag='{tag}')");
            }

            Assert.That(
                bad,
                Is.Empty,
                "Player タグが空、またはプロジェクトに無いタグのトリガー: " + string.Join(", ", bad)
            );
        }

        [Test]
        public void EveryTrigger_IsUnderTheEventsRoot()
        {
            var stray = _triggers
                .Where(t => t.transform.root.name != "Events")
                .Select(t => t.name)
                .ToList();

            Assert.That(
                stray,
                Is.Empty,
                "Events の外に置かれたトリガー(手順書は Events の子に置く): "
                    + string.Join(", ", stray)
            );
        }
    }
}
