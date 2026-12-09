using System.Collections.Generic;
using CreativeAI.Gameplay;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// 即時食材使用UI(常駐)。キャラUIのロードアウト(<see cref="LoadoutPanel"/>)でセットした
    /// 最大3枠(<see cref="QuickFoodSlots"/>)を常時表示し、タップで即時使用(HP回復+消費)する。
    /// モードや所持で出し分けない。UIRoot Prefab の子として同梱され、常駐は <see cref="UIManager"/> が担う。状態は持たない。
    /// </summary>
    public sealed class QuickFoodBarView : MonoBehaviour
    {
        [Header("Slots (最大3。子の QuickFoodSlot を順に割り当て)")]
        [SerializeField]
        private List<QuickFoodSlot> _slots = new();

        // 購読中の所持品。未購読なら null
        private InventoryManager _inventory;
        private CanvasGroup _group;
        private GameModeManager _gameMode;

        private void Awake()
        {
            _group = ResidentUIVisibility.GetOrAddGroup(gameObject);
            foreach (var slot in _slots)
            {
                slot.Clear();
                slot.Clicked += OnSlotClicked;
            }
        }

        private void OnEnable()
        {
            TryBind();
            RefreshSlots();

            // CanvasGroup で隠すので、隠している間も購読は生き続ける
            _gameMode = SessionState.Current?.GameMode;
            if (_gameMode != null)
                _gameMode.Changed += ApplyVisibility;
            ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            // 会話中は使用不可なので隠す。戦闘中(会話の battle ステップも含む)は常時表示。
            bool hide = GameModeManager.MenuOpen || GameModeManager.Current == GameMode.Dialogue;
            _group.SetShown(!hide);
        }

        private void OnDisable()
        {
            Unbind();
            if (_gameMode != null)
                _gameMode.Changed -= ApplyVisibility;
        }

        // 使い切って空いた枠は QuickFoodSlots.Changed 経由で反映される
        private void OnSlotClicked(QuickFoodSlot slot)
        {
            int index = _slots.IndexOf(slot);
            var stack = QuickFoodStackAt(index);
            var player = PlayerRegistry.Current;
            if (stack != null && player != null && player.TryGetComponent(out PlayerStatus status))
                FoodUse.TryEat(status, stack);
        }

        private static ItemStack QuickFoodStackAt(int index)
        {
            if (index < 0)
                return null;
            var quickFood = SessionState.Current?.Inventory.QuickFood;
            var data = quickFood != null ? quickFood.GetSlots() : null;
            return data != null && index < data.Count ? data[index] : null;
        }

        /// <summary>データ側(最大3)の内容を各枠へ反映。単一ソースはデータ側。</summary>
        private void RefreshSlots()
        {
            var quickFood = SessionState.Current?.Inventory.QuickFood;
            var data = quickFood != null ? quickFood.GetSlots() : null;
            for (int i = 0; i < _slots.Count; i++)
            {
                var stack = data != null && i < data.Count ? data[i] : null;
                if (stack != null)
                    _slots[i].SetStack(stack);
                else
                    _slots[i].Clear();
            }
        }

        private void TryBind()
        {
            _inventory = SessionState.Current?.Inventory;
            if (_inventory == null)
                return;
            _inventory.QuickFood.Changed += RefreshSlots;
            _inventory.Changed += OnInventoryChanged;
        }

        // 購読した相手から外す(プレイが変わって SessionState.Current が別物になっていても、購読先を取り違えない)。
        private void Unbind()
        {
            if (_inventory == null)
                return;
            _inventory.QuickFood.Changed -= RefreshSlots;
            _inventory.Changed -= OnInventoryChanged;
            _inventory = null;
        }

        private void OnInventoryChanged()
        {
            // 使用で在庫数が変わった枠の数量表示を更新(空になった枠は所持品から消すときに外れ、QuickFoodSlots.Changed で届く)。
            foreach (var slot in _slots)
                if (slot.Stack != null)
                    slot.UpdateCount();
        }
    }
}
