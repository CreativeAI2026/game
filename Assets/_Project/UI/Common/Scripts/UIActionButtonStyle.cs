using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>実行するボタン(使用する・セーブする など)の色を揃える。文字の色は、押せるかどうかで切り替える。</summary>
    public sealed class UIActionButtonStyle : MonoBehaviour
    {
        // 押したあと選択が残っても、ふだんと同じ色に見せる
        private static readonly ColorBlock Colors = new()
        {
            normalColor = UIVisualTheme.Action,
            selectedColor = UIVisualTheme.Action,
            highlightedColor = new Color32(204, 210, 249, 255),
            pressedColor = new Color32(102, 113, 172, 255),
            disabledColor = new Color32(89, 102, 122, 179),
            colorMultiplier = 1f,
            fadeDuration = 0.1f,
        };

        [SerializeField]
        private Button _button;

        [SerializeField]
        private TMP_Text _label;

        private void OnEnable()
        {
            _button.targetGraphic.color = Color.white; // ボタンの色は画像の色に掛け合わされる
            _button.transition = Selectable.Transition.ColorTint;
            _button.colors = Colors;
            RefreshLabel();
        }

        private void LateUpdate() => RefreshLabel();

        private void RefreshLabel() =>
            _label.color = _button.interactable ? UIVisualTheme.ActionInk : UIVisualTheme.Muted;
    }
}
