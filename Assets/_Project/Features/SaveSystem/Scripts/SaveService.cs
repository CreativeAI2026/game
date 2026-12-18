using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// セーブ。進行度・フラグ(ProgressManager)・所持品(InventoryManager)・装備(EquipmentSlots)・
    /// 即時食材の枠(QuickFoodSlots)・拾い済みのフィールドアイテム(FieldItemManager)・プレイヤー状態(現在HP・座標・向き)・武器を
    /// <see cref="SaveData"/> にまとめて1ファイルに書く。読み戻すのは <see cref="LoadService"/>。
    /// マニュアルセーブ専用(セーブUIの「はい」から Save を呼ぶ)。単一スロット上書き。
    /// </summary>
    public static class SaveService
    {
        /// <summary>セーブする。書き込めたら true。中断した・書き込みに失敗したら false。</summary>
        public static bool Save()
        {
            // セーブ可能なのは「フィールド移動中」だけ(戦闘モード中・会話イベント再生中は不可)。
            // 会話・戦闘中はメニュー自体が開かない(UIRoot)が、別経路からの呼び出しに備えた多重防御。
            if (!CanSaveNow(out string blockedReason))
            {
                Debug.LogWarning(
                    $"[SaveService] セーブを中断しました({blockedReason})。フィールド移動中のみセーブ可能です。"
                );
                return false;
            }

            var session = SessionState.Current;
            var data = new SaveData { progress = session.Progress.Progress };
            foreach (var kv in session.Progress.Flags)
                data.flags.Add(new FlagEntry { key = kv.Key, value = kv.Value });

            var inv = session.Inventory;
            var quickFoodSlots = inv.QuickFood.GetSlots();
            var equipmentSlots = inv.Equipment.GetSlots();
            foreach (var stack in inv.GetAllItems())
            {
                if (stack?.Data == null)
                    continue;
                data.items.Add(
                    new ItemEntry
                    {
                        itemKey = stack.Data.key,
                        count = stack.Count,
                        rolledStats =
                            stack.RolledStats != null
                                ? new List<RolledStat>(stack.RolledStats)
                                : null,
                        quickFoodSlot = IndexOfSlot(quickFoodSlots, stack),
                        equipmentSlot = IndexOfSlot(equipmentSlots, stack),
                    }
                );
            }

            data.pickedItemIds.AddRange(session.PickedItems.Snapshot());

            // 入手ずみ武器と選択武器。
            data.ownedWeaponKeys.AddRange(session.Weapons.CaptureOwnedWeaponKeys());
            if (session.Weapons.Selected != null)
                data.selectedWeaponKey = session.Weapons.Selected.key;

            CapturePlayer(data, PlayerRegistry.Current);

            try
            {
                SaveFile.Write(JsonUtility.ToJson(data, true));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogError($"[SaveService] 保存に失敗しました: {e.Message}");
                return false;
            }
            Debug.Log($"[SaveService] 保存しました: {SaveFile.FilePath}");
            return true;
        }

        /// <summary>
        /// 現在セーブしてよいか(探索中。そこから開いたセーブ画面などのメニュー中も含む)。戦闘中・会話イベント再生中は false。
        /// プレイの状態が無い(タイトルなど)と空のデータで上書きしてしまうので false。プレイヤーが居ないと位置を保存できないので false。
        /// </summary>
        private static bool CanSaveNow(out string blockedReason)
        {
            var gameMode = SessionState.Current?.GameMode;
            blockedReason = gameMode?.Mode switch
            {
                null => "プレイ中でない",
                GameMode.Battle => "戦闘モード中",
                GameMode.Dialogue => "会話イベント再生中",
                _ when gameMode.IsPursued => "敵に追われている",
                _ => PlayerRegistry.Current == null ? "プレイヤーが居ない" : null,
            };
            return blockedReason == null;
        }

        /// <summary>プレイヤーから座標・向き・現在HPを取り込む。</summary>
        private static void CapturePlayer(SaveData data, PlayerController player)
        {
            var pos = player.transform.position;
            data.posX = pos.x;
            data.posY = pos.y;
            data.posZ = pos.z;
            data.rotationY = player.transform.eulerAngles.y;

            // 現在HPは PlayerStatus から取る。無ければ座標だけ保存。
            var status = player.GetComponentInChildren<PlayerStatus>();
            data.currentHp = status != null ? status.CaptureHp() : 0f;
        }

        /// <summary>stack が入っている枠の番号を返す。無ければ -1。</summary>
        private static int IndexOfSlot(IReadOnlyList<ItemStack> slots, ItemStack stack)
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i] == stack)
                    return i;
            return -1;
        }
    }
}
