using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CreativeAI.UI
{
    /// <summary>
    /// 持ち物の一覧の1枠。所持品1つ分を見せ、クリックで選択、ドラッグで持ち運びを始める。
    /// </summary>
    public sealed class ItemSlot
        : BaseItemSlot,
            IPointerClickHandler,
            IBeginDragHandler,
            IDragHandler,
            IEndDragHandler
    {
        private ItemStack _itemStack;
        private ItemListView _controller;
        private CanvasGroup _dragCanvasGroup;
        private float _dragOriginalAlpha = 1f;
        private bool _dragging;

        [Header("印")]
        [SerializeField]
        private GameObject _equippedMarker;

        [SerializeField]
        private GameObject _craftAssignedMarker;

        [SerializeField]
        private GameObject _equippedDimOverlay;

        private bool _isEquipped;
        private bool _isCraftAssigned;

        protected override void Awake()
        {
            base.Awake();
            _controller = GetComponentInParent<ItemListView>();
        }

        private void OnEnable()
        {
            ItemSlotDragContext.Ended += OnDragEnded;
        }

        private void OnDisable()
        {
            FinishDragging();
            ItemSlotDragContext.Ended -= OnDragEnded;
        }

        /// <summary>所持品1つ分を入れ、装備中の印を更新する。null で空にする。</summary>
        public void SetItem(ItemStack stack)
        {
            _itemStack = stack;
            base.SetItem(stack?.Data, stack?.Count ?? 0);
            var equipment = SessionState.Current?.Inventory.Equipment;
            SetEquipped(stack != null && equipment != null && equipment.Contains(stack));
        }

        /// <summary>入っている所持品。空なら null。</summary>
        public ItemStack Stack => _itemStack;

        /// <summary>枠の外をクリックしたときに、選択中の拡大の固定を外すかを切り替える。</summary>
        public void SetReleaseSelectionOnOutsideClick(bool release)
        {
            if (Hover != null)
                Hover.SetReleaseLockOnOutsideClick(release);
        }

        /// <summary>クリックを一覧に伝えて選ぶ。左のダブルクリックは別の通知として伝える。</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && eventData.clickCount >= 2)
            {
                _controller.SelectSlotByDoubleClick(this);
                return;
            }

            _controller.SelectSlotByClick(this);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || _itemStack?.Data == null)
                return;

            if (
                !ItemSlotDragContext.Begin(
                    _itemStack,
                    ItemSlotDragOrigin.Inventory,
                    this,
                    eventData
                )
            )
                return;

            if (_controller != null)
                _controller.ClearSelection();
            if (_dragCanvasGroup == null)
                TryGetComponent(out _dragCanvasGroup);
            if (_dragCanvasGroup == null)
                _dragCanvasGroup = gameObject.AddComponent<CanvasGroup>();
            _dragOriginalAlpha = _dragCanvasGroup.alpha;
            _dragCanvasGroup.alpha = 0.45f;
            _dragging = true;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_dragging)
                ItemSlotDragContext.Move(eventData);
        }

        public void OnEndDrag(PointerEventData eventData) => FinishDragging();

        private void FinishDragging()
        {
            if (!_dragging)
                return;

            if (_dragCanvasGroup != null)
                _dragCanvasGroup.alpha = _dragOriginalAlpha;
            _dragging = false;
            ItemSlotDragContext.Clear();
        }

        private void OnDragEnded()
        {
            if (!_dragging)
                return;

            if (_dragCanvasGroup != null)
                _dragCanvasGroup.alpha = _dragOriginalAlpha;
            _dragging = false;
        }

        private void SetEquipped(bool isEquipped)
        {
            _isEquipped = isEquipped;
            ApplyMarkers();
        }

        /// <summary>調合の素材に割り当てた印を出すかどうかを決める。</summary>
        public void SetCraftAssigned(bool isAssigned)
        {
            _isCraftAssigned = isAssigned;
            ApplyMarkers();
        }

        // 装備中は印と暗幕を出す。調合に割り当てた印は、装備中でないときだけ出す
        private void ApplyMarkers()
        {
            _equippedMarker.SetActive(_isEquipped);
            _equippedDimOverlay.SetActive(_isEquipped);
            _craftAssignedMarker.SetActive(_isCraftAssigned && !_isEquipped);
        }
    }
}
