using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>会話の全スキップ(開発用)の状態。オンの間は文字送りと送り待ちを飛ばす(選択肢は手で選ぶ)。</summary>
    // 立てるのは Editor の DialogueDebugSkipHotkey だけ。InternalsVisibleTo は UI/AssemblyInfo.cs にまとめてある
    internal static class DialogueDebugSkip
    {
        public static bool Active { get; internal set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => Active = false;
    }
}
