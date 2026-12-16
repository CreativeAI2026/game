using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.UI
{
    /// <summary>
    /// マウスカーソルの見た目をゲーム用の画像に差し替える。表示・非表示とロックは各画面が受け持つ。
    /// </summary>
    public sealed class MenuCursorAppearance : MonoBehaviour
    {
        // 取り込み設定の Texture Type を Cursor にした画像を使う(OS のカーソルとして描くため)
        [SerializeField]
        private Texture2D _cursorTexture;

        [SerializeField, Tooltip("画像の左上からのクリック位置(ピクセル)。矢印の先端に合わせる")]
        private Vector2 _hotspot;

        private void Awake() =>
            Assert.IsNotNull(_cursorTexture, $"{name}: カーソル画像が未設定です");

        private void OnEnable() => Cursor.SetCursor(_cursorTexture, _hotspot, CursorMode.Auto);

        private void OnDisable() => Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
    }
}
