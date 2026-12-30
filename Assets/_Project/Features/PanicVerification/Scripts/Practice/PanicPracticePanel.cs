using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 操作の練習で、今やる操作を画面の上に出す。
    /// </summary>
    public sealed class PanicPracticePanel
    {
        // 操作説明の一覧（5）や HUD より手前に出す
        private const int SortingOrder = 20;

        private static readonly Color BackgroundColor = new Color(0.04f, 0.04f, 0.05f, 0.75f);

        private readonly TextMeshProUGUI _header;
        private readonly TextMeshProUGUI _instruction;

        public PanicPracticePanel(Transform parent)
        {
            Transform canvas = PanicUiFactory
                .CreateCanvas(parent, "PanicPracticeCanvas", SortingOrder)
                .transform;
            Image background = PanicUiFactory.CreateImage(canvas, "Background", BackgroundColor);
            background.raycastTarget = false;
            background.rectTransform.anchoredPosition = new Vector2(0f, 420f);
            background.rectTransform.sizeDelta = new Vector2(1000f, 190f);

            _header = PanicUiFactory.CreateText(
                canvas,
                "Header",
                string.Empty,
                26f,
                new Vector2(0f, 485f),
                new Vector2(960f, 40f)
            );
            _instruction = PanicUiFactory.CreateText(
                canvas,
                "Instruction",
                string.Empty,
                36f,
                new Vector2(0f, 400f),
                new Vector2(960f, 130f)
            );
        }

        /// <summary>見出しと本文を差し替える。</summary>
        public void Show(string header, string instruction)
        {
            _header.text = header;
            _instruction.text = instruction;
        }
    }
}
