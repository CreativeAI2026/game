#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using CreativeAI.Gameplay;
using CreativeAI.DevTools;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// イベント定義から、そのイベントが発火する直前の <see cref="DevState"/> を組み立てる。
    /// 発火条件(進行度・フラグ・大事なもの)を満たす値を入れ、それ以前のイベントで渡される武器・アイテムも持たせる。
    /// 選択肢のフラグは前のイベントの選び方で変わるため推測せず、対象イベントの条件に書かれたものだけを入れる。
    /// それ以前のイベントのうち、対象イベントのフラグの条件と食い違うもの(別ルート)の報酬は入れない。
    /// </summary>
    public static class DevStateBuilder
    {
        /// <summary>イベントの発火に必要な進行度。progress 条件が無ければ -1。</summary>
        public static int StartProgress(EventDefinition ev)
        {
            if (ev == null)
                return -1;
            foreach (var condition in ev.Conditions)
                if (
                    condition != null
                    && condition.Type == ConditionType.Progress
                    && !condition.Negated
                )
                    // 範囲(min / max)は、満たす最小の進行度(下限なしなら 0)。
                    return condition.IsRange ? Math.Max(0, condition.Min) : condition.ProgressValue;
            return -1;
        }

        /// <summary>発火に必要な進行度の昇順(同じなら id 順)に並べる。</summary>
        public static List<EventDefinition> SortByProgress(IEnumerable<EventDefinition> events) =>
            events
                .Where(ev => ev != null)
                .OrderBy(StartProgress)
                .ThenBy(ev => ev.Id, StringComparer.Ordinal)
                .ToList();

        /// <summary>イベントの発火直前の状態を作る。開始位置は入れない(呼び出し側で決める)。</summary>
        /// <param name="target">この発火直前の状態にする</param>
        /// <param name="all">全イベント(それ以前のイベントの判定に使う)</param>
        public static DevState ForEvent(EventDefinition target, IEnumerable<EventDefinition> all)
        {
            int targetProgress = StartProgress(target);
            var state = new DevState
            {
                eventId = target.Id,
                progress = Math.Max(0, targetProgress),
            };

            var flags = new List<DevState.FlagEntry>();
            var items = new List<string>();
            var weapons = new List<string>();

            foreach (var condition in target.Conditions)
            {
                // 「〜でないとき」の条件は、既定の状態(未設定・未所持)でそのまま満たすので入れない。
                if (condition == null || condition.Negated)
                    continue;
                if (condition.Type == ConditionType.Flag)
                    flags.Add(
                        new DevState.FlagEntry
                        {
                            key = condition.FlagKey,
                            value = condition.FlagValue,
                        }
                    );
                else if (condition.Type == ConditionType.HasItem)
                    items.Add(condition.ItemKey);
            }

            // 同じ進行度で先に見終えているはずの 1 回きりのイベント(進行度を進めないもの)は、見終えた印を付ける。
            // 付けないと、その場所の「調べる」のピンや発火がやり直しで残ってしまう。
            var seen = new HashSet<EventDefinition>(); // 同じ進行度で見終えた扱いにしたもの(報酬も持たせる)
            bool reachedTarget = false;
            foreach (var earlier in SortByProgress(all))
            {
                if (ReferenceEquals(earlier, target))
                {
                    reachedTarget = true;
                    continue;
                }
                if (
                    !reachedTarget
                    && StartProgress(earlier) == targetProgress
                    && earlier.Repeat == EventRepeat.Once
                    && !earlier.AdvancesProgress
                )
                {
                    seen.Add(earlier);
                    flags.Add(
                        new DevState.FlagEntry
                        {
                            key = ProgressFlags.Seen(earlier.Id),
                            value = ProgressFlags.SeenValue,
                        }
                    );
                }
            }

            foreach (var earlier in SortByProgress(all))
            {
                if (
                    ReferenceEquals(earlier, target)
                    || (StartProgress(earlier) >= targetProgress && !seen.Contains(earlier))
                    || IsOtherRoute(earlier, target)
                )
                    continue;
                foreach (var step in earlier.Steps)
                {
                    if (step == null)
                        continue;
                    if (step.Kind == StepKind.GiveItem)
                        items.Add(step.ItemKey);
                    else if (step.Kind == StepKind.GiveWeapon)
                        weapons.Add(step.WeaponKey);
                }
            }

            state.flags = flags.ToArray();
            state.importantItems = Distinct(items);
            state.weapons = Distinct(weapons);
            return state;
        }

        /// <summary>
        /// 前のイベントが、対象イベントと別ルートか。対象が「キー = 値」を求めているのに、
        /// 前のイベントが同じキーに別の値を求めている、または同じ値でないことを求めているなら別ルート。
        /// </summary>
        public static bool IsOtherRoute(EventDefinition earlier, EventDefinition target)
        {
            foreach (var need in target.Conditions)
            {
                if (need == null || need.Negated || need.Type != ConditionType.Flag)
                    continue;
                foreach (var other in earlier.Conditions)
                {
                    if (other == null || other.Type != ConditionType.Flag)
                        continue;
                    if (other.FlagKey != need.FlagKey)
                        continue;
                    var sameValue = other.FlagValue == need.FlagValue;
                    if (other.Negated == sameValue)
                        return true;
                }
            }
            return false;
        }

        private static string[] Distinct(IEnumerable<string> keys) =>
            keys.Where(key => !string.IsNullOrEmpty(key))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
    }
}
#endif
