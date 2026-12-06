using System;
using System.Linq;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEngine;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// Play 中に武器の所持を「なし／全部」へ切り替え、キャラクター画面の武器プレビューを確かめるためのメニュー。
    /// </summary>
    public static class PreviewWeaponTestControls
    {
        /// <summary>武器を1つも持たない素手の状態にする。</summary>
        [MenuItem("Tools/CreativeAI/UI/Preview Weapons/None")]
        public static void NoWeapons() => SetOwned(false);

        /// <summary>全武器を持たせ、先頭の武器を装備する。</summary>
        [MenuItem("Tools/CreativeAI/UI/Preview Weapons/All")]
        public static void AllWeapons() => SetOwned(true);

        private static void SetOwned(bool all)
        {
            var manager = Manager;
            if (manager == null)
                return;
            var catalog = WeaponCatalog.Instance;
            var keys =
                all && catalog != null
                    ? catalog.Weapons.Where(w => w != null).Select(w => w.key).ToArray()
                    : Array.Empty<string>();
            // 選択は RestoreWeapons が所持の先頭(切り替える順の先頭)に寄せる
            manager.RestoreWeapons(keys, null);
        }

        private static WeaponManager Manager =>
            Application.isPlaying ? Gameplay.SessionState.Current?.Weapons : null;
    }
}
