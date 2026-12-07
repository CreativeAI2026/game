using System.Collections.Generic;
using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// <see cref="EventSystem"/> の <see cref="InputSystemUIInputModule"/> に紐づく <c>UI</c> アクションマップから
    /// UI 入力（移動・決定・キャンセル・タブ切替・会話ショートカット等）を取得する。
    /// 各 UI クラスが物理デバイス（Keyboard / Gamepad / Mouse）を直接参照せず、InputSystem と EventSystem ベースで入力を扱うための窓口。
    /// キー割り当ての正本は PlayerInputActions だけ。見つからないときはコード側で代わりを作らず警告する。
    /// </summary>
    public static class UIInputActionMap
    {
        public const string UIMapName = "UI";
        public const string Navigate = "Navigate";
        public const string Submit = "Submit";
        public const string Cancel = "Cancel";
        public const string Point = "Point";
        public const string Click = "Click";
        public const string TabPrev = "TabPrev";
        public const string TabNext = "TabNext";
        public const string SubTabPrev = "SubTabPrev";
        public const string SubTabNext = "SubTabNext";
        public const string AuxAction = "AuxAction";
        public const string CraftExecute = "CraftExecute";
        public const string DialogueAdvance = "DialogueAdvance";
        public const string DialogueFastForward = "DialogueFastForward";
        public const string DialogueSkip = "DialogueSkip";
        public const string DialogueAuto = "DialogueAuto";
        public const string DialogueHistory = "DialogueHistory";
        public const string DialogueHide = "DialogueHide";
        public const string DialogueSpeed = "DialogueSpeed";

        private const float MoveThreshold = 0.5f;
        private const float DefaultRepeatDelay = 0.5f;
        private const float DefaultRepeatRate = 0.1f;

        private static readonly HashSet<string> _warnedMissing = new();

        // 名前で毎回探さないよう、EventSystem のアクション資産から見つけたアクションを覚えておく
        private static InputActionAsset _cachedAsset;
        private static InputActionMap _cachedUiMap;
        private static readonly Dictionary<string, InputAction> _cachedActions = new();
        private static int _lastMoveFrame = -1;
        private static Vector2Int _lastMoveDirection;
        private static Vector2Int _frameDiscreteStep;
        private static float _nextRepeatTime;

        public static bool WasPressedThisFrame(string actionName)
        {
            var action = ResolveAction(actionName);
            return action != null && action.WasPressedThisFrame();
        }

        public static bool IsPressed(string actionName)
        {
            var action = ResolveAction(actionName);
            return action != null && action.IsPressed();
        }

        public static bool WasSubmitPressedThisFrame()
        {
            var module = GetUIInputModule();
            var submitAction =
                module != null && module.submit != null ? module.submit.action : null;
            submitAction ??= ResolveAction(Submit);
            return submitAction != null && submitAction.WasPressedThisFrame();
        }

        public static bool WasCancelPressedThisFrame()
        {
            var module = GetUIInputModule();
            var cancelAction =
                module != null && module.cancel != null ? module.cancel.action : null;
            cancelAction ??= ResolveAction(Cancel);
            return cancelAction != null && cancelAction.WasPressedThisFrame();
        }

        public static bool WasClickPressedThisFrame()
        {
            var module = GetUIInputModule();
            var clickAction =
                module != null && module.leftClick != null ? module.leftClick.action : null;
            clickAction ??= ResolveAction(Click);
            return clickAction != null && clickAction.WasPressedThisFrame();
        }

        public static bool IsClickPressed()
        {
            var module = GetUIInputModule();
            var clickAction =
                module != null && module.leftClick != null ? module.leftClick.action : null;
            clickAction ??= ResolveAction(Click);
            return clickAction != null && clickAction.IsPressed();
        }

        public static bool TryReadPointerPosition(out Vector2 position)
        {
            var module = GetUIInputModule();
            var pointAction = module != null && module.point != null ? module.point.action : null;
            pointAction ??= ResolveAction(Point);
            if (pointAction != null)
            {
                position = pointAction.ReadValue<Vector2>();
                return true;
            }

            position = Vector2.zero;
            return false;
        }

        public static Vector2 ReadNavigate()
        {
            var module = GetUIInputModule();
            var moveAction = module != null && module.move != null ? module.move.action : null;
            moveAction ??= ResolveAction(Navigate);
            return moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        }

        /// <summary>
        /// <c>UI/Navigate</c> アクションから、グリッド・リスト移動用の離散ステップ（押下瞬間＋長押しリピート）を取得する。
        /// </summary>
        public static bool TryReadDiscreteMove(out Vector2Int step)
        {
            UpdateDiscreteMoveForCurrentFrame();
            step = _frameDiscreteStep;
            return step != Vector2Int.zero;
        }

        private static void UpdateDiscreteMoveForCurrentFrame()
        {
            if (_lastMoveFrame == Time.frameCount)
                return;

            _lastMoveFrame = Time.frameCount;
            Vector2 raw = ReadNavigate();
            int x =
                raw.x <= -MoveThreshold ? -1
                : raw.x >= MoveThreshold ? 1
                : 0;
            int y =
                raw.y <= -MoveThreshold ? -1
                : raw.y >= MoveThreshold ? 1
                : 0;

            Vector2Int direction =
                x != 0 && y != 0
                    ? (
                        Mathf.Abs(raw.x) >= Mathf.Abs(raw.y)
                            ? new Vector2Int(x, 0)
                            : new Vector2Int(0, y)
                    )
                    : new Vector2Int(x, y);

            if (direction == Vector2Int.zero)
            {
                _lastMoveDirection = Vector2Int.zero;
                _frameDiscreteStep = Vector2Int.zero;
                return;
            }

            var module = GetUIInputModule();
            float repeatDelay = module != null ? module.moveRepeatDelay : DefaultRepeatDelay;
            float repeatRate = module != null ? module.moveRepeatRate : DefaultRepeatRate;

            if (direction != _lastMoveDirection)
            {
                _lastMoveDirection = direction;
                _nextRepeatTime = Time.unscaledTime + Mathf.Max(0.05f, repeatDelay);
                _frameDiscreteStep = direction;
                return;
            }

            if (Time.unscaledTime >= _nextRepeatTime)
            {
                _nextRepeatTime = Time.unscaledTime + Mathf.Max(0.02f, repeatRate);
                _frameDiscreteStep = direction;
                return;
            }

            _frameDiscreteStep = Vector2Int.zero;
        }

        private static InputSystemUIInputModule GetUIInputModule()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null)
                return null;

            if (eventSystem.currentInputModule is InputSystemUIInputModule currentModule)
                return currentModule;

            return eventSystem.GetComponent<InputSystemUIInputModule>();
        }

        private static InputAction ResolveAction(string actionName)
        {
            var module = GetUIInputModule();
            if (module != null && module.actionsAsset != null)
            {
                var asset = module.actionsAsset;
                if (asset != _cachedAsset)
                {
                    _cachedAsset = asset;
                    _cachedUiMap = asset.FindActionMap(UIMapName, false);
                    _cachedActions.Clear();
                }
                if (_cachedUiMap != null)
                {
                    if (!_cachedUiMap.enabled)
                        _cachedUiMap.Enable();
                    if (!_cachedActions.TryGetValue(actionName, out var action))
                    {
                        action = _cachedUiMap.FindAction(actionName, false);
                        _cachedActions.Add(actionName, action);
                    }
                    if (action != null)
                        return action;
                }
            }

            var player = PlayerRegistry.Current;
            if (
                player != null
                && player.TryGetComponent<PlayerInput>(out var playerInput)
                && playerInput.actions != null
            )
            {
                var uiMap = playerInput.actions.FindActionMap(UIMapName, false);
                var action = uiMap?.FindAction(actionName, false);
                if (action != null)
                {
                    if (!action.enabled)
                        action.Enable();
                    return action;
                }
            }

            WarnMissingOnce(actionName);
            return null;
        }

        // 見つからないアクションは名前ごとに1回だけ知らせる(UI は毎フレーム問い合わせるため)
        private static void WarnMissingOnce(string actionName)
        {
            if (!_warnedMissing.Add(actionName))
                return;
            Debug.LogWarning(
                $"[UIInputActionMap] UI アクション '{actionName}' が見つかりません。"
                    + " EventSystem の InputSystemUIInputModule に PlayerInputActions が設定されているか確認してください。"
            );
        }

        // Domain Reload を切った Editor で Play を繰り返しても、毎回警告し直せるようにする
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetWarnings() => _warnedMissing.Clear();
    }
}
