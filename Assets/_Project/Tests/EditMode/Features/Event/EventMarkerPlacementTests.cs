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
    /// イベントが指す立ち位置とカメラの目印を、シーンに置き忘れていないかの検証。
    /// 目印が無いと、実行時に警告が出るだけで、人物は原点へ・カメラはふだんのまま進んでしまい気付きにくい。
    /// 本物のシーンを開く(作業中のシーンは触らず、このテストが開いたものだけ最後に閉じる)。
    /// </summary>
    public sealed class EventMarkerPlacementTests
    {
        private const string DataDir = "Assets/_Project/Features/Event/Data";

        // 目印を置いているシーン。
        private static readonly string[] ScenePaths =
        {
            "Assets/_Project/Scenes/Field/Field_Area01.unity",
            "Assets/_Project/Scenes/Field/Field_Area01_Events.unity",
            "Assets/_Project/Scenes/Field/Field_Area01_Bosses.unity",
        };

        private readonly List<Scene> _openedScenes = new();
        private HashSet<string> _spawnIds;
        private HashSet<string> _shotIds;
        private List<(string EventId, string Command, string Arg)> _commands;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            var scenes = new List<Scene>();
            foreach (var path in ScenePaths)
            {
                var scene = SceneManager.GetSceneByPath(path);
                if (!scene.isLoaded)
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    _openedScenes.Add(scene);
                }
                scenes.Add(scene);
            }

            var roots = scenes.SelectMany(scene => scene.GetRootGameObjects()).ToList();
            _spawnIds = roots
                .SelectMany(root => root.GetComponentsInChildren<SpawnPoint>(true))
                .Select(point => point.Id)
                .ToHashSet();
            _shotIds = roots
                .SelectMany(root => root.GetComponentsInChildren<EventShotPoint>(true))
                .Select(point => point.Id)
                .ToHashSet();

            _commands = AssetDatabase
                .FindAssets("t:EventDefinition", new[] { DataDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<EventDefinition>)
                .Where(e => e != null)
                .SelectMany(e =>
                    e.Steps.Where(s => s.Kind == StepKind.Command)
                        .Select(s => (e.Id, s.CommandName, s.Arg ?? ""))
                )
                .ToList();
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            foreach (var scene in _openedScenes)
                if (scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
        }

        [Test]
        public void EveryCameraFix_PointsToAShotPointInTheScenes()
        {
            var missing = _commands
                .Where(c => c.Command == EventShotCamera.FixCommand)
                .Select(c => (c.EventId, ShotId: EventShotCamera.ParseFixArg(c.Arg).shotId))
                .Where(c => !_shotIds.Contains(c.ShotId))
                .Select(c => $"{c.EventId}({c.ShotId})")
                .Distinct()
                .ToList();

            Assert.That(
                missing,
                Is.Empty,
                "camera.fix が指す EventShotPoint がシーンに無い: " + string.Join(", ", missing)
            );
        }

        [Test]
        public void EveryMoveTarget_PointsToASpawnPointInTheScenes()
        {
            var missing = _commands
                .Select(c => (c.EventId, PointId: MoveTargetOf(c.Command, c.Arg)))
                .Where(c => c.PointId != null && !_spawnIds.Contains(c.PointId))
                .Select(c => $"{c.EventId}({c.PointId})")
                .Distinct()
                .ToList();

            Assert.That(
                missing,
                Is.Empty,
                "人物を動かす command が指す SpawnPoint がシーンに無い: "
                    + string.Join(", ", missing)
            );
        }

        // 人物を動かす command なら、行き先の SpawnPoint の ID を返す。それ以外は null。
        private static string MoveTargetOf(string command, string arg)
        {
            var parts = arg.Split(EventCharacterCommands.Separator);
            switch (command)
            {
                case EventPlayerMovement.MoveCommand:
                case EventPlayerMovement.WalkCommand:
                case EventPlayerMovement.RunCommand:
                    return arg;
                case EventCharacterCommands.MoveToCommand:
                case EventCharacterCommands.AppearAtCommand:
                    return parts.Length == 2 ? parts[1] : arg;
                case EventCharacterCommands.RiseFromCommand:
                    return parts.Length == 3 ? parts[2] : arg;
                default:
                    return null;
            }
        }
    }
}
