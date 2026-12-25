using UnityEngine;
using UnityEngine.InputSystem;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 近づくと操作プロンプトを出し、キーで何かを実行する対象の共通部分(近接判定は <see cref="FieldItemPickup"/> と同じ Trigger + タグ判定)。
    /// 操作できるのは移動中(Field)だけで、戦闘中・会話中はプロンプトも出さない。
    /// 表示は <see cref="InteractPromptService"/> 越しに常駐UIへ渡す(ワールド側から UI アセンブリを参照できないため)。
    /// 何を出して何を実行するかは派生クラスが決める。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public abstract class ProximityInteractor : MonoBehaviour
    {
        [SerializeField]
        private string _playerTag = "Player";

        private PlayerInputHandler _inputHandler;
        private PlayerInput _playerInput;
        private Collider _playerInside; // 範囲に入ったプレイヤー(出たら null)
        private Collider[] _zones;

        private InputAction _interactAction;

        // パッドは Switch Pro コントローラーだけを想定し、ボタン名はその表記(A/B/X/Y)で出す
        private const string GamepadDisplayLayout = "<SwitchProControllerHID>";

        // 毎フレーム文字列を作らないよう、入力の種類と文言が同じ間は前回のプロンプトを使う
        private InputDeviceKind? _cachedDevice;
        private string _cachedActionLabel;
        private string _cachedLabel;

        /// <summary>操作の対象が揃っているか(扉なら動かす扉がある、など)。揃っていなければ何も出さない。</summary>
        protected abstract bool HasTarget { get; }

        /// <summary>プロンプトを目立つ色で出すか(話を先へ進める操作など)。既定は通常色。</summary>
        protected virtual bool HighlightsPrompt => false;

        /// <summary>いま出すプロンプトの動作部分(「扉を開ける」など。キー表示は基底が付ける)。</summary>
        protected abstract string ActionLabel { get; }

        /// <summary>操作を実行する。</summary>
        protected abstract void Perform();

        /// <summary>有効になったら、プレイヤーを購読する。派生で上書きするときは base を呼ぶ。</summary>
        protected virtual void OnEnable()
        {
            PlayerRegistry.Changed += BindPlayer;
            BindPlayer(PlayerRegistry.Current);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null || !other.CompareTag(_playerTag))
                return;
            _playerInside = other;
        }

        private void OnTriggerExit(Collider other)
        {
            if (other == null || !other.CompareTag(_playerTag))
                return;
            _playerInside = null;
            InteractPromptService.Hide(this);
        }

        /// <summary>無効になったら、プレイヤーの購読とプロンプトを外す。派生で上書きするときは base を呼ぶ。</summary>
        protected virtual void OnDisable()
        {
            PlayerRegistry.Changed -= BindPlayer;
            BindPlayer(null);
            _playerInside = null;
            InteractPromptService.Hide(this);
        }

        private void BindPlayer(PlayerController player)
        {
            if (_inputHandler != null)
                _inputHandler.InteractPressed -= OnInteractPressed;

            _inputHandler = player != null ? player.GetComponent<PlayerInputHandler>() : null;
            _playerInput = player != null ? player.GetComponent<PlayerInput>() : null;
            _interactAction =
                _playerInput != null ? _playerInput.actions.FindAction("Interact") : null;
            _cachedLabel = null;

            if (_inputHandler != null)
                _inputHandler.InteractPressed += OnInteractPressed;
        }

        private void OnInteractPressed() => TryInteract();

        private void Update()
        {
            if (!CanInteract())
            {
                InteractPromptService.Hide(this);
                return;
            }

            InteractPromptService.Show(this, BuildLabel(), HighlightsPrompt);
        }

        /// <summary>いま操作を受け付けられるか(範囲内 / 移動中 / 会話も戦闘もしていない)。</summary>
        public bool CanInteract()
        {
            if (!IsPlayerInside() || !HasTarget)
                return false;
            return GameModeManager.PlayerCanAct;
        }

        // 瞬間移動(SpawnPoint.PlaceAt)では OnTriggerExit が届かず、離れた後も中に居ると覚えたままになるので、
        // 入ったと覚えている間は、今も範囲に重なっているかを確かめる
        private bool IsPlayerInside()
        {
            if (_playerInside == null)
                return false;
            _zones ??= GetComponents<Collider>();
            foreach (var zone in _zones)
            {
                if (zone.bounds.Intersects(_playerInside.bounds))
                    return true;
            }
            return false;
        }

        /// <summary>操作を実行する。受け付けられなければ何もせず false。</summary>
        public bool TryInteract()
        {
            if (!CanInteract())
                return false;
            Perform();
            InteractPromptService.Show(this, BuildLabel(), HighlightsPrompt);
            return true;
        }

        // キー表示は入力設定(Interact)から取る。キーを変えても表示がずれないように、ここには書かない。
        private string BuildLabel()
        {
            InputDeviceKind device = InputDeviceTracker.Current;
            string actionLabel = ActionLabel;
            if (
                _cachedLabel != null
                && _cachedDevice == device
                && _cachedActionLabel == actionLabel
            )
                return _cachedLabel;

            _cachedDevice = device;
            _cachedActionLabel = actionLabel;
            _cachedLabel =
                _interactAction != null ? $"[{KeyName(device)}] {actionLabel}" : actionLabel;
            return _cachedLabel;
        }

        private string KeyName(InputDeviceKind device)
        {
            if (device == InputDeviceKind.KeyboardMouse)
                return _interactAction.GetBindingDisplayString(
                    InputBinding.MaskByGroup("KeyboardMouse")
                );

            // 汎用の <Gamepad> のままだと Xbox の表記になるため、Switch Pro の配置で読み替える
            int index = _interactAction.GetBindingIndex(InputBinding.MaskByGroup("Gamepad"));
            if (index < 0)
                return string.Empty;
            string path = _interactAction
                .bindings[index]
                .effectivePath.Replace("<Gamepad>", GamepadDisplayLayout);
            return InputControlPath.ToHumanReadableString(
                path,
                InputControlPath.HumanReadableStringOptions.OmitDevice
            );
        }
    }
}
