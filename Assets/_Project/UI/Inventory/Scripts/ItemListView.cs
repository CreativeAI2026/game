using System.Collections;
using System.Collections.Generic;
using CreativeAI.Gameplay;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 持ち物をタブごとに並べて選ばせる一覧。インベントリ・キャラクター・調合の各画面で使う。
    /// </summary>
    public sealed class ItemListView : MonoBehaviour
    {
        /// <summary>一覧を並べ直したときのスクロール位置の扱い。</summary>
        public enum ScrollRefreshMode
        {
            KeepPosition,
            ScrollToTop,
        }

        [SerializeField]
        private bool _selectFirstSlotOnRefresh = true;

        [SerializeField]
        [Tooltip("選んでいるスロットを、一覧の外をクリックしたら選択解除するか")]
        private bool _releaseSelectionOnOutsideClick = true;

        [Header("Tab")]
        [SerializeField]
        private ItemCategoryTabs _tabGroup;

        [Header("Slots")]
        [SerializeField]
        private Transform _slotsRoot;

        [SerializeField]
        private GameObject _slotPrefab;

        [Header("Detail")]
        [SerializeField]
        private ItemDetailView _detailPanel;

        [SerializeField]
        private bool _showOnlyBaseItems = false;

        /// <summary>スロットをクリックで選んだとき。</summary>
        public event System.Action<ItemStack> OnSlotClicked;

        /// <summary>スロットをダブルクリックしたとき。</summary>
        public event System.Action<ItemStack> OnSlotDoubleClicked;

        /// <summary>選んでいるスロットを決定キーで決めたとき。</summary>
        public event System.Action<ItemStack> OnSlotSubmitted;

        /// <summary>選んでいるアイテム。未選択なら null。</summary>
        public ItemStack SelectedStack => _selectedStack;

        /// <summary>選んでいるアイテムが変わったとき(選択を外したときは null)。</summary>
        public event System.Action<ItemStack> SelectionChanged;

        /// <summary>
        /// 並べるアイテムを画面側で決めるときに設定する。未設定なら所持品をタブで絞る。
        /// </summary>
        public System.Func<List<ItemStack>> ItemsProvider { private get; set; }

        private bool _navigationDisabled;
        private bool _interactionEnabled = true;
        private bool _previousSendNavigationEvents;
        private bool _started;
        private Coroutine _resetRoutine;
        private ItemSlot _currentSelectedSlot;
        private ItemStack _selectedStack;
        private readonly List<ItemSlot> _visibleSlots = new();
        private readonly HashSet<ItemStack> _craftAssignedStacks = new();
        private ItemSlotPool _slotPool;

        /// <summary>操作を受け付けるか。止めるとキー操作の対象からも外れる。</summary>
        public void SetInteractionEnabled(bool enabled)
        {
            _interactionEnabled = enabled;
            if (!enabled)
                SlotKeyboardFocus.Release(this);
        }

        private ItemSlotPool SlotPool =>
            _slotPool ??= new ItemSlotPool(_slotsRoot, _slotPrefab, this);

        private void Awake()
        {
            if (_tabGroup != null)
                _tabGroup.Selected += OnTabSelected;
        }

        private void Start()
        {
            _started = true;
            RefreshCurrentTab(ScrollRefreshMode.ScrollToTop);
        }

        private void OnEnable()
        {
            if (!_started)
                return;

            StopResetRoutine();
            _resetRoutine = StartCoroutine(ResetViewNextFrame());
        }

        private void OnDisable()
        {
            StopResetRoutine();
            KillScrollTween();
            RestoreNavigation();
        }

        private void OnDestroy()
        {
            KillScrollTween();
            RestoreNavigation();

            if (_tabGroup != null)
                _tabGroup.Selected -= OnTabSelected;
        }

        /// <summary>今のタブの一覧を、スクロール位置を保ったまま並べ直す。</summary>
        public void RefreshCurrentTab() => RefreshCurrentTab(ScrollRefreshMode.KeepPosition);

        /// <summary>渡したアイテムで一覧を並べ直す。</summary>
        public void SetItems(List<ItemStack> items, ScrollRefreshMode scrollMode) =>
            RefreshSlots(FilterVisibleItems(items), scrollMode);

        private void RefreshCurrentTab(ScrollRefreshMode scrollMode)
        {
            ItemCategory? category =
                _tabGroup != null ? _tabGroup.CurrentCategory ?? _tabGroup.GetCategory(0) : null;
            SetItems(ResolveItems(category), scrollMode);
        }

        private IEnumerator ResetViewNextFrame()
        {
            yield return null;

            ResetViewState();
            _resetRoutine = null;
        }

        private void StopResetRoutine()
        {
            if (_resetRoutine == null)
                return;

            StopCoroutine(_resetRoutine);
            _resetRoutine = null;
        }

        private void OnTabSelected(ItemCategory category) =>
            SetItems(ResolveItems(category), ScrollRefreshMode.ScrollToTop);

        private List<ItemStack> ResolveItems(ItemCategory? category)
        {
            if (ItemsProvider != null)
                return ItemsProvider();

            var inventory = SessionState.Current?.Inventory;
            if (inventory == null)
                return null;

            return category.HasValue ? inventory.GetItemsByCategory(category.Value) : null;
        }

        private List<ItemStack> FilterVisibleItems(List<ItemStack> items)
        {
            if (items == null)
                return null;

            if (!_showOnlyBaseItems)
                return items;

            return items.FindAll(stack => stack?.Data != null && stack.Data.IsBaseMaterial);
        }

        private const float InitialSlotScale = 0f;
        private Tween _scrollTween;

        private void RefreshSlots(List<ItemStack> items, ScrollRefreshMode scrollMode)
        {
            KillScrollTween();
            var scrollRect = GetScrollRect();
            float previousVerticalPosition =
                scrollRect != null ? scrollRect.verticalNormalizedPosition : 1f;
            float previousHorizontalPosition =
                scrollRect != null ? scrollRect.horizontalNormalizedPosition : 0f;
            ClearSlots();

            if (_slotsRoot == null || _slotPrefab == null || items == null)
            {
                ClearSelectionAfterRefresh();
                return;
            }

            int index = 0;
            foreach (var stack in items)
            {
                if (stack == null)
                    continue;

                CreateSlot(stack, index);
                index++;
            }

            RestoreSelectionAfterRefresh();
            RebuildLayoutAndApplyScroll(
                scrollRect,
                scrollMode,
                previousVerticalPosition,
                previousHorizontalPosition
            );
        }

        private ItemSlot CreateSlot(ItemStack stack, int index)
        {
            var slot = SlotPool.Get();
            if (slot == null)
                return null;

            slot.gameObject.SetActive(true);
            slot.transform.SetAsLastSibling();
            slot.transform.DOKill();
            slot.SetReleaseSelectionOnOutsideClick(_releaseSelectionOnOutsideClick);
            slot.SetItem(stack);
            slot.SetCraftAssigned(IsCraftAssigned(stack));
            _visibleSlots.Add(slot);

            slot.transform.localScale = Vector3.one * InitialSlotScale;
            slot.transform.DOScale(Vector3.one, 0.2f)
                .SetEase(Ease.OutBack)
                .SetDelay(0.05f * index)
                .SetUpdate(true);

            return slot;
        }

        private void RestoreSelectionAfterRefresh()
        {
            if (_visibleSlots.Count <= 0)
            {
                ClearSelectionAfterRefresh();
                return;
            }

            var selectedSlot = FindVisibleSlot(_selectedStack);
            if (selectedSlot != null)
            {
                _currentSelectedSlot = selectedSlot;
                SetSelectedStack(selectedSlot.Stack);
                selectedSlot.Select();
                if (_detailPanel != null)
                    _detailPanel.Show(selectedSlot.Stack);
                return;
            }

            if (_selectFirstSlotOnRefresh)
            {
                SlotKeyboardFocus.Claim(this);
                SelectSlot(_visibleSlots[0]);
            }
            else
                ClearSelectionAfterRefresh();
        }

        private void ClearSelectionAfterRefresh()
        {
            ClearSelection();
            if (_detailPanel != null)
                _detailPanel.Clear();
        }

        private ScrollRect GetScrollRect()
        {
            return _slotsRoot is RectTransform contentRect
                ? contentRect.GetComponentInParent<ScrollRect>()
                : null;
        }

        private void RebuildLayoutAndApplyScroll(
            ScrollRect scrollRect,
            ScrollRefreshMode scrollMode,
            float previousVerticalPosition,
            float previousHorizontalPosition
        )
        {
            if (_slotsRoot is not RectTransform contentRect)
                return;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);

            if (scrollRect == null)
                return;

            if (scrollMode == ScrollRefreshMode.KeepPosition)
            {
                scrollRect.verticalNormalizedPosition = Mathf.Clamp01(previousVerticalPosition);
                scrollRect.horizontalNormalizedPosition = Mathf.Clamp01(previousHorizontalPosition);
                return;
            }

            _scrollTween = DOTween
                .To(
                    () => scrollRect.verticalNormalizedPosition,
                    value => scrollRect.verticalNormalizedPosition = value,
                    1f,
                    0.3f
                )
                .SetEase(Ease.OutQuint)
                .SetTarget(scrollRect)
                .OnKill(() => _scrollTween = null);
        }

        private void KillScrollTween()
        {
            _scrollTween?.Kill();
            _scrollTween = null;
        }

        private void ClearSlots()
        {
            SlotPool.Initialize();

            foreach (var slot in _visibleSlots)
                SlotPool.Return(slot);

            _visibleSlots.Clear();
        }

        private ItemSlot FindVisibleSlot(ItemStack stack)
        {
            if (stack == null)
                return null;

            foreach (var slot in _visibleSlots)
            {
                if (slot != null && slot.gameObject.activeSelf && slot.Stack == stack)
                    return slot;
            }

            return null;
        }

        /// <summary>スロットを選び、詳細欄に出す(通知はしない)。</summary>
        public void SelectSlot(ItemSlot slot)
        {
            if (slot == null || !_visibleSlots.Contains(slot) || !slot.gameObject.activeSelf)
                return;

            if (_currentSelectedSlot != null && _currentSelectedSlot != slot)
                _currentSelectedSlot.Deselect();

            slot.Select();
            _currentSelectedSlot = slot;
            SetSelectedStack(slot.Stack);
            if (_detailPanel != null)
                _detailPanel.Show(slot.Stack);

            DisableNavigationOnce();
        }

        /// <summary>クリックでスロットを選び、キー操作の対象をこの一覧にする。</summary>
        public void SelectSlotByClick(ItemSlot slot)
        {
            if (
                !_interactionEnabled
                || slot == null
                || !_visibleSlots.Contains(slot)
                || !slot.gameObject.activeSelf
            )
                return;

            SlotKeyboardFocus.Claim(this);
            SelectSlot(slot);
            OnSlotClicked?.Invoke(slot.Stack);
        }

        /// <summary>ダブルクリックでスロットを選ぶ。</summary>
        public void SelectSlotByDoubleClick(ItemSlot slot)
        {
            if (
                !_interactionEnabled
                || slot == null
                || !_visibleSlots.Contains(slot)
                || !slot.gameObject.activeSelf
            )
                return;

            SlotKeyboardFocus.Claim(this);
            SelectSlot(slot);
            OnSlotDoubleClicked?.Invoke(slot.Stack);
        }

        /// <summary>アイテムを選んだ状態にする(見えているスロットがあればそれも選ぶ)。</summary>
        public void SelectItem(ItemStack stack)
        {
            if (_currentSelectedSlot != null)
                _currentSelectedSlot.Deselect();

            SetSelectedStack(stack);
            _currentSelectedSlot = FindVisibleSlot(stack);
            if (_currentSelectedSlot != null)
                _currentSelectedSlot.Select();
        }

        /// <summary>選択を外し、キー操作の対象からも外れる。</summary>
        public void ClearSelection()
        {
            if (_currentSelectedSlot != null)
                _currentSelectedSlot.Deselect();

            _currentSelectedSlot = null;
            SetSelectedStack(null);
            SlotKeyboardFocus.Release(this);
        }

        private void SetSelectedStack(ItemStack stack)
        {
            if (_selectedStack == stack)
                return;
            _selectedStack = stack;
            SelectionChanged?.Invoke(stack);
        }

        /// <summary>選択と詳細欄を消し、先頭のタブに戻す。</summary>
        public void ResetViewState()
        {
            ClearSelection();
            if (_detailPanel != null)
                _detailPanel.Clear();

            if (_tabGroup != null)
                _tabGroup.ResetToFirstTab();
            else
                RefreshCurrentTab(ScrollRefreshMode.ScrollToTop);
        }

        /// <summary>調合の素材に入れたアイテムに印を付ける。</summary>
        public void SetCraftAssignedStacks(IEnumerable<ItemStack> stacks)
        {
            _craftAssignedStacks.Clear();
            if (stacks != null)
            {
                foreach (var stack in stacks)
                    if (stack != null)
                        _craftAssignedStacks.Add(stack);
            }

            RefreshCraftAssignedSlots();
        }

        private bool IsCraftAssigned(ItemStack stack) =>
            stack != null && _craftAssignedStacks.Contains(stack);

        private void RefreshCraftAssignedSlots()
        {
            foreach (var slot in _visibleSlots)
                slot.SetCraftAssigned(IsCraftAssigned(slot.Stack));
        }

        private void DisableNavigationOnce()
        {
            if (_navigationDisabled || EventSystem.current == null)
                return;

            _previousSendNavigationEvents = EventSystem.current.sendNavigationEvents;
            EventSystem.current.sendNavigationEvents = false;
            _navigationDisabled = true;
        }

        private void RestoreNavigation()
        {
            if (!_navigationDisabled || EventSystem.current == null)
                return;

            EventSystem.current.sendNavigationEvents = _previousSendNavigationEvents;
            _navigationDisabled = false;
        }

        private void Update()
        {
            if (
                !_interactionEnabled
                || _currentSelectedSlot == null
                || !SlotKeyboardFocus.IsFocused(this)
            )
                return;

            if (UIInputActionMap.TryReadDiscreteMove(out Vector2Int step))
            {
                if (step.x < 0)
                    SelectSlotByOffset(-1);
                else if (step.x > 0)
                    SelectSlotByOffset(1);
                else if (step.y > 0)
                    SelectSlotVertically(-1);
                else if (step.y < 0)
                    SelectSlotVertically(1);
            }
            else if (UIInputActionMap.WasSubmitPressedThisFrame())
            {
                SubmitSelectedSlot();
            }
        }

        /// <summary>選んでいるスロット(無ければ先頭)を選び、キー操作の対象をこの一覧にする。選べなければ false。</summary>
        public bool SelectFirstVisibleSlotAndClaimFocus()
        {
            if (!_interactionEnabled || _visibleSlots.Count <= 0)
                return false;

            var target =
                _currentSelectedSlot != null && _visibleSlots.Contains(_currentSelectedSlot)
                    ? _currentSelectedSlot
                    : _visibleSlots[0];
            if (target == null || !target.gameObject.activeSelf)
                return false;

            SlotKeyboardFocus.Claim(this);
            SelectSlot(target);
            OnSlotClicked?.Invoke(target.Stack);
            return true;
        }

        /// <summary>選んでいるアイテムを決定として知らせる。</summary>
        public void SubmitSelectedSlot()
        {
            if (
                !_interactionEnabled
                || _currentSelectedSlot == null
                || _selectedStack == null
                || _selectedStack.Count <= 0
            )
                return;

            OnSlotSubmitted?.Invoke(_selectedStack);
        }

        private void SelectSlotByOffset(int offset)
        {
            if (!TryGetCurrentSlotIndex(out int currentIndex, out int slotCount))
                return;

            if (slotCount <= 1)
                return;

            int nextIndex = (currentIndex + offset + slotCount) % slotCount;
            SelectSlotAt(nextIndex);
        }

        private void SelectSlotVertically(int rowOffset)
        {
            if (!TryGetCurrentSlotIndex(out int currentIndex, out int slotCount))
                return;

            int columns = GetColumnCount();
            if (slotCount <= columns)
                return;

            int nextIndex = currentIndex + columns * rowOffset;

            if (nextIndex < 0)
                nextIndex = GetBottomIndexInColumn(currentIndex % columns, columns, slotCount);
            else if (nextIndex >= slotCount)
                nextIndex = currentIndex % columns;

            if (nextIndex == currentIndex)
                return;

            SelectSlotAt(nextIndex);
        }

        private bool TryGetCurrentSlotIndex(out int currentIndex, out int slotCount)
        {
            slotCount = _visibleSlots.Count;
            currentIndex = _visibleSlots.IndexOf(_currentSelectedSlot);
            if (
                _currentSelectedSlot == null
                || currentIndex < 0
                || slotCount <= 0
                || !_currentSelectedSlot.gameObject.activeSelf
            )
                return false;

            return true;
        }

        private int GetColumnCount()
        {
            if (
                _slotsRoot != null
                && _slotsRoot.TryGetComponent(out GridLayoutGroup grid)
                && grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount
            )
            {
                return Mathf.Max(1, grid.constraintCount);
            }

            return Mathf.Max(1, _visibleSlots.Count);
        }

        private int GetBottomIndexInColumn(int column, int columns, int slotCount)
        {
            int bottomIndex = column;
            while (bottomIndex + columns < slotCount)
                bottomIndex += columns;

            if (bottomIndex != column || slotCount <= columns)
                return bottomIndex;

            return slotCount - 1;
        }

        private void SelectSlotAt(int index)
        {
            if (index < 0 || index >= _visibleSlots.Count)
                return;

            var slot = _visibleSlots[index];
            if (slot != null && slot.gameObject.activeInHierarchy)
            {
                SelectSlot(slot);
                OnSlotClicked?.Invoke(slot.Stack);
            }
        }
    }
}
