using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 検証用ビルドの始めと終わりに、遊ぶ人への案内を画面いっぱいに出す。
    /// 操作はキーで受けるので、ボタンは置かない。
    /// </summary>
    public sealed class PanicMessageScreen
    {
        // 戦闘の画面（HUD など）が残っていても隠れるよう、振り返りの画面（300）より手前に出す
        private const int SortingOrder = 310;

        private static readonly Color BackgroundColor = new Color(0.04f, 0.04f, 0.05f, 1f);

        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _body;

        public PanicMessageScreen(Transform parent)
        {
            Transform canvas = PanicUiFactory
                .CreateCanvas(parent, "PanicMessageCanvas", SortingOrder)
                .transform;
            Image background = PanicUiFactory.CreateImage(canvas, "Background", BackgroundColor);
            PanicUiFactory.Stretch(background.rectTransform);

            _title = PanicUiFactory.CreateText(
                canvas,
                "Title",
                string.Empty,
                48f,
                new Vector2(0f, 300f),
                new Vector2(1600f, 100f)
            );
            _body = PanicUiFactory.CreateText(
                canvas,
                "Body",
                string.Empty,
                32f,
                new Vector2(0f, -40f),
                new Vector2(1600f, 520f)
            );
        }

        /// <summary>見出しと本文を差し替える。</summary>
        public void Show(string title, string body)
        {
            _title.text = title;
            _body.text = body;
        }
    }
}
