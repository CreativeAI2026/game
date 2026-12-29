using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 画面右上の円形ナビ(キャラ / インベ / セーブ)。探索中だけ出し、ボタンとキーでパネルを開閉する。
    /// </summary>
    public sealed class HudIconBarView : MonoBehaviour
    {
        [SerializeField]
        private UIRoot _ui;

        [SerializeField]
        private Button _characterButton;

        [SerializeField]
        private Button _inventoryButton;

        [SerializeField]
        private Button _saveButton;

        [Header("モード連動で出し入れする自分の CanvasGroup")]
        [SerializeField]
        private CanvasGroup _group;

        private GameModeManager _gameMode;
        private PlayerUIInput _uiInput;
        private bool _shown;

        private void Awake()
        {
            if (_ui == null)
                _ui = GetComponentInParent<UIRoot>(true);

            Bind(_characterButton, UIRoot.UIId.Character);
            Bind(_inventoryButton, UIRoot.UIId.Inventory);
            Bind(_saveButton, UIRoot.UIId.Save);
        }

        private void OnEnable()
        {
            // 無ければ Field として表示する
            _gameMode = SessionState.Current?.GameMode;
            if (_gameMode != null)
                _gameMode.Changed += Apply;
            PlayerRegistry.Changed += BindPlayer;
            BindPlayer(PlayerRegistry.Current);
            Apply();
        }

        private void OnDisable()
        {
            if (_gameMode != null)
                _gameMode.Changed -= Apply;
            PlayerRegistry.Changed -= BindPlayer;
            BindPlayer(null);
        }

        private void BindPlayer(PlayerController player)
        {
            if (_uiInput != null)
            {
                _uiInput.CharacterPressed -= OnCharacterPressed;
                _uiInput.InventoryPressed -= OnInventoryPressed;
                _uiInput.SavePressed -= OnSavePressed;
                _uiInput.MapPressed -= OnMapPressed;
                _uiInput.CancelPressed -= OnCancelPressed;
            }

            _uiInput = player != null ? player.GetComponent<PlayerUIInput>() : null;

            if (_uiInput != null)
            {
                _uiInput.CharacterPressed += OnCharacterPressed;
                _uiInput.InventoryPressed += OnInventoryPressed;
                _uiInput.SavePressed += OnSavePressed;
                _uiInput.MapPressed += OnMapPressed;
                _uiInput.CancelPressed += OnCancelPressed;
            }
        }

        private void Bind(Button button, UIRoot.UIId id)
        {
            if (_ui == null)
                return;
            button.onClick.AddListener(() => _ui.Toggle(id));
        }

        private void OnCharacterPressed() => ToggleByKey(UIRoot.UIId.Character);

        private void OnInventoryPressed() => ToggleByKey(UIRoot.UIId.Inventory);

        private void OnSavePressed() => ToggleByKey(UIRoot.UIId.Save);

        private void OnMapPressed() => ToggleByKey(UIRoot.UIId.Map);

        private void ToggleByKey(UIRoot.UIId id)
        {
            if (_shown && _ui != null)
                _ui.Toggle(id);
        }

        private void OnCancelPressed()
        {
            if (_shown && _ui != null && _ui.IsAnyPanelOpen)
                _ui.CloseAll();
        }

        // 追われている間も隠してセーブ等を開けなくする。SetActive だと購読を失うので CanvasGroup で隠す
        private void Apply()
        {
            bool show =
                GameModeManager.Current == GameMode.Field
                && !(SessionState.Current?.GameMode.IsPursued ?? false);
            _shown = show;
            _group.SetShown(show);
        }
    }
}
