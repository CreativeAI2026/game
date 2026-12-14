using System.Collections;
using CreativeAI.Gameplay;

namespace CreativeAI.Tests
{
    /// <summary>
    /// 決着しない戦闘。<see cref="EventPlayer"/> に渡すと、battle ステップで止まり、イベントを再生中のままにできる。
    /// </summary>
    public sealed class EndlessEventBattle : IEventBattle
    {
        public IEnumerator Fight(string encounterId)
        {
            yield return null;
        }
    }
}
