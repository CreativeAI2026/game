using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// エレベータの乗り場で選んだ階へ移り、やめれば動かず、追われている間は乗れないことの検証。
    /// </summary>
    public class ElevatorTests
    {
        /// <summary>決めておいた値を選ぶ会話UI。</summary>
        private sealed class PickingView : IDialogueView
        {
            public string Pick;

            public IEnumerator ShowChoice(
                IReadOnlyList<ChoiceOption> options,
                Action<string> onSelected
            )
            {
                yield break;
            }

            public IEnumerator ShowLine(string speaker, string portrait, string text)
            {
                yield break;
            }

            public IEnumerator ShowPrompt(
                string question,
                IReadOnlyList<ChoiceOption> options,
                Action<string> onSelected
            )
            {
                onSelected(Pick);
                yield break;
            }

            public IEnumerator ShowItemPicker(string prompt, Action<string> onPicked)
            {
                yield break;
            }

            public IEnumerator ShowItemGet(string itemKey, string message)
            {
                yield break;
            }

            public IEnumerator ShowWeaponGet(string weaponKey, string message)
            {
                yield break;
            }

            public IEnumerator RunCommand(string command, string argument)
            {
                yield break;
            }

            public IEnumerator Close()
            {
                yield break;
            }

            public void HideImmediate() { }
        }

        private readonly TestResidents _residents = new();
        private readonly PickingView _view = new();
        private GameObject _player;
        private Elevator _elevator;
        private GameModeManager _mode;
        private ElevatorStop[] _stops;

        [SetUp]
        public void SetUp()
        {
            _mode = _residents.Session().GameMode;
            TestReflection.SetField(_residents.AddUIRoot(), "_dialogueView", _view);
            _player = TestPlayer.Create();

            _elevator = new GameObject("Elevator").AddComponent<Elevator>();
            _elevator.transform.SetPositionAndRotation(
                new Vector3(100f, -40f, 30f),
                Quaternion.Euler(0f, 180f, 0f)
            );
            TestReflection.SetField(
                _elevator,
                "_floors",
                new[]
                {
                    new Elevator.Floor("1F", 0f),
                    new Elevator.Floor("2F", 8f),
                    new Elevator.Floor("3F", 16f),
                }
            );
            TestReflection.Invoke(_elevator, "Awake");
            _stops = _elevator.GetComponentsInChildren<ElevatorStop>();
            _player.transform.position = _stops[0].transform.position;
            TestPlayer.Enter(_stops[0], _player);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            InteractPromptService.ResetState();
            Object.DestroyImmediate(_elevator.gameObject);
            TestPlayer.Destroy(_player);
            _residents.Clear();
        }

        private void RideFromFirstFloor() =>
            TestCoroutine.Drive((IEnumerator)TestReflection.Invoke(_elevator, "Ride", 0));

        [Test]
        public void Destinations_AreOtherFloorsFromTheTop_ThenCancel()
        {
            var labels = _elevator.DestinationsFrom(1).Select(o => o.Text);

            CollectionAssert.AreEqual(new[] { "3F", "1F", "やめる" }, labels);
        }

        [Test]
        public void Ride_MovesThePlayerInFrontOfTheChosenFloorsDoor()
        {
            _view.Pick = _elevator.DestinationsFrom(0)[0].Value;

            RideFromFirstFloor();
            Physics.SyncTransforms();

            var position = _player.transform.position;
            Assert.AreEqual(100f, position.x, 0.01f);
            Assert.AreEqual(-24f, position.y, 0.1f, "3F の床の高さに立つ");
            Assert.Less(position.z, 30f - 4.5f, "扉の外側に立つ");
            Assert.IsFalse(_stops[0].CanInteract(), "乗った階の乗り場は、範囲外の扱いに戻る");
            Assert.AreEqual(GameMode.Field, _mode.Mode);
        }

        [Test]
        public void Ride_Cancelled_DoesNotMoveThePlayer()
        {
            _view.Pick = _elevator.DestinationsFrom(0)[^1].Value;

            RideFromFirstFloor();

            Assert.AreEqual(_stops[0].transform.position, _player.transform.position);
            Assert.IsTrue(_stops[0].CanInteract(), "その場に残るので、もう一度乗れる");
            Assert.AreEqual(GameMode.Field, _mode.Mode);
        }

        [Test]
        public void Stop_WhilePursued_CannotBeUsed()
        {
            Assert.IsTrue(_stops[0].CanInteract());

            _mode.SetPursued(true);

            Assert.IsFalse(_stops[0].CanInteract());
        }
    }
}
