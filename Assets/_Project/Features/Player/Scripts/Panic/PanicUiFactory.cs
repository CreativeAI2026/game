using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 検証用ビルドの画面（振り返り・案内・アンケート）の部品を、実行中に作る。
    /// 検証の時だけ使う画面なので、シーンにもプレハブにも置かない。1920×1080 を基準に、画面の大きさに合わせて拡大縮小する。
    /// </summary>
    public static class PanicUiFactory
    {
        public static readonly Color ButtonColor = new Color(0.22f, 0.22f, 0.26f, 1f);
        public static readonly Color TextColor = new Color(0.95f, 0.95f, 0.95f, 1f);

        /// <summary>画面いっぱいの Canvas を作る。sortingOrder が大きいほど手前に出る。</summary>
        public static GameObject CreateCanvas(Transform parent, string objectName, int sortingOrder)
        {
            var canvasObject = new GameObject(objectName);
            canvasObject.hideFlags = HideFlags.DontSave;
            canvasObject.transform.SetParent(parent, false);

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasObject.AddComponent<GraphicRaycaster>();
            return canvasObject;
        }

        /// <summary>色を塗った四角を作る。</summary>
        public static Image CreateImage(Transform parent, string objectName, Color color)
        {
            var imageObject = new GameObject(objectName, typeof(RectTransform));
            imageObject.transform.SetParent(parent, false);
            var image = imageObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        /// <summary>中央揃えの文字を作る。</summary>
        public static TextMeshProUGUI CreateText(
            Transform parent,
            string objectName,
            string content,
            float fontSize,
            Vector2 position,
            Vector2 size
        )
        {
            var textObject = new GameObject(objectName, typeof(RectTransform));
            textObject.transform.SetParent(parent, false);
            var text = textObject.AddComponent<TextMeshProUGUI>();
            // 既定フォント（TMP Settings）は日本語を含む NotoSansJP なので、フォントは指定しない
            text.text = content;
            text.fontSize = fontSize;
            text.color = TextColor;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = size;
            return text;
        }

        /// <summary>文字の付いたボタンを作る。</summary>
        public static GameObject CreateButton(
            Transform parent,
            string label,
            Vector2 position,
            UnityEngine.Events.UnityAction onClick,
            Vector2? size = null,
            float fontSize = 30f
        )
        {
            Image image = CreateImage(parent, label, ButtonColor);
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size ?? new Vector2(420f, 80f);

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            TextMeshProUGUI text = CreateText(
                image.transform,
                "Label",
                label,
                fontSize,
                Vector2.zero,
                image.rectTransform.sizeDelta
            );
            Stretch(text.rectTransform);
            return image.gameObject;
        }

        /// <summary>親いっぱいに広げる。</summary>
        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
