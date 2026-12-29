using System.Collections.Generic;
using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// メニューと会話の間、ゲームパッドでマウスカーソルを操作させる(移動・クリック・スクロール)。
    /// 割り当ては UI マップの CursorMove / CursorClick / CursorScroll。
    /// </summary>
    /// <remarks>
    /// 本物のマウスを止めずに併用できるよう、カーソルの位置は本物のマウスを動かして合わせ、
    /// クリックとホイールは追加した仮想マウスから UI へ送る。
    /// (Input System の VirtualMouseInput は、OS のカーソルを使う設定にすると本物のマウスを無効にするため使わない)
    /// </remarks>
    public sealed class GamepadCursor : MonoBehaviour
    {
        // 解像度が違っても同じ速さに見えるよう、縦 1080 ピクセルの画面を基準に速さを決める
        private const float ReferenceScreenHeight = 1080f;

        [
            SerializeField,
            Tooltip("スティックを倒し切ったときに 1 秒で進む距離(縦 1080 ピクセルの画面での値)")
        ]
        private float _speed = 1200f;

        [
            SerializeField,
            Tooltip(
                "右スティックを倒し切ったときに、カーソル下のスクロール領域が 1 秒で進む距離(Canvas 上の単位)"
            )
        ]
        private float _scrollRectSpeed = 800f;

        [
            SerializeField,
            Tooltip(
                "スクロール領域の外(マップの階・拡大など)で、右スティックを倒し切ったときに 1 秒あたり送るホイールの目盛り数"
            )
        ]
        private float _scrollTicksPerSecond = 8f;

        private static readonly List<RaycastResult> RaycastHits = new();

        private Mouse _virtualMouse;
        private Vector2 _position;
        private bool _ownsPosition;
        private bool _leftButtonDown;
        private float _scrollRemainder;
        private float _lastUpdateTime;

        private void OnEnable()
        {
            _virtualMouse = InputSystem.AddDevice<Mouse>("GamepadCursorMouse");
            _lastUpdateTime = Time.unscaledTime;
            InputSystem.onAfterUpdate += OnAfterInputUpdate;
        }

        private void OnDisable()
        {
            InputSystem.onAfterUpdate -= OnAfterInputUpdate;
            if (_virtualMouse != null && _virtualMouse.added)
                InputSystem.RemoveDevice(_virtualMouse);
            _virtualMouse = null;
            ResetOperation();
        }

        // UI の入力モジュールが読む前に仮想マウスを更新しておくため、入力の更新直後に動かす
        private void OnAfterInputUpdate()
        {
            if (InputState.currentUpdateType == InputUpdateType.Editor)
                return;

            float now = Time.unscaledTime;
            float deltaTime = now - _lastUpdateTime;
            _lastUpdateTime = now;

            Mouse systemMouse = IsCursorInUse() ? FindSystemMouse() : null;
            if (systemMouse == null)
            {
                ReleaseIfHeld();
                ResetOperation();
                return;
            }

            // マウスで動かした後は、その位置から続けて動かす
            if (!_ownsPosition)
            {
                _position = systemMouse.position.ReadValue();
                _ownsPosition = true;
            }

            bool moved = TryMove(systemMouse, deltaTime);
            float scrollTicks = TakeScrollTicks(deltaTime);
            bool pressed = UIInputActionMap.IsPressed(UIInputActionMap.CursorClick);
            if (!moved && scrollTicks == 0f && pressed == _leftButtonDown)
                return;

            _leftButtonDown = pressed;
            SendVirtualMouseState(scrollTicks);
        }

        // パッドで操作しているときだけ動かす。マウスに持ち替えたらマウスに任せる
        private static bool IsCursorInUse() =>
            InputDeviceTracker.Current == InputDeviceKind.Gamepad
            && Cursor.visible
            && (GameModeManager.MenuOpen || GameModeManager.Current == GameMode.Dialogue);

        private bool TryMove(Mouse systemMouse, float deltaTime)
        {
            Vector2 input = UIInputActionMap.ReadVector2(UIInputActionMap.CursorMove);
            if (input == Vector2.zero || deltaTime <= 0f)
                return false;

            float speed = _speed * Screen.height / ReferenceScreenHeight;
            Vector2 next = _position + input * (speed * deltaTime);
            _position = new Vector2(
                Mathf.Clamp(next.x, 0f, Screen.width - 1),
                Mathf.Clamp(next.y, 0f, Screen.height - 1)
            );
            systemMouse.WarpCursorPosition(_position);
            InputDeviceTracker.IgnoreMouseMotionBriefly();
            return true;
        }

        // カーソル下にスクロール領域があれば滑らかに動かし、なければホイールの目盛りを返す
        private float TakeScrollTicks(float deltaTime)
        {
            float input = UIInputActionMap.ReadVector2(UIInputActionMap.CursorScroll).y;
            if (input == 0f || deltaTime <= 0f)
            {
                _scrollRemainder = 0f;
                return 0f;
            }

            if (TryScrollRectUnderCursor(input, deltaTime))
            {
                _scrollRemainder = 0f;
                return 0f;
            }

            // マップの階切り替え・拡大は「ホイールが 0 でなければ 1 段」の作りなので、
            // 倒した量をためて 1 目盛りずつ送る(毎フレーム送ると毎フレーム段が変わる)
            _scrollRemainder += input * _scrollTicksPerSecond * deltaTime;
            float ticks = (int)_scrollRemainder;
            _scrollRemainder -= ticks;
            return ticks;
        }

        // ホイールの目盛り送りだと 1 目盛りずつ飛んで、読んでいた行を見失うため、位置を毎フレーム少しずつ動かす
        private bool TryScrollRectUnderCursor(float input, float deltaTime)
        {
            ScrollRect scrollRect = FindScrollRectAt(_position);
            if (scrollRect == null || !scrollRect.vertical)
                return false;

            RectTransform viewport =
                scrollRect.viewport != null
                    ? scrollRect.viewport
                    : (RectTransform)scrollRect.transform;
            float scrollable = scrollRect.content.rect.height - viewport.rect.height;
            if (scrollable <= 0f)
                return true;

            // 上に倒すと上(先頭側)へ。normalized は 1 が先頭
            scrollRect.velocity = Vector2.zero;
            scrollRect.verticalNormalizedPosition = Mathf.Clamp01(
                scrollRect.verticalNormalizedPosition
                    + input * _scrollRectSpeed * deltaTime / scrollable
            );
            return true;
        }

        private static ScrollRect FindScrollRectAt(Vector2 screenPosition)
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null)
                return null;

            RaycastHits.Clear();
            eventSystem.RaycastAll(
                new PointerEventData(eventSystem) { position = screenPosition },
                RaycastHits
            );
            return RaycastHits.Count > 0
                ? RaycastHits[0].gameObject.GetComponentInParent<ScrollRect>()
                : null;
        }

        private void SendVirtualMouseState(float scrollTicks)
        {
            var state = new MouseState
            {
                position = _position,
                scroll = new Vector2(0f, scrollTicks),
            }.WithButton(MouseButton.Left, _leftButtonDown);
            InputState.Change(_virtualMouse, state);
        }

        // メニューを閉じた・マウスに持ち替えたときに、押しっぱなしのクリックを残さない
        private void ReleaseIfHeld()
        {
            if (!_leftButtonDown || _virtualMouse == null)
                return;
            _leftButtonDown = false;
            SendVirtualMouseState(0f);
        }

        private void ResetOperation()
        {
            _ownsPosition = false;
            _leftButtonDown = false;
            _scrollRemainder = 0f;
        }

        private static Mouse FindSystemMouse()
        {
            var devices = InputSystem.devices;
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i] is Mouse mouse && mouse.native)
                    return mouse;
            }
            return null;
        }
    }
}
