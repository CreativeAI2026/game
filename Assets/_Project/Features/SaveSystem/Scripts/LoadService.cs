using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ロード。<see cref="SaveService"/> が書いた <see cref="SaveData"/> を読み、進行度・フラグ・所持品・装備と食材の枠・
    /// 拾い済みのフィールドアイテムを戻す(<see cref="Load"/>)。プレイヤー状態は対象シーンを読み込んでから戻す(<see cref="RestorePlayerState"/>)。
    /// </summary>
    public static class LoadService
    {
        /// <summary>読み込めるセーブ(本体か予備)があるか。</summary>
        public static bool HasSave() => SaveFile.Exists();

        /// <summary>
        /// ディスクから進行度・フラグ・所持品・武器を復元し、読み込んだ SaveData を返す(セーブが無いか、本体も予備も壊れていれば null)。
        /// プレイヤーの座標・HP は対象シーンのロード後でないと配置できないため、ここでは復元しない。
        /// 呼び出し側はフィールドのシーンをロードし、その完了時に <see cref="RestorePlayerState"/> を呼ぶ。
        /// </summary>
        public static SaveData Load()
        {
            var data = SaveFile.Read();
            if (data == null)
                return null;

            var pm = SessionState.Current?.Progress;
            if (pm != null)
            {
                var flags = new Dictionary<string, string>();
                if (data.flags != null)
                {
                    foreach (var f in data.flags)
                        if (!string.IsNullOrEmpty(f?.key))
                            flags[f.key] = f.value;
                }
                pm.LoadState(data.progress, flags);
            }

            var inv = SessionState.Current?.Inventory;
            if (inv != null)
                RestoreItems(inv, ItemCatalog.Instance, data.items);

            // セーブ後に拾ったアイテムは所持品から消えるので、拾った記録もセーブ時点に戻して
            // フィールドにまた置かれるようにする。
            var fieldItems = SessionState.Current?.PickedItems;
            if (fieldItems != null)
                fieldItems.Restore(data.pickedItemIds);

            // 既読の会話行は、今の既読に足し合わせる(セーブ後に読んだ分を未読に戻さない)。
            var dialogue = UIManager.Instance != null ? UIManager.Instance.DialogueView : null;
            if (dialogue != null)
                dialogue.RestoreReadLines(data.readLineIds);

            var weapons = SessionState.Current?.Weapons;
            if (weapons != null)
                weapons.RestoreWeapons(data.ownedWeaponKeys, data.selectedWeaponKey);

            Debug.Log($"[LoadService] 復元しました: {SaveFile.FilePath}");
            return data;
        }

        /// <summary>
        /// 対象シーンのロード完了後に、今のプレイヤーを保存座標・向きへ移し、現在HPを復元する。
        /// 所持品(装備)と武器の復元(Load)が済んだ後に呼ぶこと(最大HPが確定してから HP をクランプするため)。
        /// </summary>
        public static void RestorePlayerState(SaveData data)
        {
            if (data == null)
                return;

            var player = PlayerRegistry.Current;
            if (player == null)
                return;

            SpawnPoint.PlaceAt(
                player.gameObject,
                new Vector3(data.posX, data.posY, data.posZ),
                Quaternion.Euler(0f, data.rotationY, 0f)
            );

            // 武器は Load で常駐に戻してあるので、最終ステータス(最大HP等)は確定している。
            var status = player.GetComponentInChildren<PlayerStatus>();
            if (status != null)
                status.RestoreHp(data.currentHp);
        }

        // セーブの1件ずつを束に戻し、装備・即時食材の枠も組み立ててから、所持品へまとめて差し替える
        // (1件ずつ足すと、通知を受けた側が「所持品はあるのに装備がまだ」の途中の状態を見てしまうため)。
        private static void RestoreItems(
            InventoryManager inv,
            ItemCatalog catalog,
            List<ItemEntry> entries
        )
        {
            var stacks = new List<ItemStack>();
            var equipment = new ItemStack[EquipmentSlots.SlotCount];
            var quickFood = new ItemStack[QuickFoodSlots.SlotCount];
            foreach (var e in entries ?? new List<ItemEntry>())
            {
                var itemData = catalog != null ? catalog.GetItemByKey(e.itemKey) : null;
                if (itemData == null)
                {
                    Debug.LogWarning(
                        $"[LoadService] itemKey '{e.itemKey}' は ItemCatalog に無し。スキップ。"
                    );
                    continue;
                }

                var stack =
                    e.rolledStats != null && e.rolledStats.Count > 0
                        ? new ItemStack(itemData, e.rolledStats)
                        : new ItemStack(itemData, e.count);
                stacks.Add(stack);

                // 枠に入れてよいか(種類・所持品にあるか)は InventoryManager.Restore 側で確かめる。
                PutInSlot(equipment, e.equipmentSlot, stack);
                PutInSlot(quickFood, e.quickFoodSlot, stack);
            }

            inv.Restore(stacks, equipment, quickFood);
        }

        /// <summary>保存した枠番号が範囲内なら、その枠に入れる(-1 = 枠に入っていない)。</summary>
        private static void PutInSlot(ItemStack[] slots, int slot, ItemStack stack)
        {
            if (slot >= 0 && slot < slots.Length)
                slots[slot] = stack;
        }
    }
}
