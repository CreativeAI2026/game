using CreativeAI.Gameplay;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// インベントリ画面。持ち物の一覧とタブを出し、選んだ食材をその場で使わせる。
    /// </summary>
    public sealed class InventoryPanel : UIPanel
    {
        [SerializeField]
        private ItemListView _inventory;

        [SerializeField]
        private ItemCategoryTabs _tabs;

        [SerializeField]
        private TMP_Text _quantity;

        [SerializeField]
        private Button _useButton;

        private InventoryManager _manager;
        private Tween _cursorTween;

        private void OnEnable()
        {
            _inventory.OnSlotDoubleClicked += OnSlotDoubleClicked;
            _inventory.OnSlotSubmitted += OnSlotSubmitted;
            _inventory.SelectionChanged += OnSelectionChanged;
            _tabs.Selected += OnTabSelected;
            _useButton.onClick.AddListener(UseSelected);

            // プレイの状態(所持品)は UI より先に作られる
            _manager = SessionState.Current?.Inventory;
            if (_manager != null)
                _manager.Changed += OnInventoryChanged;
            RefreshSelectionInfo();
        }

        private void OnDisable()
        {
            _cursorTween?.Kill();
            _inventory.OnSlotDoubleClicked -= OnSlotDoubleClicked;
            _inventory.OnSlotSubmitted -= OnSlotSubmitted;
            _inventory.SelectionChanged -= OnSelectionChanged;
            _tabs.Selected -= OnTabSelected;
            _useButton.onClick.RemoveListener(UseSelected);
            if (_manager != null)
                _manager.Changed -= OnInventoryChanged;
            _manager = null;
        }

        private void LateUpdate()
        {
            if (_tabs.Count > 1)
            {
                if (UIInputActionMap.WasPressedThisFrame(UIInputActionMap.TabPrev))
                    _tabs.Select((_tabs.CurrentIndex - 1 + _tabs.Count) % _tabs.Count);
                else if (UIInputActionMap.WasPressedThisFrame(UIInputActionMap.TabNext))
                    _tabs.Select((_tabs.CurrentIndex + 1) % _tabs.Count);
            }
        }

        private void OnInventoryChanged()
        {
            _inventory.RefreshCurrentTab();
            RefreshSelectionInfo();
        }

        private void OnSelectionChanged(ItemStack stack) => RefreshSelectionInfo();

        private void OnTabSelected(ItemCategory category) => _cursorTween?.Kill();

        private void OnSlotSubmitted(ItemStack stack) => UseSelected();

        private void OnSlotDoubleClicked(ItemStack stack) => FocusUseButton(stack);

        private void RefreshSelectionInfo()
        {
            var selected = _inventory.SelectedStack;
            int count = selected?.Count ?? 0;
            ItemData data = selected?.Data;
            // 重ねて持てない物(装備など)は必ず1個なので出さない
            _quantity.text =
                data != null && data.MaxStack > 1 && count > 0 ? $"{count} 個" : string.Empty;
            bool canUse = count > 0 && selected?.Data is FoodData;
            _useButton.gameObject.SetActive(canUse);
            _useButton.interactable = canUse;
        }

        private void UseSelected()
        {
            _cursorTween?.Kill();
            var player = PlayerRegistry.Current;
            if (player != null && player.TryGetComponent(out PlayerStatus status))
                FoodUse.TryEat(status, _inventory.SelectedStack);
        }

        // マウスカーソルも「使う」ボタンへ動かす
        private void FocusUseButton(ItemStack stack)
        {
            if (stack?.Data is not FoodData || stack.Count <= 0)
                return;
            _useButton.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_useButton.gameObject);
            var mouse = Mouse.current;
            if (mouse == null)
                return;
            var canvas = _useButton.GetComponentInParent<Canvas>();
            var camera =
                canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var rect = (RectTransform)_useButton.transform;
            Vector2 destination = RectTransformUtility.WorldToScreenPoint(
                camera,
                rect.TransformPoint(rect.rect.center)
            );
            Vector2 position = mouse.position.ReadValue();
            _cursorTween?.Kill();
            _cursorTween = DOTween
                .To(
                    () => position,
                    point =>
                    {
                        position = point;
                        mouse.WarpCursorPosition(point);
                    },
                    destination,
                    .28f
                )
                .SetEase(Ease.InOutCubic)
                .SetUpdate(true)
                .SetTarget(this);
        }
    }
}
