using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 1回のプレイ(「はじめから / 続きから」〜タイトルに戻るまで)の状態(モード・進行度・所持品・武器・拾った記録)をまとめて持つ。
    /// プレイを始めるたびに新しく作り、タイトルへ戻ったら捨てるので、前のプレイの状態が残ることはない。
    /// プレイしていない間(タイトルなど)は <see cref="Current"/> が null。
    /// </summary>
    public sealed class SessionState
    {
        // 条件を毎フレーム判定してもデリゲートを作り直さない。
        internal Func<string, string> GetFlag { get; }
        internal Func<string, bool> HasImportantItem { get; }

        public SessionState()
        {
            GetFlag = Progress.GetFlag;
            HasImportantItem = Inventory.HasImportantItem;
        }

        /// <summary>今のプレイの状態。プレイしていなければ null。</summary>
        public static SessionState Current { get; private set; }

        /// <summary>探索 / 会話 / 戦闘のどれを進めているかと、メニューを開いているか。</summary>
        public GameModeManager GameMode { get; } = new();

        /// <summary>進行度とフラグ。</summary>
        public ProgressManager Progress { get; } = new();

        /// <summary>所持品と、装備・即時食材の枠。</summary>
        public InventoryManager Inventory { get; } = new();

        /// <summary>入手ずみの武器と、選んでいる1本。</summary>
        public WeaponManager Weapons { get; } = new();

        /// <summary>フィールドで拾い済みのアイテム。</summary>
        public FieldItemManager PickedItems { get; } = new();

        /// <summary>空の状態で新しいプレイを始め、それを返す。前のプレイの状態は捨てる。</summary>
        public static SessionState Begin() => Current = new SessionState();

        /// <summary>プレイを終える(タイトルへ戻る)。</summary>
        public static void End() => Current = null;

        // ドメインリロード無しで Play を繰り返しても、前回のプレイを持ち越さない。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCurrent() => Current = null;
    }
}
