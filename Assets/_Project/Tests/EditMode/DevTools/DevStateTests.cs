using System.Collections.Generic;
using System.Linq;
using CreativeAI.DevTools;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// dev_state.json(開発用の開始状態)の読み取りと反映の検証。
    /// </summary>
    public class DevStateTests
    {
        private sealed class FakeItemGiver : IItemGiver
        {
            public readonly List<string> Given = new();

            public void Give(string itemKey) => Given.Add(itemKey);

            public bool HasImportantItem(string itemKey) => Given.Contains(itemKey);

            public int CountItem(string itemKey) => 0;

            public bool Consume(string itemKey, int count) => false;
        }

        private ProgressManager _pm;

        [SetUp]
        public void SetUp() => _pm = new ProgressManager();

        [Test]
        public void Apply_SetsProgressFlagsAndGivesImportantItems()
        {
            var state = DevState.Parse(
                @"{ ""progress"": 8,
                    ""flags"": [ { ""key"": ""girl_choice"", ""value"": ""together"" } ],
                    ""importantItems"": [ ""mysterious_key"" ] }"
            );
            var giver = new FakeItemGiver();

            state.Apply(_pm, giver);

            Assert.AreEqual(8, _pm.Progress);
            Assert.AreEqual("together", _pm.GetFlag("girl_choice"));
            CollectionAssert.AreEqual(new[] { "mysterious_key" }, giver.Given);
        }

        [Test]
        public void Apply_OmittedFieldsStartFresh()
        {
            _pm.SetFlag("old", "x");
            var state = DevState.Parse(@"{ ""progress"": 3 }");
            var giver = new FakeItemGiver();

            state.Apply(_pm, giver);

            Assert.AreEqual(3, _pm.Progress);
            Assert.AreEqual(string.Empty, _pm.GetFlag("old"));
            Assert.IsEmpty(giver.Given);
        }

        [Test]
        public void Parse_OmittedFields_DefaultToEmpty()
        {
            var state = DevState.Parse(@"{ ""progress"": 0 }");

            Assert.IsEmpty(state.weapons);
            Assert.AreEqual(string.Empty, state.eventId);
            Assert.AreEqual(DevSpawnMode.SceneDefault, state.spawnMode);
        }

        [Test]
        public void ApplyWeapons_GivesWeaponsAndSelectsTheFirst()
        {
            var weapons = new WeaponManager();
            var state = DevState.Parse(@"{ ""weapons"": [ ""sword"", ""scythe"" ] }");

            state.ApplyWeapons(weapons);

            CollectionAssert.AreEqual(
                new[] { "sword", "scythe" },
                weapons.CaptureOwnedWeaponKeys().ToList()
            );
            Assert.AreEqual("sword", weapons.Selected.key);
        }

        [Test]
        public void ApplyWeapons_WithoutWeaponManager_DoesNothing()
        {
            // 仮リグ(プレイの状態が無い)でも落ちない。
            Assert.DoesNotThrow(() =>
                DevState.Parse(@"{ ""weapons"": [ ""sword"" ] }").ApplyWeapons(null)
            );
        }

        [Test]
        public void CommittedFile_Parses()
        {
            var json = System.IO.File.ReadAllText(DevState.AssetPath);
            Assert.IsNotNull(DevState.Parse(json));
        }

        [Test]
        public void Parse_SpawnFields_AreReadAndDefaultToOff()
        {
            var withSpawn = DevState.Parse(
                @"{ ""useSpawn"": true, ""spawnPosition"": { ""x"": -592, ""y"": -60.8, ""z"": -30.5 }, ""spawnYaw"": 90 }"
            );
            var without = DevState.Parse(@"{ ""progress"": 1 }");

            Assert.IsTrue(withSpawn.useSpawn);
            Assert.AreEqual(new Vector3(-592f, -60.8f, -30.5f), withSpawn.spawnPosition);
            Assert.AreEqual(90f, withSpawn.spawnYaw);
            Assert.IsFalse(without.useSpawn);
        }

        [Test]
        public void ApplySpawn_PlacesThePlayerOnlyWhenEnabled()
        {
            var player = new GameObject("Player");
            try
            {
                var off = new DevState { spawnPosition = new Vector3(1f, 2f, 3f) };
                Assert.IsFalse(off.ApplySpawn(player));
                Assert.AreEqual(Vector3.zero, player.transform.position);

                var on = new DevState
                {
                    useSpawn = true,
                    spawnPosition = new Vector3(1f, 2f, 3f),
                    spawnYaw = 90f,
                };
                Assert.IsTrue(on.ApplySpawn(player));
                Assert.AreEqual(new Vector3(1f, 2f, 3f), player.transform.position);
                Assert.AreEqual(90f, player.transform.eulerAngles.y, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }
    }
}
