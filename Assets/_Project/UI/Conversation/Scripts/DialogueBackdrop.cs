using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 会話の背景まわりの演出面。会話UIルートの子として実行時に生成する。
    /// 下から 背景画像 → 色の幕(暗転) → (立ち絵・ウィンドウ) の順に重なる。
    /// </summary>
    internal sealed class DialogueBackdrop
    {
        public const float MaxFadeSeconds = 10f;

        private readonly Transform _anchor; // 会話UIルート。背面の層はこの直前に差し込む
        private readonly Transform _parent;
        private Image _picture;
        private Image _fill;

        /// <summary>背景の演出面を置く親(会話UIルートの親)。</summary>
        public Transform Parent => _parent;

        /// <param name="anchor">
        /// 会話UIルート。会話UIは非会話中 alpha=0 なので、黒幕はその内側ではなく親の直下・ルートの背面に置く
        /// (内側だと会話UIの出現に合わせて黒もフェードインし、開始直後に背景が一瞬見えてしまう)。
        /// </param>
        public DialogueBackdrop(Transform anchor)
        {
            _anchor = anchor;
            _parent = anchor.parent != null ? anchor.parent : anchor;
        }

        /// <summary>色の幕を即座に不透明にする。</summary>
        public void SetColor(Color color)
        {
            Image fill = EnsureFill();
            fill.color = new Color(color.r, color.g, color.b, 1f);
            fill.gameObject.SetActive(true);
        }

        /// <summary>色の幕を、その色へフェードして覆う。</summary>
        public IEnumerator FadeTo(Color color, float seconds)
        {
            Image fill = EnsureFill();
            Color from = fill.gameObject.activeSelf
                ? fill.color
                : new Color(color.r, color.g, color.b, 0f);
            yield return Fade(fill, from, new Color(color.r, color.g, color.b, 1f), seconds);
        }

        /// <summary>色の幕が薄れて消えていく。幕が出ていなければ何もしない。</summary>
        public IEnumerator FadeToClear(float seconds)
        {
            if (_fill == null || !_fill.gameObject.activeSelf)
                yield break;
            Color from = _fill.color;
            yield return Fade(_fill, from, new Color(from.r, from.g, from.b, 0f), seconds);
        }

        /// <summary>背景画像を差し替える(フェードで現れる)。</summary>
        public IEnumerator ShowPicture(Sprite sprite, float seconds)
        {
            Image picture = EnsurePicture();
            picture.sprite = sprite;
            yield return Fade(picture, new Color(1f, 1f, 1f, 0f), Color.white, seconds);
        }

        /// <summary>会話の終わりに演出面を片付ける(次の会話に持ち越さない)。</summary>
        public void Reset()
        {
            foreach (Image image in new[] { _picture, _fill })
                if (image != null)
                    image.gameObject.SetActive(false);
        }

        private static IEnumerator Fade(Image image, Color from, Color to, float seconds)
        {
            seconds = Mathf.Clamp(seconds, 0f, MaxFadeSeconds);
            image.gameObject.SetActive(true);
            image.color = from;
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                image.color = Color.Lerp(from, to, elapsed / seconds);
                yield return null;
            }
            image.color = to;
            if (to.a <= 0f)
                image.gameObject.SetActive(false);
        }

        private Image EnsurePicture() =>
            _picture != null ? _picture : _picture = Create("BackdropPicture");

        private Image EnsureFill() => _fill != null ? _fill : _fill = Create("BackdropFill");

        /// <summary>
        /// 全画面の Image を会話UIルートの背面に作る(背景画像は色の幕のさらに下)。
        /// </summary>
        private Image Create(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(_parent, false);
            Transform above = _fill != null && _picture == null ? _fill.transform : _anchor;
            rect.SetSiblingIndex(above.GetSiblingIndex());
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            image.color = new Color(1f, 1f, 1f, 0f);
            go.SetActive(false);
            return image;
        }
    }
}
