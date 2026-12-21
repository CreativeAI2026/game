using CreativeAI.Gameplay;
using CreativeAI.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 各画面に出す回復量・装備ステータスの表示文字列(ItemStatTextFormatter)の検証。
    /// </summary>
    public class ItemStatTextFormatterTests
    {
        [Test]
        public void Recovery_UsesFoodRuleForBaseAndCraftedItems()
        {
            var food = ScriptableObject.CreateInstance<FoodData>();
            try
            {
                Assert.AreEqual("20%", ItemStatTextFormatter.Recovery(food));
                var so = new SerializedObject(food);
                so.FindProperty("_craftedResult").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.AreEqual("50%", ItemStatTextFormatter.Recovery(food));
            }
            finally
            {
                Object.DestroyImmediate(food);
            }
        }

        [Test]
        public void Equipment_ShowsExactRolledValueIncludingZeroStats()
        {
            var data = ScriptableObject.CreateInstance<ItemData>();
            try
            {
                var stack = new ItemStack(
                    data,
                    RolledStat.FromVector(StatVector.Of((StatType.CritRate, 7.5f)))
                );
                Assert.AreEqual("+7.5%", ItemStatTextFormatter.Actual(StatType.CritRate, stack));
                Assert.AreEqual("+0%", ItemStatTextFormatter.Actual(StatType.DefensePct, stack));
            }
            finally
            {
                Object.DestroyImmediate(data);
            }
        }
    }
}
