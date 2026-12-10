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
            RefreshSelectionVisuals();
        }

        private void OnEnable()
        {
            ItemSlotDragContext.Ended += OnDragEnded;
            RefreshSelectionVisuals();
        }

        private void OnDisable()
        {
            FinishDragging();
            ItemSlotDragContext.Ended -= OnDragEnded;
        }

        public void SetItem(ItemStack stack)
        {
            _itemStack = stack;
            base.SetItem(stack?.Data, stack?.Count ?? 0);
            var equipment = SessionState.Current?.Inventory.Equipment;
            SetEquipped(stack != null && equipment != null && equipment.Contains(stack));
        }

        public ItemStack Stack => _itemStack;

        public void SetReleaseSelectionOnOutsideClick(bool release)
        {
            if (Hover != null)
                Hover.SetReleaseLockOnOutsideClick(release);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_controller != null)
            {
                if (
                    eventData.button == PointerEventData.InputButton.Left
                    && eventData.clickCount >= 2
                )
                {
                    _controller.SelectSlotByDoubleClick(this);
                    return;
                }

                _controller.SelectSlotByClick(this);
                return;
            }

            Select();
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

        protected override void RefreshSelectionVisuals()
        {
            if (FrameView != null)
                FrameView.SetSelected(_isSlotSelected);
        }

        private void SetEquipped(bool isEquipped)
        {
            _isEquipped = isEquipped;
            ApplyMarkers();
        }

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
