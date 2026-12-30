using System;

namespace CreativeAI.Gameplay
{
    /// <summary>ゲームがいま何を進めているか。メニューを開いているかは別(<see cref="GameModeManager.IsMenuOpen"/>)。</summary>
    public enum GameMode
    {
        /// <summary>フィールドを探索している。</summary>
        Field,

        /// <summary>会話イベントを再生している(操作不能)。</summary>
        Dialogue,

        /// <summary>戦っている。会話イベントの battle ステップもこれになる。</summary>
        Battle,
    }

    /// <summary>
    /// ゲームの進行の状態(探索 / 会話 / 戦闘)と、メニューを開いているかを持つ状態機械(<see cref="SessionState"/> が持つ)。
    /// 状態を変えられるのはここだけで、外からは「会話を始めたい」「戦闘が終わった」のように要求する。
    /// 要求を受けてよいかの判定と、戦闘が終わったあとの戻り先もここが決める。
    ///
    /// 遷移:
    /// - 探索 ⇄ 会話: 会話はメニューを閉じた探索中からだけ始まる。終われば探索へ。
    /// - 探索 / 会話 → 戦闘: 戦闘は探索中か会話中に始まる。終われば始まる前の状態へ戻る(会話の途中で探索を挟まない)。
    /// - メニュー: 探索中にだけ開ける。開いている間も進行の状態は探索のまま。戦闘が始まったら閉じる。
    /// </summary>
    public sealed class GameModeManager
    {
        /// <summary>今のプレイの進行の状態。プレイ中でなければ(タイトルなど) Field 扱い。</summary>
        public static GameMode Current => SessionState.Current?.GameMode.Mode ?? GameMode.Field;

        /// <summary>今のプレイでメニューを開いているか。プレイ中でなければ false。</summary>
        public static bool MenuOpen => SessionState.Current?.GameMode.IsMenuOpen ?? false;

        /// <summary>プレイヤーが自由に動けるか(探索中でメニューも開いていない)。プレイ中でなければ true。</summary>
        public static bool PlayerCanAct => SessionState.Current?.GameMode.CanPlayerAct ?? true;

        /// <summary>今の進行の状態。</summary>
        public GameMode Mode { get; private set; } = GameMode.Field;

        /// <summary>メニュー(キャラ / インベ / セーブ / 合成 / マップのパネル)を開いているか。</summary>
        public bool IsMenuOpen { get; private set; }

        /// <summary>探索中でメニューも開いていないか。</summary>
        public bool CanPlayerAct => Mode == GameMode.Field && !IsMenuOpen;

        /// <summary>
        /// 戦闘に入らず敵に追われている間(イベントで出した敵から逃げているとき)か。
        /// 動けるのは探索中と同じだが、戦闘と同じくメニューは開けず、セーブもできない。
        /// </summary>
        public bool IsPursued { get; private set; }

        /// <summary>
        /// 戦闘が終わってから、次に戦闘か追跡が始まるまでの間か。
        /// 倒した敵の攻撃が残っていてもプレイヤーに効かないようにするために使う(<see cref="PlayerStatus"/>)。
        /// 追ってくる敵は戦闘にせず襲ってくるので、「戦闘中でない」では代わりにならない。
        /// </summary>
        public bool IsAfterBattle { get; private set; }

        /// <summary>進行の状態かメニューの開閉が変わったら通知。購読側は読み直す。</summary>
        public event Action Changed;

        // 戦闘が終わったら戻る状態(探索か会話)
        private GameMode _modeAfterBattle = GameMode.Field;

        /// <summary>メニューを開けるなら開いた扱いにして true。探索中でなければ false。既に開いていれば true。</summary>
        public bool TryOpenMenu()
        {
            if (Mode != GameMode.Field || IsPursued)
                return false;
            if (!IsMenuOpen)
            {
                IsMenuOpen = true;
                Changed?.Invoke();
            }
            return true;
        }

        /// <summary>追われている状態にする/やめる。始めるとメニューは閉じる。</summary>
        public void SetPursued(bool pursued)
        {
            if (IsPursued == pursued)
                return;
            IsPursued = pursued;
            if (pursued)
            {
                IsMenuOpen = false;
                IsAfterBattle = false;
            }
            Changed?.Invoke();
        }

        /// <summary>メニューを閉じた扱いにする。</summary>
        public void CloseMenu()
        {
            if (!IsMenuOpen)
                return;
            IsMenuOpen = false;
            Changed?.Invoke();
        }

        /// <summary>会話を始められるなら会話にして true。会話はメニューを閉じた探索中からだけ始まる。</summary>
        public bool TryStartDialogue()
        {
            if (!CanPlayerAct)
                return false;
            SetMode(GameMode.Dialogue);
            return true;
        }

        /// <summary>
        /// 会話を終えて探索へ戻す。会話の battle の途中で打ち切られたときは、戦闘が終わったら探索へ戻す。
        /// </summary>
        public void EndDialogue()
        {
            if (Mode == GameMode.Dialogue)
                SetMode(GameMode.Field);
            else if (Mode == GameMode.Battle)
                _modeAfterBattle = GameMode.Field;
        }

        /// <summary>戦闘を始められるなら戦闘にして true。探索中か会話中なら始まり、メニューを開いていれば閉じる。</summary>
        public bool TryStartBattle()
        {
            if (Mode == GameMode.Battle)
                return false;
            _modeAfterBattle = Mode;
            IsMenuOpen = false;
            IsAfterBattle = false;
            Mode = GameMode.Battle;
            Changed?.Invoke();
            return true;
        }

        /// <summary>戦闘を終え、始まる前の状態(探索か会話)へ戻す。</summary>
        public void EndBattle()
        {
            if (Mode != GameMode.Battle)
                return;
            // 追われている間に戦闘が終わったときは、追ってくる敵の攻撃を効かせたままにする
            IsAfterBattle = !IsPursued;
            SetMode(_modeAfterBattle);
        }

        private void SetMode(GameMode mode)
        {
            if (mode == Mode)
                return;
            Mode = mode;
            Changed?.Invoke();
        }
    }
}
