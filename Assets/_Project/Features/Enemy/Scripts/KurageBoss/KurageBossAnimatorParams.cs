using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲボスの AnimatorController(KurageBossAnimator)のパラメータ名。
    /// 文字列の直書きを散らさず、ここを唯一の対応表にする。Animator 側で名前を変えたらここも変える。
    /// </summary>
    public static class KurageBossAnimatorParams
    {
        /// <summary>移動の向き(-1 で左移動、+1 で右移動のクリップ)。</summary>
        public static readonly int MoveDirection = Animator.StringToHash("MoveDirection");

        public static readonly int Stab = Animator.StringToHash("Stab");
        public static readonly int Drill = Animator.StringToHash("Drill");
        public static readonly int Ring = Animator.StringToHash("Ring");

        /// <summary>
        /// 的当て・バリアの間、わっか投げの触手を掲げた所で止めた構えを取るか(Bool)。
        /// バリアは的当ての構えのクリップを流用するため、同じ引数を立てる。
        /// </summary>
        public static readonly int TargetPose = Animator.StringToHash("TargetPose");

        /// <summary>
        /// 的を全部壊された（Trigger）。構えを解く時、これが立っていれば怯み、立っていなければ（時間切れで大技へ移った時）そのまま移動へ戻る。
        /// </summary>
        public static readonly int TargetsCleared = Animator.StringToHash("TargetsCleared");

        /// <summary>怯み・死亡はクリップが後から来る。ステートとパラメータだけ先に用意してある。</summary>
        public static readonly int Flinch = Animator.StringToHash("Flinch");
        public static readonly int Die = Animator.StringToHash("Die");
    }
}
