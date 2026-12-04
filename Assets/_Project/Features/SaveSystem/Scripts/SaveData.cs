using System.Collections.Generic;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// マニュアルセーブでディスクに全書きするスナップショット(単一スロット)。<see cref="SaveService"/> が書き、<see cref="LoadService"/> が戻す。
    /// JsonUtility でシリアライズするため public フィールド + [Serializable] で構成する。
    /// 保存はマニュアルセーブ時のみ・オートセーブなし。
    /// </summary>
    [System.Serializable]
    public sealed class SaveData
    {
        public int progress;
        public List<FlagEntry> flags = new();
        public List<ItemEntry> items = new();

        // プレイヤー状態(現在HP・座標を保存 → 死亡時は直近セーブから再開)。
        // セーブ時にプレイヤーが居なかったときは false で、復元をスキップして開始位置から始める。
        public bool hasPlayerState;

        public float posX;
        public float posY;
        public float posZ;

        /// <summary>向き(Y軸回転, 度)。座標だけでは向きが失われるため保持する。</summary>
        public float rotationY;

        /// <summary>保存時点の現在HP。実体は PlayerStatus から取得する。</summary>
        public float currentHp;

        /// <summary>
        /// 選択中の武器 index。実体は WeaponManager。
        /// <see cref="ownedWeaponKeys"/> に含まれない値なら所持の先頭へ寄せて復元される。
        /// </summary>
        public int selectedWeaponIndex;

        /// <summary>
        /// 入手ずみ武器のキー(sword/bow/scythe/hammer)。主人公は初期0本でイベント入手なので、
        /// 「どれを持っているか」自体がセーブ対象になる。
        /// </summary>
        public List<string> ownedWeaponKeys = new();

        /// <summary>
        /// フィールドで拾い済みのアイテムの識別子(<see cref="FieldItemPickup.PickupId"/>)。
        /// </summary>
        public List<string> pickedItemIds = new();

        /// <summary>
        /// 既読の会話行の ID(イベント・話者・本文のハッシュ)。SKIP が既読の行だけ飛ばせるように、
        /// 起動し直しても残す。
        /// </summary>
        public List<string> readLineIds = new();
    }

    [System.Serializable]
    public sealed class FlagEntry
    {
        public string key;
        public string value;
    }

    /// <summary>所持品1件。ロール済み個体は rolledStats を持ち、スタック品は空。</summary>
    [System.Serializable]
    public sealed class ItemEntry
    {
        /// <summary>アイテムのキー(<see cref="ItemData.key"/>)。復元時はこれで ItemCatalog から引く。</summary>
        public string itemKey;
        public int count;
        public List<RolledStat> rolledStats;

        /// <summary>即時使用食材の枠番号(0..2)。枠に入っていなければ -1。</summary>
        public int quickFoodSlot = -1;

        /// <summary>装備の枠番号(0..2)。装備していなければ -1。</summary>
        public int equipmentSlot = -1;
    }
}
