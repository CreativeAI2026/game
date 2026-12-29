using CreativeAI.Gameplay;
using TMPro;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// 最後に操作したデバイスに合わせて、操作説明の文字をキーボード用とゲームパッド用で差し替える。
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class InputDeviceText : MonoBehaviour
    {
        [SerializeField, TextArea]
        private string _keyboardMouseText;

        [SerializeField, TextArea]
        private string _gamepadText;

        private TMP_Text _text;

        private void Awake() => _text = GetComponent<TMP_Text>();

        private void OnEnable()
        {
            InputDeviceTracker.Changed += Apply;
            Apply(InputDeviceTracker.Current);
        }

        private void OnDisable() => InputDeviceTracker.Changed -= Apply;

        private void Apply(InputDeviceKind kind) =>
            _text.text = kind == InputDeviceKind.Gamepad ? _gamepadText : _keyboardMouseText;
    }
}
