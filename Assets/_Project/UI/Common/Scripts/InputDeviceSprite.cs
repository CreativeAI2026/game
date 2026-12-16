using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 最後に操作したデバイスに合わせて、操作ボタンの画像をキーボード用とゲームパッド用で差し替える。
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class InputDeviceSprite : MonoBehaviour
    {
        [SerializeField]
        private Sprite _keyboardMouseSprite;

        [SerializeField]
        private Sprite _gamepadSprite;

        private Image _image;

        private void Awake()
        {
            _image = GetComponent<Image>();
            Assert.IsNotNull(_keyboardMouseSprite, $"{name}: キーボード用の画像が未設定です");
            Assert.IsNotNull(_gamepadSprite, $"{name}: ゲームパッド用の画像が未設定です");
        }

        private void OnEnable()
        {
            InputDeviceTracker.Changed += Apply;
            Apply(InputDeviceTracker.Current);
        }

        private void OnDisable() => InputDeviceTracker.Changed -= Apply;

        private void Apply(InputDeviceKind kind) =>
            _image.sprite = kind == InputDeviceKind.Gamepad ? _gamepadSprite : _keyboardMouseSprite;
    }
}
