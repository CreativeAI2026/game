using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// いま戦っているボスを、常駐 UI(ボスHPバー)など「ボスシーンの外」から参照するための窓口。
    /// BattleEncounter はボスシーンに、UI はシーンをまたいで常駐するため、互いを Inspector で繋げない。
    /// BattleEncounter が戦闘開始で登録し、決着・破棄で解除する。戦闘外は <see cref="Current"/> が null。
    /// </summary>
    public static class BossBattleRegistry
    {
        /// <summary>戦闘中のボス。戦闘外なら null。</summary>
        public static EnemyStatus Current { get; private set; }

        /// <summary>ボスが登録・解除されたときに通知(解除時は null)。</summary>
        public static event Action<EnemyStatus> Changed;

        /// <summary>戦闘を始めたボスを登録し、<see cref="Changed"/> で知らせる。</summary>
        public static void Register(EnemyStatus boss)
        {
            Current = boss;
            Changed?.Invoke(boss);
        }

        /// <summary>登録中のボスが <paramref name="boss"/> なら解除し、null で知らせる。別のボスなら何もしない。</summary>
        public static void Unregister(EnemyStatus boss)
        {
            if (Current != boss)
                return;
            Current = null;
            Changed?.Invoke(null);
        }

        // ドメインリロード無しで Play を繰り返したときに、前回のボスや購読が残らないようにする
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Current = null;
            Changed = null;
        }
    }
}
