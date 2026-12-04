namespace CreativeAI.Gameplay
{
    /// <summary>
    /// いま、そのイベントを発火できる条件が揃っているか(進行度・フラグ・所持品・1回きりの見終え)。
    /// 自動で発火する <see cref="EventTrigger"/> と、キーで発火するインタラクタが同じ判定を使う。
    /// </summary>
    public static class EventAvailability
    {
        /// <summary>条件を満たすか。プレイ中でなければ(<see cref="SessionState.Current"/> が無ければ) false。</summary>
        public static bool IsMet(EventDefinition ev)
        {
            var session = SessionState.Current;
            if (ev == null || session == null)
                return false;

            var progress = session.Progress;
            return ev.ConditionsMet(
                progress.Progress,
                progress.GetFlag,
                session.Inventory.HasImportantItem
            );
        }
    }
}
