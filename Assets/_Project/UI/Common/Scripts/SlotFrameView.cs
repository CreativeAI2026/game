using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>枠の役割。役割ごとに枠の画像が変わる。</summary>
    public enum SlotFrameRole
    {
        Item,
        ItemSet,
    }

    /// <summary>
    /// アイテム枠の枠画像を、役割・選択・個数表示の有無に合わせて切り替える。
    /// </summary>
    public sealed class SlotFrameView : MonoBehaviour
    {
        [Header("References")]
        [SerializeField]
        private Image _frame;

        [Header("Sprites")]
        [SerializeField]
        private Sprite _normalSprite;

        [SerializeField]
        private Sprite _selectedSprite;

        [SerializeField]
        private Sprite _itemSetSprite;

        [SerializeField]
        private Sprite _itemWithCountSprite;

        [SerializeField]
        private Sprite _itemSetSelectedSprite;

        [SerializeField]
        private Sprite _itemWithCountSelectedSprite;

        [Header("Slot Type")]
        [SerializeField]
        private SlotFrameRole _role = SlotFrameRole.Item;

        private bool _selected;
        private bool _hasVisibleCount;

        /// <summary>個数を表示しているか。</summary>
        public bool HasVisibleCount => _hasVisibleCount;

        /// <summary>いま枠に出している画像。</summary>
        public Sprite CurrentSprite => _frame != null ? _frame.sprite : null;

        private void OnEnable() => ApplyVisual();

        /// <summary>選択中の見た目にするかを切り替える。</summary>
        public void SetSelected(bool selected)
        {
            _selected = selected;
            ApplyVisual();
        }

        /// <summary>中身に合わせて、個数ありの枠にするかを決める。</summary>
        public void SetContent(ItemData item, int count)
        {
            _hasVisibleCount = SlotCountBadgeView.ShouldShowCount(item, count);
            ApplyVisual();
        }

        /// <summary>枠の役割を変える。</summary>
        public void SetRole(SlotFrameRole role)
        {
            _role = role;
            ApplyVisual();
        }

        /// <summary>今の役割・状態で出すべき枠の画像。</summary>
        public Sprite ResolveSprite()
        {
            if (_role == SlotFrameRole.ItemSet)
                return _selected && _itemSetSelectedSprite != null
                    ? _itemSetSelectedSprite
                    : _itemSetSprite;
            if (_selected && _hasVisibleCount && _itemWithCountSelectedSprite != null)
                return _itemWithCountSelectedSprite;
            if (_selected)
                return _selectedSprite;
            if (_hasVisibleCount)
                return _itemWithCountSprite;
            return _normalSprite;
        }

        private void ApplyVisual()
        {
            // その役割・状態の画像が無ければ、今の見た目のままにする
            Sprite sprite = ResolveSprite();
            if (sprite == null)
                return;

            _frame.sprite = sprite;
            _frame.type = Image.Type.Simple;
            _frame.color = Color.white;
        }
    }
}
