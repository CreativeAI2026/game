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
    /// 扉のイベントは同じシーンの DoorEvents から(指す扉が Field_Area01 にあることも見る)、話しかけて始めるイベントはボスシーンの EventInteractor から数える。
    /// 本物のシーンを開く(作業中のシーンは触らず、このテストが開いたものだけ最後に閉じる)。
    /// </summary>
    public class EventPlacementTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Field/Field_Area01_Events.unity";
        private const string DataDir = "Assets/_Project/Features/Event/Data";

        // 扉(DoorInteractor)は本体のシーンにある。DoorEvents が指す扉がそこにあるかを見る。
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
        private List<DoorEvents> _doorEvents;
        private HashSet<string> _doorPaths;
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

            // 話しかけるイベントはボスシーン、調べて始まる場所(調合機の部屋など)のイベントはイベントシーンに置く。
            _interactEvents = _bossScene
                .GetRootGameObjects()
                .Concat(_scene.GetRootGameObjects())
                .SelectMany(root => root.GetComponentsInChildren<EventInteractor>(true))
                .Select(interactor =>
                    new SerializedObject(interactor).FindProperty("_event").objectReferenceValue
                    as EventDefinition
                )
                .Where(e => e != null)
                .ToList();

            _doorEvents = _scene
                .GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<DoorEvents>(true))
                .ToList();

            _doorPaths = new HashSet<string>(
                _doorScene
                    .GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<DoorInteractor>(true))
                    .Select(door => DoorInteractor.PathOf(door.transform))
            );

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
            placed.UnionWith(
                _doorEvents
                    .SelectMany(d => new[] { d.UnlockEvent, d.LockedEvent, d.BlockEvent })
                    .Where(e => e != null)
            );
            placed.UnionWith(_interactEvents);
            var missing = _events.Where(e => !placed.Contains(e)).Select(e => e.Id).ToList();

            Assert.That(
                missing,
                Is.Empty,
                "シーンに置かれていないイベント: " + string.Join(", ", missing)
            );
        }

        [Test]
        public void EveryDoorEvents_PointsToADoorInTheDoorScene()
        {
            // 図で扉を動かす(行・列が変わる)と扉の名前が変わり、イベントがどの扉にも付かなくなる
            var lost = _doorEvents
                .Where(d => !_doorPaths.Contains(d.Door ?? ""))
                .Select(d => $"{d.name}(扉='{d.Door}')")
                .ToList();

            Assert.That(
                lost,
                Is.Empty,
                "Field_Area01 に無い扉を指している DoorEvents: " + string.Join(", ", lost)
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
        public void EveryInteractTrigger_HasAnInteractorForTheSameEvent()
        {
            // EventTrigger は interact のイベントを発火しない。ピン出し用に置くなら、同じ場所に EventInteractor が要る。
            var orphan = _triggers
                .Where(t => EventOf(t) is { Activation: EventActivation.Interact })
                .Where(t =>
                    !t.TryGetComponent(out EventInteractor interactor)
                    || new SerializedObject(interactor).FindProperty("_event").objectReferenceValue
                        != EventOf(t)
                )
                .Select(t => t.name)
                .ToList();

            Assert.That(
                orphan,
                Is.Empty,
                "調べても始まらないトリガー(EventInteractor が無いか、別のイベント): "
                    + string.Join(", ", orphan)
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
