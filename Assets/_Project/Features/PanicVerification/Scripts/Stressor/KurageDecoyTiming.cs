namespace CreativeAI.Gameplay
{
    /// <summary>影の触手を、いつ出すか（<see cref="KurageTentacleWithDecoyPattern"/>）。</summary>
    public enum KurageDecoyTiming
    {
        /// <summary>本物の触手が出るたびに、同時に1回出す。回数は本物に合わせる。</summary>
        SameAsReal,

        /// <summary>決めた回数を、決めた間隔で出す。</summary>
        Interval,
    }
}
