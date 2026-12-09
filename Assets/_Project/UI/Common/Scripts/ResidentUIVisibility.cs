using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// 常駐UIの出し入れ。GameObject ごと止めると購読が切れるため、CanvasGroup で生かしたまま隠す。
    /// </summary>
    public static class ResidentUIVisibility
    {
        /// <summary>自分の CanvasGroup を返す。無ければ付ける(Prefab に置き忘れても隠せるように)。</summary>
        public static CanvasGroup GetOrAddGroup(GameObject owner) =>
            owner.TryGetComponent(out CanvasGroup group)
                ? group
                : owner.AddComponent<CanvasGroup>();

        public static void SetShown(this CanvasGroup group, bool shown)
        {
            group.alpha = shown ? 1f : 0f;
            group.interactable = shown;
            group.blocksRaycasts = shown;
        }

        public static bool IsShown(this CanvasGroup group) => group.alpha > 0f;
    }
}
