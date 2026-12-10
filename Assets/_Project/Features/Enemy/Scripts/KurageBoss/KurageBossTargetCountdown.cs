using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>的当て攻撃の、制限時間の進み具合。</summary>
    public enum KurageBossTargetCountdownResult
    {
        /// <summary>まだ時間があり、的も残っている。</summary>
        Running,

        /// <summary>時間内に的を全部壊した。</summary>
        Cleared,

        /// <summary>的を壊し切る前に時間が切れた。</summary>
        TimedOut,
    }

    /// <summary>
    /// 的当て攻撃の「制限時間内に的を全部壊したか」の判定。時間と残りの的の数だけを持つ。
    /// 的の見た目や動き、ダメージは <see cref="KurageBossTargetAttack"/> の担当。
    /// </summary>
    public sealed class KurageBossTargetCountdown
    {
        /// <summary>残りの的の数。</summary>
        public int RemainingTargets { get; private set; }

        /// <summary>残り時間（秒）。</summary>
        public float RemainingSeconds { get; private set; }

        /// <summary>今の結果。<see cref="KurageBossTargetCountdownResult.Running"/> 以外になったら、その後は変わらない。</summary>
        public KurageBossTargetCountdownResult Result { get; private set; } =
            KurageBossTargetCountdownResult.Running;

        public KurageBossTargetCountdown(int targetCount, float timeLimit)
        {
            Assert.IsTrue(targetCount > 0, "的の数は1以上にする");
            RemainingTargets = targetCount;
            RemainingSeconds = timeLimit;
        }

        /// <summary>的を1つ壊した。時間切れの後に壊しても数えない。</summary>
        public KurageBossTargetCountdownResult BreakTarget()
        {
            if (Result != KurageBossTargetCountdownResult.Running)
                return Result;

            RemainingTargets--;
            if (RemainingTargets <= 0)
                Result = KurageBossTargetCountdownResult.Cleared;
            return Result;
        }

        /// <summary>時間を進める。</summary>
        public KurageBossTargetCountdownResult Tick(float deltaTime)
        {
            if (Result != KurageBossTargetCountdownResult.Running)
                return Result;

            RemainingSeconds = Mathf.Max(0f, RemainingSeconds - deltaTime);
            if (RemainingSeconds <= 0f)
                Result = KurageBossTargetCountdownResult.TimedOut;
            return Result;
        }
    }
}
