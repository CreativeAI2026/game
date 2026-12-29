using System.Collections.Generic;
using CreativeAI.EditorTools;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// イベントの手順から、カメラ固定の場面ごとに人物の置き場所を求める処理の検証。
    /// </summary>
    public sealed class EventStagingSimulatorTests
    {
        private static readonly Dictionary<string, (Vector3 position, float yaw)> Points = new()
        {
            ["aoi_a"] = (new Vector3(0f, 0f, 0f), 90f),
            ["sumire_a"] = (new Vector3(3f, 0f, 0f), 270f),
            ["gram_a"] = (new Vector3(1f, 0f, 4f), 180f),
            ["gram_b"] = (new Vector3(1f, 0f, 8f), 180f),
        };

        private static (Vector3 position, float yaw)? Resolve(string id) =>
            Points.TryGetValue(id, out var p) ? p : null;

        private static EventStep Cmd(string command, string arg = null) =>
            EventStep.Command(command, arg);

        private static EventStep Say(string portrait) => EventStep.Line(null, portrait, "…");

        [Test]
        public void Run_PlacesActorsAtPointsWhenCameraIsFixed()
        {
            var steps = new[]
            {
                Cmd("player.moveTo", "aoi_a"),
                Cmd("character.appearAt", "Sumire:sumire_a"),
                Cmd("camera.fix", "shot_1"),
                Say("aoi_normal"),
                Say("sumire_smile"),
                Say("sumire_normal"),
            };

            var moments = EventStagingSimulator.Run(steps, Resolve);

            Assert.That(moments, Has.Count.EqualTo(1));
            Assert.That(moments[0].ShotId, Is.EqualTo("shot_1"));
            Assert.That(
                moments[0].Actors[EventStagingSimulator.Player].Position,
                Is.EqualTo(Vector3.zero)
            );
            Assert.That(moments[0].Actors["Sumire"].Yaw, Is.EqualTo(270f));
            Assert.That(moments[0].Speakers, Is.EqualTo(new[] { "aoi", "sumire" }));
        }

        [Test]
        public void Run_ActorMovesWhileFixed_SplitsIntoParts()
        {
            var steps = new[]
            {
                Cmd("player.moveTo", "aoi_a"),
                Cmd("character.appearAt", "Gramophone:gram_b"),
                Cmd("camera.fix", "shot_1"),
                Say("aoi_normal"),
                Cmd("character.moveTo", "Gramophone:gram_a"),
                Say("tikuonki_normal"),
            };

            var moments = EventStagingSimulator.Run(steps, Resolve);

            Assert.That(moments, Has.Count.EqualTo(2));
            Assert.That(moments[1].Part, Is.EqualTo(2));
            Assert.That(
                moments[0].Actors["Gramophone"].Position,
                Is.EqualTo(Points["gram_b"].position)
            );
            Assert.That(
                moments[1].Actors["Gramophone"].Position,
                Is.EqualTo(Points["gram_a"].position)
            );
        }

        [Test]
        public void Run_HideAndPlay_UpdateActors()
        {
            var steps = new[]
            {
                Cmd("player.moveTo", "aoi_a"),
                Cmd("character.appearAt", "Sumire:sumire_a"),
                Cmd("character.play", "Sumire:ParentNode|怯える"),
                Cmd("camera.fix", "shot_1"),
                Say("sumire_fear"),
                Cmd("character.hide", "Sumire"),
                Cmd("camera.fix", "shot_2"),
                Say("aoi_normal"),
            };

            var moments = EventStagingSimulator.Run(steps, Resolve);

            Assert.That(moments[0].Actors["Sumire"].State, Is.EqualTo("ParentNode|怯える"));
            Assert.That(moments[1].Actors.ContainsKey("Sumire"), Is.False);
        }

        [Test]
        public void Run_PlayerGuard_PosesThePlayerInGuardUntilItEnds()
        {
            var steps = new[]
            {
                Cmd("player.moveTo", "aoi_a"),
                Cmd("player.guard", ""),
                Cmd("camera.fix", "shot_1"),
                Say("aoi_anger"),
                Cmd("player.guardEnd", ""),
                Say("aoi_normal"),
            };

            var moments = EventStagingSimulator.Run(steps, Resolve);

            Assert.That(moments, Has.Count.EqualTo(2));
            Assert.That(moments[0].Actors["Player"].State, Is.EqualTo("Guard"));
            Assert.That(moments[1].Actors["Player"].State, Is.Null);
        }

        [Test]
        public void Run_PlayerReady_PosesThePlayerWithTheSwordUntilItEnds()
        {
            var steps = new[]
            {
                Cmd("player.moveTo", "aoi_a"),
                Cmd("player.ready", ""),
                Cmd("camera.fix", "shot_1"),
                Say("aoi_anger"),
                Cmd("player.readyEnd", ""),
                Say("aoi_normal"),
            };

            var moments = EventStagingSimulator.Run(steps, Resolve);

            Assert.That(moments, Has.Count.EqualTo(2));
            Assert.That(moments[0].Actors["Player"].State, Is.EqualTo("SwordReady"));
            Assert.That(moments[1].Actors["Player"].State, Is.Null);
        }

        [Test]
        public void Run_MotionChangesWhileFixed_SplitsIntoParts()
        {
            var steps = new[]
            {
                Cmd("character.appearAt", "Sumire:sumire_a"),
                Cmd("camera.fix", "shot_1"),
                Say("sumire_fear"),
                Cmd("character.play", "Sumire:ParentNode|うずくまる"),
                Say("sumire_fear"),
            };

            var moments = EventStagingSimulator.Run(steps, Resolve);

            Assert.That(moments, Has.Count.EqualTo(2));
            Assert.That(moments[0].Actors["Sumire"].State, Is.Null);
            Assert.That(moments[1].Actors["Sumire"].State, Is.EqualTo("ParentNode|うずくまる"));
        }

        [Test]
        public void Run_LinesAfterRelease_AreNotCounted()
        {
            var steps = new[]
            {
                Cmd("camera.fix", "shot_1"),
                Say("aoi_normal"),
                Cmd("camera.release"),
                Say("sumire_normal"),
            };

            var moments = EventStagingSimulator.Run(steps, Resolve);

            Assert.That(moments, Has.Count.EqualTo(1));
            Assert.That(moments[0].Speakers, Is.EqualTo(new[] { "aoi" }));
        }

        [Test]
        public void Run_WithPortraitSides_CollectsPortraitsShownInEachMoment()
        {
            // 台詞で話す人の側に出て反対側は残り、地の文で両方消える。消す command でもその側が消える。
            var steps = new[]
            {
                Cmd("camera.fix", "shot_1"),
                Say("aoi_normal"),
                Say("sumire_smile"),
                Cmd("camera.fix", "shot_2"),
                EventStep.Line(null, null, "地の文"),
                Say("haribote_normal"),
                Cmd("camera.fix", "shot_3"),
                Cmd("portrait.right.hide"),
                Say("aoi_smile"),
            };

            var moments = EventStagingSimulator.Run(
                steps,
                Resolve,
                isLeftPortrait: key => key.StartsWith("aoi")
            );

            Assert.That(
                moments[0].Portraits,
                Is.EquivalentTo(new[] { "aoi_normal", "sumire_smile" })
            );
            Assert.That(moments[1].Portraits, Is.EquivalentTo(new[] { "haribote_normal" }));
            Assert.That(moments[2].Portraits, Is.EquivalentTo(new[] { "aoi_smile" }));
        }

        [Test]
        public void Run_InitialActors_AreIncluded()
        {
            var initial = new Dictionary<string, StagedActor>
            {
                ["Gramophone_15"] = new(new Vector3(5f, 0f, 5f), 135f),
            };
            var steps = new[] { Cmd("camera.fix", "shot_1"), Say("tikuonki_normal") };

            var moments = EventStagingSimulator.Run(steps, Resolve, initial);

            Assert.That(moments[0].Actors.ContainsKey("Gramophone_15"), Is.True);
        }
    }
}
