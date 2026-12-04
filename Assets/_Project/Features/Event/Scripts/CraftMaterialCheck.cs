using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 会話イベントの command craft.checkMaterials。合成の素材が足りているかを調べ、足りない素材をフラグに書く。
    /// arg は素材のキーをカンマで並べたもの(例: apple,banana)。足りない素材ごとに <see cref="ProgressFlags.NeedMaterial"/> を "1"、足りていれば空にする。
    /// events.json 側は、そのフラグで branch して足りない素材だけ giveItem する。
    /// 食材を <see cref="EnoughKinds"/> 種類以上持っていれば、arg の素材でなくても足りているとみなす(素材を無限に増やされないため)。
    /// </summary>
    public static class CraftMaterialCheck
    {
        /// <summary>command 名。</summary>
        public const string Command = "craft.checkMaterials";

        /// <summary>これだけの種類の食材(装備していないもの)を持っていれば、合成の素材は足りている。</summary>
        public const int EnoughKinds = 2;

        /// <summary>arg の素材のキーのうち、足りないものを返す。食材を <see cref="EnoughKinds"/> 種類以上持っていれば空。</summary>
        /// <param name="requiredKeys">渡したい素材のキー。</param>
        /// <param name="heldFoodKeys">いま持っている食材の種類(キー。重複なし)。</param>
        public static IReadOnlyList<string> MissingKeys(
            IEnumerable<string> requiredKeys,
            IReadOnlyCollection<string> heldFoodKeys
        )
        {
            if (heldFoodKeys.Count >= EnoughKinds)
                return new List<string>();
            return requiredKeys.Where(key => !heldFoodKeys.Contains(key)).ToList();
        }

        /// <summary>command を実行する。持ち物か進行度の常駐が無ければ、警告して何も書かない。</summary>
        public static void Run(string arg, InventoryManager inventory, ProgressManager progress)
        {
            if (inventory == null || progress == null)
            {
                Debug.LogWarning(
                    $"[CraftMaterialCheck] {Command} を実行できません(持ち物={(inventory != null ? "あり" : "なし")}, 進行度={(progress != null ? "あり" : "なし")})。"
                );
                return;
            }

            var required = arg.Split(',', System.StringSplitOptions.RemoveEmptyEntries)
                .Select(key => key.Trim())
                .ToList();
            var heldFoodKeys = inventory
                .GetUsableItemCounts()
                .Where(item => item.Data.category == ItemCategory.Food)
                .Select(item => item.Data.key)
                .ToList();
            var missing = MissingKeys(required, heldFoodKeys);
            foreach (var key in required)
                progress.SetFlag(ProgressFlags.NeedMaterial(key), missing.Contains(key) ? "1" : "");
        }
    }
}
