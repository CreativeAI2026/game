using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// イベント中に、主人公へ身構える姿勢(ガードの構え・剣の構え)を取らせたり解いたりする command。
    /// ガードは会話の途中で「警戒している」ことを、剣の構えは戦う前の気迫を見せるために使う。
    /// 解き忘れても、イベントの終わりに <see cref="EventPlayer"/> が解く。
    /// </summary>
    public static class EventPlayerStance
    {
        /// <summary>主人公に構えを取らせる command(arg なし)。</summary>
        public const string GuardCommand = "player.guard";

        /// <summary>主人公の構えを解く command(arg なし)。</summary>
        public const string GuardEndCommand = "player.guardEnd";

        /// <summary>主人公に剣を構えさせる command(arg なし)。</summary>
        public const string ReadyCommand = "player.ready";

        /// <summary>主人公の剣の構えを解く command(arg なし)。</summary>
        public const string ReadyEndCommand = "player.readyEnd";

        /// <summary>剣を構えさせる。主人公がまだいなければ何もしない。</summary>
        public static void Ready() => SetBool(PlayerAnimatorParams.SwordReady, true);

        /// <summary>剣の構えを解く。主人公がまだいなければ何もしない。</summary>
        public static void ReadyEnd() => SetBool(PlayerAnimatorParams.SwordReady, false);

        /// <summary>
        /// 主人公の Animator が、ガードか剣の構えを取っているか。構えた手を会話の身振りで動かさないために使う。
        /// </summary>
        public static bool IsHolding(Animator animator) =>
            animator != null
            && (
                animator.GetBool(PlayerAnimatorParams.IsGuarding)
                || animator.GetBool(PlayerAnimatorParams.SwordReady)
            );

        /// <summary>構えを取らせる。主人公がまだいなければ何もしない。</summary>
        public static void Guard() => SetBool(PlayerAnimatorParams.IsGuarding, true);

        /// <summary>構えを解く。主人公がまだいなければ何もしない。</summary>
        public static void GuardEnd() => SetBool(PlayerAnimatorParams.IsGuarding, false);

        private static void SetBool(int parameter, bool on)
        {
            var player = PlayerRegistry.Current;
            if (player == null)
                return;
            // モデルを持たない主人公(テスト用など)では何もしない。
            var model = player.GetComponentInChildren<PlayerModel>(true);
            if (model != null)
                model.Animator.SetBool(parameter, on);
        }
    }
}
