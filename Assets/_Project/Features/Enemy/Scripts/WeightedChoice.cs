using System;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 重みに比例した確率で候補を1つ選ぶ。敵が次に出す攻撃を選ぶのに使う。
    /// </summary>
    public static class WeightedChoice
    {
        /// <summary>
        /// <paramref name="weights"/> の並びから、重みに比例した確率で1つ選んで添字を返す。
        /// <paramref name="roll01"/> は [0,1] の乱数。重みの合計にこれを掛けた位置にある候補を選ぶ。
        /// 重みが0の候補は選ばない（乱数がちょうど1の時は、重みのある最後の候補になる）。重みの合計が0以下なら -1。
        /// </summary>
        public static int Pick(ReadOnlySpan<float> weights, float roll01)
        {
            float total = 0f;
            foreach (float weight in weights)
                total += weight;
            if (total <= 0f)
                return -1;

            float roll = roll01 * total;
            int lastWeighted = -1;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0f)
                    continue;
                if (roll < weights[i])
                    return i;
                roll -= weights[i];
                lastWeighted = i;
            }
            return lastWeighted;
        }
    }
}
