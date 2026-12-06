using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ミニマップ・全画面マップに印を出す敵の一覧(イベントで追わせている敵など)。動く敵なので、位置は毎回その Transform から読む。
    /// 固定の目的地を示す <see cref="MapPin"/> とは別で、マップ側(MapPinIconPool)が別の記号で描く。
    /// </summary>
    public static class MapEnemyMarkers
    {
        private static readonly List<Transform> s_active = new();

        /// <summary>今マップに出している敵。</summary>
        public static IReadOnlyList<Transform> Active => s_active;

        /// <summary>印を出し始める。すでに出していれば何もしない。</summary>
        public static void Add(Transform enemy)
        {
            if (!s_active.Contains(enemy))
                s_active.Add(enemy);
        }

        /// <summary>印を消す。</summary>
        public static void Remove(Transform enemy) => s_active.Remove(enemy);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => s_active.Clear();
    }
}
