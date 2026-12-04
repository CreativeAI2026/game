using System.Collections.Generic;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 合成の素材が足りているかを調べる command craft.checkMaterials の検証(足りない素材だけをフラグに書く)。
    /// </summary>
    public class CraftMaterialCheckTests
    {
        private static readonly string[] AppleAndBanana = { "apple", "banana" };

        private readonly TestResidents _residents = new();
        private readonly List<ItemData> _created = new();
        private InventoryManager _inventory;
        private MemoryProgress _progress;

        private sealed class MemoryProgress : IEventProgress
        {
            public readonly Dictionary<string, string> Flags = new();

            public string GetFlag(string key) =>
                Flags.TryGetValue(key, out var value) ? value : string.Empty;

            public void SetFlag(string key, string value) => Flags[key] = value;

            public void AdvanceTo(int progress) { }
        }

        [SetUp]
        public void SetUp()
        {
            _inventory = _residents.Add<InventoryManager>();
            _progress = new MemoryProgress();
        }

        [TearDown]
        public void TearDown()
        {
            _residents.Clear();
            foreach (var data in _created)
                Object.DestroyImmediate(data);
            _created.Clear();
        }

        private void Hold(string key, ItemCategory category = ItemCategory.Food)
        {
            var data = ScriptableObject.CreateInstance<ItemData>();
            data.key = key;
            data.category = category;
            data.id = 9200 + _created.Count;
            _created.Add(data);
            _inventory.AddItem(data, 1);
        }

        private string Need(string key) => _progress.GetFlag(ProgressFlags.NeedMaterial(key));

        [Test]
        public void MissingKeys_HoldingNothing_IsBoth()
        {
            CollectionAssert.AreEqual(
                AppleAndBanana,
                CraftMaterialCheck.MissingKeys(AppleAndBanana, new string[0])
            );
        }

        [Test]
        public void MissingKeys_OnlyApple_IsBanana()
        {
            CollectionAssert.AreEqual(
                new[] { "banana" },
                CraftMaterialCheck.MissingKeys(AppleAndBanana, new[] { "apple" })
            );
        }

        [Test]
        public void MissingKeys_OnlyBanana_IsApple()
        {
            CollectionAssert.AreEqual(
                new[] { "apple" },
                CraftMaterialCheck.MissingKeys(AppleAndBanana, new[] { "banana" })
            );
        }

        [Test]
        public void MissingKeys_BothHeld_IsEmpty()
        {
            CollectionAssert.IsEmpty(
                CraftMaterialCheck.MissingKeys(AppleAndBanana, new[] { "apple", "banana" })
            );
        }

        [Test]
        public void MissingKeys_TwoOtherKinds_IsEmpty()
        {
            CollectionAssert.IsEmpty(
                CraftMaterialCheck.MissingKeys(AppleAndBanana, new[] { "orange", "grape" })
            );
        }

        [Test]
        public void MissingKeys_AppleAndAnotherKind_IsEmpty()
        {
            CollectionAssert.IsEmpty(
                CraftMaterialCheck.MissingKeys(AppleAndBanana, new[] { "apple", "orange" })
            );
        }

        [Test]
        public void MissingKeys_OneOtherKind_IsBoth()
        {
            CollectionAssert.AreEqual(
                AppleAndBanana,
                CraftMaterialCheck.MissingKeys(AppleAndBanana, new[] { "orange" })
            );
        }

        [Test]
        public void Run_HoldingOnlyApple_NeedsOnlyBanana()
        {
            Hold("apple");

            CraftMaterialCheck.Run("apple,banana", _inventory, _progress);

            Assert.AreEqual("", Need("apple"));
            Assert.AreEqual("1", Need("banana"));
        }

        [Test]
        public void Run_HoldingNothing_NeedsBoth()
        {
            CraftMaterialCheck.Run("apple,banana", _inventory, _progress);

            Assert.AreEqual("1", Need("apple"));
            Assert.AreEqual("1", Need("banana"));
        }

        [Test]
        public void Run_TwoFoodKinds_NeedsNothing_EvenIfTheyAreOtherFoods()
        {
            Hold("orange");
            Hold("grape");

            CraftMaterialCheck.Run("apple,banana", _inventory, _progress);

            Assert.AreEqual("", Need("apple"));
            Assert.AreEqual("", Need("banana"));
        }

        [Test]
        public void Run_NonFoodItemsAreNotCounted()
        {
            Hold("apple");
            Hold("card_key", ItemCategory.Important);

            CraftMaterialCheck.Run("apple,banana", _inventory, _progress);

            Assert.AreEqual("1", Need("banana"));
        }

        [Test]
        public void Run_ClearsTheFlagOnceTheMaterialIsHeld()
        {
            CraftMaterialCheck.Run("apple,banana", _inventory, _progress);
            Hold("apple");
            Hold("banana");

            CraftMaterialCheck.Run("apple,banana", _inventory, _progress);

            Assert.AreEqual("", Need("apple"));
            Assert.AreEqual("", Need("banana"));
        }
    }
}
