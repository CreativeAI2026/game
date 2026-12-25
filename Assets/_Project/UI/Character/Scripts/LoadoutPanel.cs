using System;
using System.Collections;
using System.Collections.Generic;
using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.Events;

namespace CreativeAI.UI
{
    /// <summary>
    /// キャラクター画面(Loadout)の進行役。一覧・タブ・キー操作をまとめ、詳細欄・枠・ドラッグ&amp;ドロップをつなぐ。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LoadoutPanel : MonoBehaviour
    {
        private enum Filter
        {
            Quick,
            Equipment,
        }

        // 詳細欄のボタンで行うこと
        private enum DetailAction
        {
            None,
            Assign,
            RemoveQuick,
            RemoveEquipment,
        }

        [Header("部品")]
        [SerializeField]
        private ItemListView _inventory;

        [SerializeField]
        [Tooltip("並び順 = 食材、装備")]
        private TabButton[] _filterTabs = Array.Empty<TabButton>();

        [SerializeField]
        private LoadoutAssignmentSlotView[] _quickSlots = Array.Empty<LoadoutAssignmentSlotView>();

        [SerializeField]
        private LoadoutAssignmentSlotView[] _equipmentSlots =
            Array.Empty<LoadoutAssignmentSlotView>();

        [SerializeField]
        private ItemActionDetailView _detail;

        [SerializeField]
        private LoadoutDropErrorFeedback _dropErrorFeedback;

        [Header("Slot Appearance")]
        [SerializeField, Min(0f)]
        private float _slotAppearDuration = 0.2f;

        [SerializeField, Min(0f)]
        private float _slotAppearStagger = 0.05f;

        private readonly List<UnityAction> _filterActions = new();

        private LoadoutAssignment _slots;
        private LoadoutDragDrop _dragDrop;

        private Filter _filter;
        private ItemStack _selectedStack;
        private DetailAction _detailAction; // 詳細欄のボタンで今行うこと
        private Coroutine _refreshRoutine;
        private InventoryManager _boundInventory; // 変化を購読している持ち物(クイック枠・装備枠もこれの一部)

        private InventoryManager ActiveInventoryManager =>
            _boundInventory ?? SessionState.Current?.Inventory;

        private void Awake()
        {
            _slots = new LoadoutAssignment(_quickSlots, _equipmentSlots);
            _dragDrop = new LoadoutDragDrop(_slots, _dropErrorFeedback);
            BindUIEvents();

            _slots.SelectedQuick = 0;
            _slots.SelectedEquipment = 0;
            _filter = Filter.Quick;
            RefreshTabVisuals();
        }

        private void OnEnable()
        {
            _selectedStack = null;
            _inventory.ClearSelection();
            ShowEmptyDetail(replayText: true);
            _slots.PlayAppearance(_slotAppearDuration, _slotAppearStagger, this);
            BindDataEvents();
            _refreshRoutine = StartCoroutine(RefreshNextFrame());
        }

        private void OnDisable()
        {
            _slots.StopAppearance();
            _detail.CompleteText();
            if (_refreshRoutine != null)
            {
                StopCoroutine(_refreshRoutine);
                _refreshRoutine = null;
            }
            UnbindDataEvents();
        }

        private void OnDestroy() => UnbindUIEvents();

        private static ItemCategory? GetCategory(ItemStack stack)
        {
            ItemData data = stack?.Data;
            return data != null ? data.category : null;
        }

        private void BindUIEvents()
        {
            for (int i = 0; i < _filterTabs.Length; i++)
            {
                int index = i;
                UnityAction action = () => SelectFilter(index);
                _filterActions.Add(action);
                _filterTabs[i].Button.onClick.AddListener(action);
            }

            foreach (LoadoutAssignmentSlotView slot in _slots.QuickSlots)
            {
                slot.Clicked += OnQuickSlotClicked;
                slot.DoubleClicked += OnQuickSlotDoubleClicked;
                slot.Dropped += OnAssignmentSlotDropped;
            }
            foreach (LoadoutAssignmentSlotView slot in _slots.EquipmentSlots)
            {
                slot.Clicked += OnEquipmentSlotClicked;
                slot.DoubleClicked += OnEquipmentSlotDoubleClicked;
                slot.Dropped += OnAssignmentSlotDropped;
            }
            _dragDrop.Bind();
            ItemSlotDragContext.Started += OnItemDragStarted;
            ItemSlotDragContext.Ended += OnItemDragEnded;

            _inventory.OnSlotClicked += OnInventorySlotClicked;
            _inventory.OnSlotDoubleClicked += OnInventorySlotDoubleClicked;
            _inventory.OnSlotSubmitted += OnInventorySlotSubmitted;
            _inventory.ItemsProvider = VisibleItems;

            _detail.AddActionListener(ExecuteDetailAction);
        }

        // 破棄の途中なので、子の枠はもう破棄済み(null)のことがある。
        private void UnbindUIEvents()
        {
            for (int i = 0; i < _filterTabs.Length && i < _filterActions.Count; i++)
                _filterTabs[i].Button.onClick.RemoveListener(_filterActions[i]);
            _filterActions.Clear();
            foreach (LoadoutAssignmentSlotView slot in _slots.QuickSlots)
            {
                if (slot == null)
                    continue;
                slot.Clicked -= OnQuickSlotClicked;
                slot.DoubleClicked -= OnQuickSlotDoubleClicked;
                slot.Dropped -= OnAssignmentSlotDropped;
            }
            foreach (LoadoutAssignmentSlotView slot in _slots.EquipmentSlots)
            {
                if (slot == null)
                    continue;
                slot.Clicked -= OnEquipmentSlotClicked;
                slot.DoubleClicked -= OnEquipmentSlotDoubleClicked;
                slot.Dropped -= OnAssignmentSlotDropped;
            }
            _dragDrop.Unbind();
            ItemSlotDragContext.Started -= OnItemDragStarted;
            ItemSlotDragContext.Ended -= OnItemDragEnded;

            _inventory.OnSlotClicked -= OnInventorySlotClicked;
            _inventory.OnSlotDoubleClicked -= OnInventorySlotDoubleClicked;
            _inventory.OnSlotSubmitted -= OnInventorySlotSubmitted;
            _inventory.ItemsProvider = null;

            _detail.RemoveActionListener(ExecuteDetailAction);
        }

        private void OnItemDragStarted(ItemSlotDragPayload payload)
        {
            _slots.ClearPreviews();
            _slots.ClearHighlight();
            _inventory.ClearSelection();
            RefreshSlotAvailability(payload.Stack?.Data);
        }

        private void OnItemDragEnded() => RefreshSlotAvailability(_selectedStack?.Data);

        // 開いた時点でプレイが始まっていないこともあるので、次のフレームにも呼んで付け直す
        private void BindDataEvents()
        {
            var inventory = SessionState.Current?.Inventory;
            if (inventory == _boundInventory)
                return;
            UnbindDataEvents();
            if (inventory == null)
                return;
            _boundInventory = inventory;
            inventory.Changed += OnInventoryChanged;
            inventory.QuickFood.Changed += OnQuickFoodChanged;
            inventory.Equipment.Changed += OnEquipmentChanged;
        }

        private void UnbindDataEvents()
        {
            if (_boundInventory == null)
                return;
            _boundInventory.Changed -= OnInventoryChanged;
            _boundInventory.QuickFood.Changed -= OnQuickFoodChanged;
            _boundInventory.Equipment.Changed -= OnEquipmentChanged;
            _boundInventory = null;
        }

        private IEnumerator RefreshNextFrame()
        {
            yield return null;
            BindDataEvents();
            SyncAll();
            _refreshRoutine = null;
        }

        private void SyncAll()
        {
            RefreshTabVisuals();
            RefreshInventory(ItemListView.ScrollRefreshMode.ScrollToTop);
            _slots.RefreshQuick();
            _slots.RefreshEquipment();
            RefreshTargetSelection();
            FocusInventoryOrSlots();
        }

        private void SelectFilter(int index)
        {
            if (index < 0 || index > (int)Filter.Equipment)
                return;

            _filter = (Filter)index;
            _selectedStack = null;
            RefreshTabVisuals();
            RefreshInventory(ItemListView.ScrollRefreshMode.ScrollToTop);
            RefreshTargetSelection();
            ShowEmptyDetail();
            FocusInventoryOrSlots();
        }

        private void FocusInventoryOrSlots()
        {
            if (_inventory.SelectFirstVisibleSlotAndClaimFocus())
                return;

            SlotKeyboardFocus.Claim(this);
            SelectFocusedAssignmentSlot(0);
        }

        private void Update()
        {
            if (
                UIInputActionMap.WasPressedThisFrame(UIInputActionMap.SubTabPrev)
                || UIInputActionMap.WasPressedThisFrame(UIInputActionMap.SubTabNext)
            )
            {
                SelectFilter(_filter == Filter.Quick ? (int)Filter.Equipment : (int)Filter.Quick);
                return;
            }

            if (UIInputActionMap.WasPressedThisFrame(UIInputActionMap.AuxAction))
            {
                if (SlotKeyboardFocus.IsFocused(this))
                {
                    if (!_inventory.SelectFirstVisibleSlotAndClaimFocus())
                        SelectFocusedAssignmentSlot(1);
                }
                else
                {
                    SlotKeyboardFocus.Claim(this);
                    SelectFocusedAssignmentSlot(0);
                }
                return;
            }

            if (!SlotKeyboardFocus.IsFocused(this))
                return;

            if (UIInputActionMap.TryReadDiscreteMove(out Vector2Int step))
            {
                int delta = step.x != 0 ? step.x : -step.y;
                if (delta != 0)
                    SelectFocusedAssignmentSlot(delta > 0 ? 1 : -1);
            }
            else if (UIInputActionMap.WasSubmitPressedThisFrame())
            {
                ExecuteDetailAction();
            }
        }

        private void SelectFocusedAssignmentSlot(int offset)
        {
            var quickSlots = _slots.QuickSlots;
            var equipmentSlots = _slots.EquipmentSlots;
            if (_filter == Filter.Quick && quickSlots.Count > 0)
            {
                _slots.SelectedQuick =
                    (_slots.SelectedQuick + offset + quickSlots.Count) % quickSlots.Count;
                OnQuickSlotClicked(quickSlots[_slots.SelectedQuick]);
            }
            else if (_filter == Filter.Equipment && equipmentSlots.Count > 0)
            {
                _slots.SelectedEquipment =
                    (_slots.SelectedEquipment + offset + equipmentSlots.Count)
                    % equipmentSlots.Count;
                OnEquipmentSlotClicked(equipmentSlots[_slots.SelectedEquipment]);
            }
        }

        private void RefreshTabVisuals()
        {
            for (int i = 0; i < _filterTabs.Length; i++)
                _filterTabs[i].SetSelected(i == (int)_filter);
        }

        private void RefreshInventory(ItemListView.ScrollRefreshMode scrollMode) =>
            _inventory.SetItems(VisibleItems(), scrollMode);

        private List<ItemStack> VisibleItems()
        {
            InventoryManager inventoryManager = ActiveInventoryManager;
            return inventoryManager != null
                ? inventoryManager.GetItemsByCategory(
                    _filter == Filter.Quick ? ItemCategory.Food : ItemCategory.Equipment
                )
                : null;
        }

        private void OnInventorySlotClicked(ItemStack stack)
        {
            if (stack?.Data == null)
                return;

            if (_selectedStack == stack && _detailAction == DetailAction.Assign)
                return;

            _selectedStack = stack;
            ShowDetail(stack, DetailAction.Assign);
            _slots.SelectTargetFor(stack.Data.category);
        }

        private void OnInventorySlotDoubleClicked(ItemStack stack)
        {
            OnInventorySlotClicked(stack);
            AssignSelectedStack();
        }

        private void OnInventorySlotSubmitted(ItemStack stack)
        {
            OnInventorySlotClicked(stack);
            ExecuteDetailAction();
        }

        private void OnQuickSlotClicked(LoadoutAssignmentSlotView slot) =>
            OnAssignmentSlotClicked(slot, ItemCategory.Food, DetailAction.RemoveQuick);

        private void OnEquipmentSlotClicked(LoadoutAssignmentSlotView slot) =>
            OnAssignmentSlotClicked(slot, ItemCategory.Equipment, DetailAction.RemoveEquipment);

        // 中身があればその詳細(外す)、空なら選んでいる同じ種類のアイテムの詳細(入れる)を出す。
        private void OnAssignmentSlotClicked(
            LoadoutAssignmentSlotView slot,
            ItemCategory category,
            DetailAction removeAction
        )
        {
            if (category == ItemCategory.Food)
                _slots.SelectedQuick = IndexOf(_slots.QuickSlots, slot);
            else
                _slots.SelectedEquipment = IndexOf(_slots.EquipmentSlots, slot);
            _slots.Highlight(category);

            if (slot.Stack != null)
            {
                if (_selectedStack == slot.Stack && _detailAction == removeAction)
                    return;

                SelectStack(slot.Stack, removeAction);
            }
            else if (GetCategory(_selectedStack) == category)
            {
                if (_detailAction == DetailAction.Assign)
                    return;

                ShowDetail(_selectedStack, DetailAction.Assign);
            }
            else
            {
                ShowEmptyDetail();
            }
        }

        private void OnQuickSlotDoubleClicked(LoadoutAssignmentSlotView slot)
        {
            int index = IndexOf(_slots.QuickSlots, slot);
            if (index < 0 || slot.Stack == null)
                return;

            _slots.SelectedQuick = index;
            RemoveQuickItem();
        }

        private void OnEquipmentSlotDoubleClicked(LoadoutAssignmentSlotView slot)
        {
            int index = IndexOf(_slots.EquipmentSlots, slot);
            if (index < 0 || slot.Stack == null)
                return;

            _slots.SelectedEquipment = index;
            RemoveEquipment();
        }

        private void OnAssignmentSlotDropped(
            LoadoutAssignmentSlotView target,
            ItemSlotDragPayload payload
        )
        {
            int quickTarget = IndexOf(_slots.QuickSlots, target);
            if (quickTarget >= 0)
            {
                DropIntoQuickSlot(quickTarget, payload);
                return;
            }

            int equipmentTarget = IndexOf(_slots.EquipmentSlots, target);
            if (equipmentTarget >= 0)
                DropIntoEquipmentSlot(equipmentTarget, payload);
        }

        private void DropIntoQuickSlot(int targetIndex, ItemSlotDragPayload payload)
        {
            if (GetCategory(payload.Stack) != ItemCategory.Food)
                return;

            _slots.SelectedQuick = targetIndex;
            _slots.Highlight(ItemCategory.Food);

            if (payload.Origin == ItemSlotDragOrigin.Quick)
            {
                if (_slots.SwapQuick(payload.SlotIndex, targetIndex))
                    SelectStack(payload.Stack, DetailAction.RemoveQuick);
                return;
            }

            if (payload.Origin != ItemSlotDragOrigin.Inventory)
                return;

            _selectedStack = payload.Stack;
            AssignQuickItem();
            _inventory.SelectItem(payload.Stack);
        }

        private void DropIntoEquipmentSlot(int targetIndex, ItemSlotDragPayload payload)
        {
            if (GetCategory(payload.Stack) != ItemCategory.Equipment)
                return;

            _slots.SelectedEquipment = targetIndex;
            _slots.Highlight(ItemCategory.Equipment);

            if (payload.Origin == ItemSlotDragOrigin.Equipment)
            {
                if (_slots.SwapEquipment(payload.SlotIndex, targetIndex))
                    SelectStack(payload.Stack, DetailAction.RemoveEquipment);
                return;
            }

            if (payload.Origin != ItemSlotDragOrigin.Inventory)
                return;

            _selectedStack = payload.Stack;
            AssignEquipment();
            _inventory.SelectItem(payload.Stack);
        }

        private void SelectStack(ItemStack stack, DetailAction action)
        {
            _selectedStack = stack;
            _inventory.SelectItem(stack);
            ShowDetail(stack, action);
        }

        private void RefreshTargetSelection() =>
            _slots.Highlight(
                GetCategory(_selectedStack) == ItemCategory.Equipment
                    ? ItemCategory.Equipment
                    : ItemCategory.Food
            );

        private void ExecuteDetailAction()
        {
            switch (_detailAction)
            {
                case DetailAction.Assign:
                    AssignSelectedStack();
                    break;
                case DetailAction.RemoveQuick:
                    RemoveQuickItem();
                    break;
                case DetailAction.RemoveEquipment:
                    RemoveEquipment();
                    break;
            }
        }

        private void AssignSelectedStack()
        {
            if (_selectedStack?.Data == null)
                return;

            if (_selectedStack.Data.category == ItemCategory.Food)
                AssignQuickItem();
            else if (_selectedStack.Data.category == ItemCategory.Equipment)
                AssignEquipment();
        }

        private void AssignQuickItem()
        {
            if (_slots.AssignQuick(_selectedStack))
                ShowDetail(_selectedStack, DetailAction.RemoveQuick);
        }

        private void AssignEquipment()
        {
            if (!_slots.AssignEquipment(_selectedStack))
                return;

            GameSounds.Play(s => s.Equip, this);
            ShowDetail(_selectedStack, DetailAction.RemoveEquipment);
        }

        private void RemoveQuickItem()
        {
            if (!_slots.RemoveQuick())
                return;

            ClearSelectedStack();
            ShowEmptyDetail();
        }

        private void RemoveEquipment()
        {
            if (!_slots.RemoveEquipment())
                return;

            ClearSelectedStack();
            RefreshInventory(ItemListView.ScrollRefreshMode.KeepPosition);
            ShowEmptyDetail();
        }

        private void ClearSelectedStack()
        {
            _selectedStack = null;
            _inventory.ClearSelection();
        }

        private void ShowDetail(ItemStack stack, DetailAction action)
        {
            ItemData item = stack?.Data;
            if (item == null)
            {
                ShowEmptyDetail();
                return;
            }

            _detailAction = action;
            _detail.Show(stack, ActionLabel(action, item));
            RefreshSlotAvailability(item);
        }

        private static string ActionLabel(DetailAction action, ItemData item)
        {
            if (action != DetailAction.Assign)
                return "解除";
            return item.category == ItemCategory.Food ? "登録" : "装備";
        }

        private void ShowEmptyDetail(bool replayText = false)
        {
            _detailAction = DetailAction.None;
            _detail.ShowEmpty(replayText);
            RefreshSlotAvailability(null);
        }

        // アイテムを選んでいればその種類の枠、選んでいなければ今の絞り込みの枠を明るくする。
        private void RefreshSlotAvailability(ItemData item)
        {
            if (item != null)
                _slots.SetAvailable(
                    item.category == ItemCategory.Food,
                    item.category == ItemCategory.Equipment
                );
            else
                _slots.SetAvailable(_filter != Filter.Equipment, _filter != Filter.Quick);
        }

        private static int IndexOf(
            IReadOnlyList<LoadoutAssignmentSlotView> slots,
            LoadoutAssignmentSlotView slot
        )
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i] == slot)
                    return i;
            return -1;
        }

        private void OnInventoryChanged()
        {
            RefreshInventory(ItemListView.ScrollRefreshMode.KeepPosition);
            _slots.RefreshQuick();
            _slots.RefreshEquipment();
        }

        private void OnQuickFoodChanged() => _slots.RefreshQuick();

        private void OnEquipmentChanged()
        {
            _slots.RefreshEquipment();
            RefreshInventory(ItemListView.ScrollRefreshMode.KeepPosition);
        }
    }
}
