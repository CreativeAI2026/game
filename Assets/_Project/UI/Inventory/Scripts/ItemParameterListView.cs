using System;
using CreativeAI.Gameplay;
using TMPro;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// 所持品の詳細欄で、装備の能力上昇と食材の回復量を1行ずつ並べる。どちらでもない所持品では自分ごと隠れる。
    /// </summary>
    public sealed class ItemParameterListView : MonoBehaviour
    {
        /// <summary>パラメータ1行分の表示先。</summary>
        [Serializable]
        public sealed class Row
        {
            public GameObject root;
            public TMP_Text label;
            public TMP_Text value;
        }

        [SerializeField]
        private Row[] _equipmentRows;

        [SerializeField]
        private Row _recoveryRow;

        /// <summary>所持品の能力上昇・回復量を行に出す。null なら全行を隠す。</summary>
        public void SetItem(ItemStack stack)
        {
            bool equipment =
                stack != null
                && stack.Data != null
                && stack.Data.category == ItemCategory.Equipment;
            var bonus = equipment ? ItemStatTextFormatter.BonusOf(stack) : new EquipmentBonus();
            var stats = ItemStatTextFormatter.EquipmentStats;
            if (_equipmentRows != null)
                for (int i = 0; i < _equipmentRows.Length && i < stats.Count; i++)
                {
                    // 上がらない(0%)能力は出さない
                    float value = bonus.Get(stats[i]);
                    SetRow(
                        _equipmentRows[i],
                        equipment && value != 0f,
                        ItemStatTextFormatter.Label(stats[i]),
                        value
                    );
                }
            var food = stack?.Data as FoodData;
            SetRow(
                _recoveryRow,
                food != null,
                ItemStatTextFormatter.Label(StatType.HealAmount),
                food != null ? food.HealFraction * 100 : 0
            );
            gameObject.SetActive(equipment || food != null);
        }

        private static void SetRow(Row row, bool visible, string label, float value)
        {
            if (row?.root == null)
                return;
            row.root.SetActive(visible);
            row.label.text = label;
            row.value.text = ItemStatTextFormatter.SignedPercent(value);
        }
    }
}
