namespace CreativeAI.Gameplay
{
    /// <summary>
    /// イベント中に、主人公へ身構える姿勢(ガードの構え)を取らせたり解いたりする command。
    /// 会話の途中で「警戒している」ことを見せるために使う。解き忘れても、イベントの終わりに <see cref="EventPlayer"/> が解く。
    /// </summary>
    public static class EventPlayerStance
    {
        /// <summary>主人公に構えを取らせる command(arg なし)。</summary>
        public const string GuardCommand = "player.guard";

        /// <summary>主人公の構えを解く command(arg なし)。</summary>
        public const string GuardEndCommand = "player.guardEnd";

        /// <summary>構えを取らせる。主人公がまだいなければ何もしない。</summary>
        public static void Guard() => SetGuard(true);

        /// <summary>構えを解く。主人公がまだいなければ何もしない。</summary>
        public static void GuardEnd() => SetGuard(false);

        private static void SetGuard(bool on)
        {
            var player = PlayerRegistry.Current;
            if (player == null)
                return;
            // モデルを持たない主人公(テスト用など)では何もしない。
            var model = player.GetComponentInChildren<PlayerModel>(true);
            if (model != null)
                model.Animator.SetBool(PlayerAnimatorParams.IsGuarding, on);
        }
    }
}
