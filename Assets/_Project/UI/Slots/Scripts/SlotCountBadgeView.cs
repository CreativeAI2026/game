using CreativeAI.Gameplay;
using TMPro;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// スロットの個数バッジ。2個以上重ねられる物を2個以上持っているときだけ個数を出す。
    /// 位置と大きさは Prefab のアンカーで枠の右下寄りに合わせてある。
    /// </summary>
    public sealed class SlotCountBadgeView : MonoBehaviour
    {
        [SerializeField]
        private RectTransform _container;

        [SerializeField]
        private TMP_Text _countText;

        public static bool ShouldShowCount(ItemData item, int count) =>
            item != null && item.MaxStack > 1 && count > 1;

        public void SetCount(ItemData item, int count)
        {
            bool visible = ShouldShowCount(item, count);
            if (visible)
                _countText.SetText("{0}", count);
            _container.gameObject.SetActive(visible);
        }
    }
}
