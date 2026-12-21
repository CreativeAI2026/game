using CreativeAI.Gameplay;
using CreativeAI.UI;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 調合画面に出す結果プレビューの表示文字列の検証。
    /// </summary>
    public class CraftParameterTextFormatterTests
    {
        [Test]
        public void Preview_OneCandidateMatchesEveryPossibleRoll()
        {
            var data = ScriptableObject.CreateInstance<ItemData>();
            try
            {
                var a = new ItemStack(
                    data,
                    RolledStat.FromVector(StatVector.Of((StatType.AttackPct, 10)))
                );
                var b = new ItemStack(
                    data,
                    RolledStat.FromVector(StatVector.Of((StatType.AttackPct, 20)))
                );
                var rolled = CraftingService.RollCraftedStats(
                    RolledStat.ToVector(a.RolledStats),
                    RolledStat.ToVector(b.RolledStats),
                    new SystemRandomSource(1)
                );
                var result = new ItemStack(data, RolledStat.FromVector(rolled));
                Assert.AreEqual(
                    ItemStatTextFormatter.Actual(StatType.AttackPct, result),
                    CraftParameterTextFormatter.Preview(StatType.AttackPct, a, b)
                );
                Assert.AreEqual(
                    "+0%",
                    CraftParameterTextFormatter.Preview(StatType.MaxHpPct, a, b)
                );
            }
            finally
            {
                Object.DestroyImmediate(data);
            }
        }
    }
}
