using System.Collections;
using TMPro;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// エンディングの題名を画面の右下に出す。暗転した幕の上に重ねて、フェードで現れてフェードで消える。
    /// 会話UIルートの親の子として実行時に生成する(DialogueBackdrop と同じ作り)。
    /// </summary>
    internal sealed class DialogueEndingCaption
    {
        public const float DefaultSeconds = 4f;
        public const float MaxSeconds = 30f;

        private const float FadeSeconds = 0.8f;
        private const float FontSize = 36f;
        private static readonly Vector2 Margin = new(96f, 72f);

        private readonly Transform _parent;
        private readonly TMP_FontAsset _font;
        private TextMeshProUGUI _text;

        /// <param name="parent">全画面の親(会話UIルートの親)</param>
        /// <param name="font">会話の本文と同じフォント。null なら TMP の既定</param>
        public DialogueEndingCaption(Transform parent, TMP_FontAsset font)
        {
            _parent = parent;
            _font = font;
        }

        /// <summary>題名を右下に出し、<paramref name="seconds"/> 秒(フェード込み)で消す。</summary>
        public IEnumerator Show(string text, float seconds)
        {
            TextMeshProUGUI label = EnsureText();
            label.text = text;
            label.rectTransform.SetAsLastSibling();
            label.gameObject.SetActive(true);

            seconds = Mathf.Clamp(seconds, 0f, MaxSeconds);
            float fade = Mathf.Min(FadeSeconds, seconds / 2f);
            float hold = seconds - fade * 2f;

            yield return Fade(label, 0f, 1f, fade);
            yield return new WaitForSecondsRealtime(hold);
            yield return Fade(label, 1f, 0f, fade);
            label.gameObject.SetActive(false);
        }

        /// <summary>会話の終わりに片付ける(次の会話に持ち越さない)。</summary>
        public void Reset()
        {
            if (_text != null)
                _text.gameObject.SetActive(false);
        }

        private static IEnumerator Fade(TMP_Text label, float from, float to, float seconds)
        {
            label.alpha = from;
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                label.alpha = Mathf.Lerp(from, to, elapsed / seconds);
                yield return null;
            }
            label.alpha = to;
        }

        private TextMeshProUGUI EnsureText()
        {
            if (_text != null)
                return _text;

            var go = new GameObject(
                "EndingCaption",
                typeof(RectTransform),
                typeof(TextMeshProUGUI)
            );
            var rect = (RectTransform)go.transform;
            rect.SetParent(_parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Margin;
            rect.offsetMax = -Margin;

            _text = go.GetComponent<TextMeshProUGUI>();
            if (_font != null)
                _text.font = _font;
            _text.fontSize = FontSize;
            _text.color = Color.white;
            _text.alignment = TextAlignmentOptions.BottomRight;
            _text.raycastTarget = false;
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            go.SetActive(false);
            return _text;
        }
    }
}
