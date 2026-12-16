using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 最後に操作されたデバイスがキーボード/マウスかゲームパッドかを覚え、変わったときに知らせる。
    /// PlayerInput に頼らず入力イベントから判定するので、プレイヤーのいない画面やメニュー中でも同じ結果になる。
    /// </summary>
    public static class InputDeviceTracker
    {
        // スティックのわずかなズレで切り替わらないよう、これ未満の倒し具合は操作と数えない
        private const float GamepadMagnitudeThreshold = 0.3f;

        // 机の振動などマウスの細かいブレで切り替わらないよう、1回の移動量(ピクセル)がこれ以下なら数えない
        private const float MouseMotionThreshold = 3f;

        // パッドでカーソルを動かすと本物のマウスも移すため、その直後のマウス移動は操作と数えない
        private const float WarpIgnoreSeconds = 0.1f;

        // onEvent は独自の += 構文のため、メソッドをそのまま渡せない。デリゲートにして使い回す
        private static readonly Action<InputEventPtr, InputDevice> InputEventHandler = OnInputEvent;

        private static float _ignoreMouseMotionUntil;

        /// <summary>最後に操作されたデバイスの種類。起動直後はキーボード/マウス。</summary>
        public static InputDeviceKind Current { get; private set; } = InputDeviceKind.KeyboardMouse;

        /// <summary>デバイスの種類が変わったときに、新しい種類を渡して呼ばれる。</summary>
        public static event Action<InputDeviceKind> Changed;

        /// <summary>
        /// プログラムから本物のマウスカーソルを動かした直後に呼ぶ。その移動でキーボード/マウスへ切り替わらないようにする。
        /// </summary>
        public static void IgnoreMouseMotionBriefly() =>
            _ignoreMouseMotionUntil = Time.unscaledTime + WarpIgnoreSeconds;

        // Domain Reload を切った Editor で Play を繰り返しても、前回の状態を持ち越さない
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            Current = InputDeviceKind.KeyboardMouse;
            Changed = null;
            _ignoreMouseMotionUntil = 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            InputSystem.onEvent -= InputEventHandler;
            InputSystem.onEvent += InputEventHandler;
        }

        private static void OnInputEvent(InputEventPtr eventPtr, InputDevice device)
        {
            if (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>())
                return;

            if (!TryClassify(eventPtr, device, out InputDeviceKind kind) || kind == Current)
                return;

            Current = kind;
            Changed?.Invoke(kind);
        }

        private static bool TryClassify(
            InputEventPtr eventPtr,
            InputDevice device,
            out InputDeviceKind kind
        )
        {
            switch (device)
            {
                case Gamepad:
                    kind = InputDeviceKind.Gamepad;
                    return IsGamepadOperated(eventPtr, device);
                case Keyboard:
                    kind = InputDeviceKind.KeyboardMouse;
                    return eventPtr.HasButtonPress();
                // パッドでカーソルを動かすための仮想マウス(native ではない)は数えない
                case Mouse mouse when mouse.native:
                    kind = InputDeviceKind.KeyboardMouse;
                    return IsMouseOperated(eventPtr, mouse);
                default:
                    kind = default;
                    return false;
            }
        }

        private static bool IsGamepadOperated(InputEventPtr eventPtr, InputDevice device)
        {
            foreach (
                var _ in eventPtr.EnumerateControls(
                    InputControlExtensions.Enumerate.IgnoreControlsInDefaultState,
                    device,
                    GamepadMagnitudeThreshold
                )
            )
                return true;
            return false;
        }

        private static bool IsMouseOperated(InputEventPtr eventPtr, Mouse mouse)
        {
            if (eventPtr.HasButtonPress())
                return true;
            if (
                mouse.scroll.ReadValueFromEvent(eventPtr, out Vector2 scroll)
                && scroll != Vector2.zero
            )
                return true;
            return Time.unscaledTime >= _ignoreMouseMotionUntil
                && mouse.delta.ReadValueFromEvent(eventPtr, out Vector2 delta)
                && delta.magnitude > MouseMotionThreshold;
        }
    }
}
