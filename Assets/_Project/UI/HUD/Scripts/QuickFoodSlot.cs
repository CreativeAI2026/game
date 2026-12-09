using System;
using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 即時食材バー(<see cref="QuickFoodBarView"/>)の1枠。セットされた食材と所持数を見せ、左クリックを通知する。
    /// </summary>
    [RequireComponent(typeof(Button), typeof(Image))]
    public sealed class QuickFoodSlot : BaseItemSlot, IPointerClickHandler
    {
        private const float EmptyIconAlpha = 0f;

        [SerializeField]
        [Tooltip("空のときに出すもの")]
        private GameObject _emptyObject;

        private ItemStack _stack;

        /// <summary>左クリック(ダブルクリックの2回目は除く)されたときに呼ばれる。</summary>
        public event Action<QuickFoodSlot> Clicked;

        /// <summary>表示中の所持品。空なら null。</summary>
        public ItemStack Stack => _stack;

        /// <summary>所持品1つ分を表示する。</summary>
        public void SetStack(ItemStack stack)
        {
            _stack = stack;
            SetItem(stack?.Data, stack?.Count ?? 0);
        }

        protected override void Refresh()
        {
            if (IconView != null)
                IconView.SetEmptyAlpha(EmptyIconAlpha);
            base.Refresh();
            if (_emptyObject != null)
                _emptyObject.SetActive(_item == null || _item.icon == null);
        }

        /// <summary>空にする。</summary>
        public override void Clear()
        {
            _stack = null;
            base.Clear();
        }

        /// <summary>表示中の所持品の数を表示し直す。<see cref="Stack"/> があるときだけ呼ぶ。</summary>
        public void UpdateCount()
        {
            SetCount(_stack.Count);
        }

        /// <summary>左クリック1回で Clicked を出す(ダブルクリックの2回目は無視する)。</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || eventData.clickCount >= 2)
                return;

            Clicked?.Invoke(this);
        }
    }
}
