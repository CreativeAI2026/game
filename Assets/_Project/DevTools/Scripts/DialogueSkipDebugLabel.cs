using CreativeAI.UI;
using UnityEngine;

namespace CreativeAI.DevTools
{
    /// <summary>
    /// 会話の全スキップ（F1）がオンの間、画面の上に表示する。切り替えは Editor の DialogueDebugSkipHotkey が行う。
    /// 起動時に自動で常駐するので、シーンへ置く必要はない。開発用ビルドとエディタでだけ動く。
    /// </summary>
    public sealed class DialogueSkipDebugLabel : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!Debug.isDebugBuild)
                return;

            var go = new GameObject(nameof(DialogueSkipDebugLabel));
            DontDestroyOnLoad(go);
            go.AddComponent<DialogueSkipDebugLabel>();
        }

        private void OnGUI()
        {
            if (DialogueDebugSkip.Active)
                DebugStatusLabel.Draw(DebugStatusLabel.DialogueSkipSlot, "TALK SKIP ON (F1)");
        }
    }
}
