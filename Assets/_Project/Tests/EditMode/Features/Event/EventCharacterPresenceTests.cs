using System.Collections;
using System.Text.RegularExpressions;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// イベントの前後に立たせる人物の出し入れ・移動・向きの検証。
    /// </summary>
    public sealed class EventCharacterPresenceTests
    {
        private readonly TestResidents _residents = new();
        private ProgressManager _progress;
        private GameObject _root;
        private GameObject _model;
        private EventDefinition _hideEvent;
        private EventCharacterPresence _presence;

        [SetUp]
        public void SetUp()
        {
            _progress = _residents.Session().Progress;
            _hideEvent = EventDefinition.Create(
                "10_go",
                null,
                new[] { EventStep.Battle("arena") },
                nextProgress: 11
            );

            _root = new GameObject("Character");
            _model = new GameObject("Model");
            _model.transform.SetParent(_root.transform);
            _presence = _root.AddComponent<EventCharacterPresence>();
            TestReflection.SetField(_presence, "_model", _model);
            TestReflection.SetField(_presence, "_fromProgress", 9);
            TestReflection.SetField(_presence, "_hideOnEvents", new[] { _hideEvent });
        }

        [TearDown]
        public void TearDown()
        {
            TestReflection.Invoke(_presence, "OnDestroy");
            _residents.Clear();
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_hideEvent);
        }

        private bool VisibleAt(int progress)
        {
            _progress.AdvanceTo(progress);
            TestReflection.Invoke(_presence, "Update");
            return _model.activeSelf;
        }

        [TestCase(8, false)]
        [TestCase(9, true)]
        [TestCase(10, true)]
        [TestCase(11, false)]
        public void ShowsFromStartProgressUntilHideEventIsDone(int progress, bool expected)
        {
            Assert.AreEqual(expected, VisibleAt(progress));
        }

        [Test]
        public void HidesWhileHideEventIsPlaying()
        {
            var player = new EventPlayer(_progress, battle: new EndlessEventBattle());
            var playing = player.Play(_hideEvent);
            playing.MoveNext();

            Assert.IsFalse(VisibleAt(10));

            player.Abort();
            Assert.IsTrue(VisibleAt(10), "打ち切ったら、また立たせる");
        }

        // 消す対象のイベントとは関係なく、何かのイベントを再生中にする(command はイベントの再生中にだけ実行される)。
        private EventPlayer StartUnrelatedEvent()
        {
            TestReflection.SetField(_presence, "_hideOnEvents", new EventDefinition[0]);
            var player = new EventPlayer(_progress, battle: new EndlessEventBattle());
            player.Play(_hideEvent).MoveNext();
            return player;
        }

        [Test]
        public void HideAndShowCommandsSwitchTheCharacterByObjectName()
        {
            TestReflection.Invoke(_presence, "Awake");
            StartUnrelatedEvent();
            Assert.IsTrue(VisibleAt(10));

            EventWorldCommands.Run(EventCharacterCommands.HideCommand, _root.name, _progress);
            Assert.IsFalse(_model.activeSelf, "command を実行した時点で消える");
            Assert.IsFalse(VisibleAt(10), "次のフレームでも消えたまま");

            EventWorldCommands.Run(EventCharacterCommands.ShowCommand, _root.name, _progress);
            Assert.IsTrue(_model.activeSelf, "command を実行した時点で出る");
            Assert.IsTrue(VisibleAt(10));
        }

        [Test]
        public void HiddenCharacterComesBackWhenTheEventStopsWithoutShow()
        {
            TestReflection.Invoke(_presence, "Awake");
            var player = StartUnrelatedEvent();

            EventWorldCommands.Run(EventCharacterCommands.HideCommand, _root.name, _progress);
            Assert.IsFalse(VisibleAt(10));

            player.Abort();
            Assert.IsTrue(VisibleAt(10), "イベントが show なしで終わっても、消したままにしない");
        }

        [TestCase("", false)]
        [TestCase("same", true)]
        [TestCase("notsame", false)]
        public void RequiredFlag_ShowsOnlyOnTheMatchingRoute(string heroChoice, bool expected)
        {
            TestReflection.SetField(_presence, "_requiredFlagKey", "hero_choice");
            TestReflection.SetField(_presence, "_requiredFlagValue", "same");
            _progress.SetFlag("hero_choice", heroChoice);

            Assert.AreEqual(expected, VisibleAt(10));
        }

        [Test]
        public void WithoutRequiredFlag_TheRouteDoesNotMatter()
        {
            _progress.SetFlag("hero_choice", "notsame");

            Assert.IsTrue(VisibleAt(10));
        }

        [Test]
        public void HideOnlyAfterEnd_KeepsShowingWhileTheEventPlaysThenHides()
        {
            TestReflection.SetField(_presence, "_hideOnlyAfterEnd", true);
            var player = new EventPlayer(_progress, battle: new EndlessEventBattle());
            player.Play(_hideEvent).MoveNext();

            Assert.IsTrue(VisibleAt(10), "再生中は消さない");
            Assert.IsFalse(VisibleAt(11), "終わって進行度が進んだら消す");
        }

        [Test]
        public void MoveToCommand_PlacesTheCharacterAtTheSpawnPoint()
        {
            TestReflection.Invoke(_presence, "Awake");
            var point = new GameObject("Point", typeof(SpawnPoint));
            TestReflection.SetField(point.GetComponent<SpawnPoint>(), "_id", "p1");
            point.transform.SetPositionAndRotation(
                new Vector3(1f, 2f, 3f),
                Quaternion.Euler(0f, 90f, 0f)
            );

            EventWorldCommands.Run(
                EventCharacterCommands.MoveToCommand,
                _root.name + EventCharacterCommands.Separator + "p1",
                _progress
            );
            var moved = _root.transform;
            Object.DestroyImmediate(point);

            Assert.AreEqual(new Vector3(1f, 2f, 3f), moved.position);
            Assert.AreEqual(90f, moved.eulerAngles.y, 0.01f);
        }

        [Test]
        public void MoveToCommand_WithUnknownSpawnPoint_LeavesTheCharacterWhereItIs()
        {
            TestReflection.Invoke(_presence, "Awake");
            _root.transform.position = new Vector3(5f, 0f, 5f);

            LogAssert.Expect(LogType.Warning, new Regex("SpawnPoint"));
            EventWorldCommands.Run(
                EventCharacterCommands.MoveToCommand,
                _root.name + EventCharacterCommands.Separator + "nowhere",
                _progress
            );

            Assert.AreEqual(new Vector3(5f, 0f, 5f), _root.transform.position);
        }

        [Test]
        public void MovedFromProgress_MovesTheCharacterToThePointAndBack()
        {
            TestReflection.Invoke(_presence, "Awake");
            var point = new GameObject("Point");
            point.transform.SetPositionAndRotation(
                new Vector3(4f, 0f, 6f),
                Quaternion.Euler(0f, 90f, 0f)
            );
            TestReflection.SetField(_presence, "_movedPoint", point.transform);
            TestReflection.SetField(_presence, "_movedFromProgress", 11);

            VisibleAt(10);
            Assert.AreEqual(Vector3.zero, _root.transform.position, "まだ元の場所");

            VisibleAt(11);
            Assert.AreEqual(
                new Vector3(4f, 0f, 6f),
                _root.transform.position,
                "進行度に達したら移る"
            );
            Assert.AreEqual(90f, _root.transform.eulerAngles.y, 0.01f);

            VisibleAt(10);
            Assert.AreEqual(Vector3.zero, _root.transform.position, "戻ったら元の場所");
            Object.DestroyImmediate(point);
        }

        // 同じ人物名の別の人物(モデルを遠くに置く)を作る。
        private (GameObject root, EventCharacterPresence presence) AddSameCharacter(string id)
        {
            var root = new GameObject("Twin");
            var model = new GameObject("TwinModel");
            model.transform.SetParent(root.transform);
            var presence = root.AddComponent<EventCharacterPresence>();
            TestReflection.SetField(presence, "_model", model);
            TestReflection.SetField(presence, "_characterId", id);
            TestReflection.Invoke(presence, "Awake");
            TestReflection.SetField(_presence, "_characterId", id);
            return (root, presence);
        }

        [Test]
        public void ShowingTheSameCharacterTwice_Warns()
        {
            TestReflection.Invoke(_presence, "Awake");
            var (twin, twinPresence) = AddSameCharacter("Alice");
            TestReflection.Invoke(twinPresence, "Update"); // 先に 1 人目が出ている
            _progress.AdvanceTo(10);

            LogAssert.Expect(LogType.Warning, new Regex("同じ人物"));
            TestReflection.Invoke(_presence, "Update"); // 2 人目が出る

            TestReflection.Invoke(twinPresence, "OnDestroy");
            Object.DestroyImmediate(twin);
        }

        [Test]
        public void ShowingDifferentCharacters_DoesNotWarn()
        {
            TestReflection.Invoke(_presence, "Awake");
            var (twin, twinPresence) = AddSameCharacter("Alice");
            TestReflection.SetField(_presence, "_characterId", "Bob");
            TestReflection.Invoke(twinPresence, "Update");
            _progress.AdvanceTo(10);

            TestReflection.Invoke(_presence, "Update");

            LogAssert.NoUnexpectedReceived();
            TestReflection.Invoke(twinPresence, "OnDestroy");
            Object.DestroyImmediate(twin);
        }

        [Test]
        public void OnValidate_WarnsWhenTheModelIsOffsetFromTheRoot()
        {
            _model.transform.localPosition = new Vector3(7f, 0f, 45.7f);

            LogAssert.Expect(LogType.Warning, new Regex("原点"));
            TestReflection.Invoke(_presence, "OnValidate");
        }

        [Test]
        public void OnValidate_IsQuietWhenTheModelIsAtTheRootOrigin()
        {
            _model.transform.localPosition = Vector3.zero;

            TestReflection.Invoke(_presence, "OnValidate");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void HidesWithoutSession()
        {
            SessionState.End();
            TestReflection.Invoke(_presence, "Update");

            Assert.IsFalse(_model.activeSelf);
        }

        [Test]
        public void BesidePose_PlacesDiagonallyAheadAndAboveThePlayerAndFacesThePlayer()
        {
            EventCharacterCommands.BesidePose(
                new Vector3(2f, 0f, 3f),
                Quaternion.Euler(0f, 90f, 0f),
                out var position,
                out var rotation
            );

            // 右(+x)を向いたプレイヤーから見て、右は -z、前は +x。
            var expected = new Vector3(
                2f + EventCharacterCommands.BesideOffset.z,
                EventCharacterCommands.BesideOffset.y,
                3f - EventCharacterCommands.BesideOffset.x
            );
            Assert.AreEqual(0f, Vector3.Distance(expected, position), 0.001f);
            // 向きは水平のまま(高さは見ない)。
            var toPlayer = new Vector3(2f - position.x, 0f, 3f - position.z).normalized;
            Assert.AreEqual(1f, Vector3.Dot(rotation * Vector3.forward, toPlayer), 0.001f);
        }

        [Test]
        public void HideDuringBattle_HidesOnlyWhileFighting()
        {
            TestReflection.SetField(_presence, "_hideDuringBattle", true);
            Assert.IsTrue(VisibleAt(9));

            var mode = _residents.Session().GameMode;
            Assert.IsTrue(mode.TryStartBattle());
            TestReflection.Invoke(_presence, "Update");
            Assert.IsFalse(_model.activeSelf, "戦闘中は隠す");

            mode.EndBattle();
            TestReflection.Invoke(_presence, "Update");
            Assert.IsTrue(_model.activeSelf, "戦闘が終わったら戻る");
        }

        [Test]
        public void WithoutHideDuringBattle_StaysShownWhileFighting()
        {
            Assert.IsTrue(VisibleAt(9));

            Assert.IsTrue(_residents.Session().GameMode.TryStartBattle());
            TestReflection.Invoke(_presence, "Update");

            Assert.IsTrue(_model.activeSelf);
        }

        [Test]
        public void AppearBesideCommand_ShowsOnlyWhileTheEventPlays()
        {
            TestReflection.Invoke(_presence, "Awake");
            var player = TestPlayer.Create();
            var playing = StartUnrelatedEvent();
            Assert.IsFalse(VisibleAt(8), "進行度では出ない");

            EventWorldCommands.Run(
                EventCharacterCommands.AppearBesideCommand,
                _root.name,
                _progress
            );
            var shownDuringEvent = _model.activeSelf;
            playing.Abort();
            TestReflection.Invoke(_presence, "Update");
            var shownAfterEvent = _model.activeSelf;
            TestPlayer.Destroy(player);

            Assert.IsTrue(shownDuringEvent);
            Assert.IsFalse(shownAfterEvent, "イベントが終わったら消える");
        }

        [Test]
        public void OnlyByCommand_IsHiddenByProgressAndShowsOnlyWhileAppeared()
        {
            TestReflection.SetField(_presence, "_onlyByCommand", true);
            TestReflection.Invoke(_presence, "Awake");
            var point = new GameObject("Point", typeof(SpawnPoint));
            TestReflection.SetField(point.GetComponent<SpawnPoint>(), "_id", "p_only");
            var playing = StartUnrelatedEvent();
            var shownByProgress = VisibleAt(10);

            EventWorldCommands.Run(
                EventCharacterCommands.AppearAtCommand,
                $"{_root.name}:p_only",
                _progress
            );
            var shownDuringEvent = _model.activeSelf;
            playing.Abort();
            TestReflection.Invoke(_presence, "Update");
            var shownAfterEvent = _model.activeSelf;
            Object.DestroyImmediate(point);

            Assert.IsFalse(shownByProgress, "出す進行度の範囲でも、進行度では出ない");
            Assert.IsTrue(shownDuringEvent, "appearAt で出したイベントの間は出る");
            Assert.IsFalse(shownAfterEvent, "イベントが終わったら消える");
        }

        [Test]
        public void AppearAtCommand_ReturnsTheCharacterHomeWhenTheEventEnds()
        {
            _root.transform.position = new Vector3(1f, 0f, 2f);
            TestReflection.Invoke(_presence, "Awake");
            var point = new GameObject("Point", typeof(SpawnPoint));
            point.transform.position = new Vector3(10f, 0f, 20f);
            TestReflection.SetField(point.GetComponent<SpawnPoint>(), "_id", "p_home");
            try
            {
                var playing = StartUnrelatedEvent();
                EventWorldCommands.Run(
                    EventCharacterCommands.AppearAtCommand,
                    $"{_root.name}:p_home",
                    _progress
                );
                var duringEvent = _root.transform.position;

                playing.Abort();
                TestReflection.Invoke(_presence, "Update");

                Assert.AreEqual(new Vector3(10f, 0f, 20f), duringEvent);
                Assert.AreEqual(
                    new Vector3(1f, 0f, 2f),
                    _root.transform.position,
                    "イベントで動かした位置を、終わったら元の場所へ戻す"
                );
            }
            finally
            {
                Object.DestroyImmediate(point);
            }
        }

        [Test]
        public void AppearBesideCommand_WithoutPlayer_WarnsAndStaysHidden()
        {
            TestReflection.Invoke(_presence, "Awake");
            StartUnrelatedEvent();

            LogAssert.Expect(LogType.Warning, new Regex("プレイヤー"));
            EventWorldCommands.Run(
                EventCharacterCommands.AppearBesideCommand,
                _root.name,
                _progress
            );

            Assert.IsFalse(_model.activeSelf);
        }

        [Test]
        public void HideCommand_HidesACharacterThatAppeared()
        {
            TestReflection.Invoke(_presence, "Awake");
            var player = TestPlayer.Create();
            StartUnrelatedEvent();
            EventWorldCommands.Run(
                EventCharacterCommands.AppearBesideCommand,
                _root.name,
                _progress
            );

            EventWorldCommands.Run(EventCharacterCommands.HideCommand, _root.name, _progress);
            var hidden = !_model.activeSelf;
            TestPlayer.Destroy(player);

            Assert.IsTrue(hidden);
        }

        [Test]
        public void AnyShownNear_ShownAndNear_IsTrue()
        {
            TestReflection.SetField(_presence, "_characterId", "Haribote");
            TestReflection.Invoke(_presence, "Awake");
            _model.SetActive(true);

            Assert.IsTrue(
                EventCharacterPresence.AnyShownNear(new[] { "Haribote" }, Vector3.right * 3f, 10f)
            );
        }

        [Test]
        public void AnyShownNear_HiddenFarOrOtherCharacter_IsFalse()
        {
            TestReflection.SetField(_presence, "_characterId", "Haribote");
            TestReflection.Invoke(_presence, "Awake");

            _model.SetActive(false);
            Assert.IsFalse(
                EventCharacterPresence.AnyShownNear(new[] { "Haribote" }, Vector3.zero, 10f),
                "隠れている"
            );
            _model.SetActive(true);
            Assert.IsFalse(
                EventCharacterPresence.AnyShownNear(new[] { "Haribote" }, Vector3.right * 30f, 10f),
                "遠い"
            );
            Assert.IsFalse(
                EventCharacterPresence.AnyShownNear(new[] { "Sumire" }, Vector3.zero, 10f),
                "別の人物"
            );
        }
    }
}
