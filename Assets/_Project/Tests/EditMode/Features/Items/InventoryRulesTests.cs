using System.Linq;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// インベントリの固定値の検証(食材の回復量は固定 / hasItem は大事なもの限定)。
    /// </summary>
    public class InventoryRulesTests
    {
        private InventoryManager _inv;
        private readonly TestResidents _residents = new();
        private QuickFoodSlots _quickFood;

        [SetUp]
        public void SetUp()
        {
            _inv = _residents.Session().Inventory;
            _quickFood = _inv.QuickFood;
        }

        [TearDown]
        public void TearDown()
        {
            _residents.Clear();
            ItemCatalog.InjectForTests(null); // 注入を解除して実カタログに戻す
        }

        private static ItemData MakeEquipment(int id)
        {
            var d = ScriptableObject.CreateInstance<ItemData>();
            d.category = ItemCategory.Equipment;
            d.id = id;
            return d;
        }

        // --- hasItem は大事なもの限定 ---

        [Test]
        public void HasImportantItem_TrueOnlyForOwnedKeyItem()
        {
            var keyItem = ScriptableObject.CreateInstance<ItemData>();
            keyItem.id = 900;
            keyItem.key = "mysterious_key";
            keyItem.category = ItemCategory.Important;
            ItemCatalog.InjectForTests(new[] { keyItem });

            Assert.IsFalse(_inv.HasImportantItem("mysterious_key"), "未所持なら false");

            _inv.AddItem(keyItem, 1);

            Assert.IsTrue(_inv.HasImportantItem("mysterious_key"));
        }

        [Test]
        public void HasImportantItem_DoesNotAllocateAfterWarmup()
        {
            var keyItem = ScriptableObject.CreateInstance<ItemData>();
            keyItem.key = "allocation_key";
            keyItem.category = ItemCategory.Important;
            ItemCatalog.InjectForTests(new[] { keyItem });
            _inv.AddItem(keyItem, 1);

            for (int i = 0; i < 100; i++)
                _inv.HasImportantItem(keyItem.key);

            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                _inv.HasImportantItem(keyItem.key);
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.AreEqual(0, allocated);
            Object.DestroyImmediate(keyItem);
        }

        [Test]
        public void HasImportantItem_FalseForEquipmentAndFood_EvenWhenOwned()
        {
            // 「装備品/食材の所持は条件にしない」。所持していても false。
            var gear = MakeEquipment(901);
            gear.key = "umbrella";
            var food = ScriptableObject.CreateInstance<FoodData>(); // OnEnable が category=Food
            food.id = 902;
            food.key = "apple";
            ItemCatalog.InjectForTests(new ItemData[] { gear, food });

            _inv.AddItem(gear, 1);
            _inv.AddItem(food, 1);

            Assert.IsFalse(_inv.HasImportantItem("umbrella"), "装備品は hasItem の対象外");
            Assert.IsFalse(_inv.HasImportantItem("apple"), "食材は hasItem の対象外");
        }

        [Test]
        public void HasImportantItem_FalseForUnknownKey()
        {
            var keyItem = ScriptableObject.CreateInstance<ItemData>();
            keyItem.id = 903;
            keyItem.key = "card_key";
            keyItem.category = ItemCategory.Important;
            ItemCatalog.InjectForTests(new[] { keyItem });

            Assert.IsFalse(_inv.HasImportantItem("mysterious_ky"), "打ち間違いキーは false");
        }

        // --- giveItem は itemKey で ItemCatalog を引いて1個渡す ---

        [Test]
        public void Give_AddsOneItemResolvedByKey()
        {
            var apple = ScriptableObject.CreateInstance<FoodData>(); // OnEnable が category=Food
            apple.id = 910;
            apple.key = "apple";
            ItemCatalog.InjectForTests(new ItemData[] { apple });

            _inv.Give("apple");
            _inv.Give("apple"); // giveItem は1ステップ1個。並べたぶんだけ増える

            Assert.AreEqual(2, _inv.GetItemCount(apple));
        }

        [Test]
        public void Give_Equipment_AddsRolledInstance()
        {
            // イベントでもらった装備品も、拾ったときと同じく能力値を抽選した個体になる。
            var gear = MakeEquipment(912);
            gear.key = "hat";
            ItemCatalog.InjectForTests(new ItemData[] { gear });

            _inv.Give("hat");

            var stack = _inv.GetAllItems().Single(s => s.Data == gear);
            Assert.IsTrue(stack.IsInstance);
            Assert.That(stack.RolledStats.Count, Is.InRange(1, 2));
            Object.DestroyImmediate(gear);
        }

        [Test]
        public void Give_UnknownKey_IsIgnored()
        {
            var apple = ScriptableObject.CreateInstance<FoodData>();
            apple.id = 911;
            apple.key = "apple";
            ItemCatalog.InjectForTests(new ItemData[] { apple });
            UnityEngine.TestTools.LogAssert.Expect(
                LogType.Warning,
                new System.Text.RegularExpressions.Regex("appl")
            );

            _inv.Give("appl"); // 打ち間違い

            Assert.AreEqual(0, _inv.GetAllItems().Count, "未知のキーでは何も追加しない");
        }

        // --- 食材の回復量は固定(合成前20% / 合成後50%) ---

        [Test]
        public void FoodData_HealFraction_IsFixedByCraftedFlag()
        {
            var raw = ScriptableObject.CreateInstance<FoodData>();
            Assert.AreEqual(0.20f, raw.HealFraction, 1e-6f, "合成前の食材は最大HPの20%回復");
            Assert.IsFalse(raw.IsCraftedResult);

            var crafted = ScriptableObject.CreateInstance<FoodData>();
            var so = new UnityEditor.SerializedObject(crafted);
            so.FindProperty("_craftedResult").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            Assert.IsTrue(crafted.IsCraftedResult);
            Assert.AreEqual(0.50f, crafted.HealFraction, 1e-6f, "合成後の食材は最大HPの50%回復");
        }

        [Test]
        public void FoodData_HealFractionConstants_MatchSpec()
        {
            Assert.AreEqual(0.20f, FoodData.PreCraftHealFraction, 1e-6f);
            Assert.AreEqual(0.50f, FoodData.PostCraftHealFraction, 1e-6f);
        }

        // --- 基礎素材の判定(ID の上から2桁目が 0) ---

        [TestCase(3001, true)]
        [TestCase(10, true)]
        [TestCase(-3001, true)]
        [TestCase(3101, false)]
        [TestCase(31, false)]
        [TestCase(5, false)]
        public void IsBaseMaterial_ChecksSecondDigitFromTop(int id, bool expected)
        {
            var item = MakeEquipment(id);

            Assert.AreEqual(expected, item.IsBaseMaterial);

            Object.DestroyImmediate(item);
        }
    }
}
