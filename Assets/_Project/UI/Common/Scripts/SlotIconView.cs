using CreativeAI.Gameplay;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>スロットのアイテムアイコン。枠(_fitRect)に合わせて大きさと位置をそろえ、空のときは薄くするか隠す。</summary>
    public sealed class SlotIconView : MonoBehaviour
    {
        [SerializeField]
        private Image _image;

        [SerializeField]
        private RectTransform _fitRect;

        [SerializeField, Range(0.1f, 1f)]
        private float _fillRatio = 0.9f;

        [SerializeField, Range(0f, 1f)]
        private float _emptyAlpha;

        private Color _baseColor = Color.white;
        private bool _hasCachedBaseColor;
        private bool _layoutRefreshPending;

        /// <summary>アイコンを収める枠。</summary>
        public RectTransform FitRect => _fitRect;

        /// <summary>アイコン画像の RectTransform。</summary>
        public RectTransform IconRect => _image != null ? _image.rectTransform : null;

        /// <summary>アイテムのアイコンを出す(null なら空にする)。</summary>
        public void SetIcon(ItemData item) => SetIcon(item != null ? item.icon : null);

        /// <summary>画像を出す(null なら空にする)。</summary>
        public void SetIcon(Sprite sprite)
        {
            CacheBaseColor();
            _image.sprite = sprite;
            RefreshLayout();
            ApplyVisibility(sprite != null);
        }

        /// <summary>空にする。</summary>
        public void Clear() => SetIcon((Sprite)null);

        /// <summary>空のときの不透明度を変える。</summary>
        public void SetEmptyAlpha(float alpha)
        {
            _emptyAlpha = Mathf.Clamp01(alpha);
            CacheBaseColor();
            ApplyVisibility(_image.sprite != null);
        }

        /// <summary>アイコンにかかっている演出を止める。</summary>
        public void KillTween()
        {
            _image.DOKill();
            _image.rectTransform.DOKill();
        }

        /// <summary>演出を止め、大きさと表示を元に戻す。</summary>
        public void ResetVisual()
        {
            CacheBaseColor();
            KillTween();
            _image.rectTransform.localScale = Vector3.one;
            ApplyVisibility(_image.sprite != null);
        }

        /// <summary>枠の大きさに合わせてアイコンを置き直す。枠の大きさが未確定なら次のフレームでやり直す。</summary>
        public void RefreshLayout()
        {
            CacheBaseColor();
            if (_fitRect == null)
                return;

            Vector2 fitSize = _fitRect.rect.size;
            if (fitSize.x <= 0f || fitSize.y <= 0f)
            {
                _layoutRefreshPending = true;
                return;
            }

            var iconRect = _image.rectTransform;
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);

            // PNG内で揃えた絵の面積と光学的な位置を保つため、キャンバス全体を基準にする。
            Vector2 iconSize = fitSize * _fillRatio;
            if (_image.sprite != null)
            {
                Vector2 spriteSize = _image.sprite.rect.size;
                float scale = Mathf.Min(iconSize.x / spriteSize.x, iconSize.y / spriteSize.y);
                iconSize = spriteSize * scale;
            }

            var iconParent = iconRect.parent as RectTransform;
            if (iconParent != null)
            {
                Vector3 fitCenterWorld = _fitRect.TransformPoint(_fitRect.rect.center);
                Vector3 fitCenterLocal = iconParent.InverseTransformPoint(fitCenterWorld);
                iconRect.localPosition = new Vector3(fitCenterLocal.x, fitCenterLocal.y, 0f);
            }
            else
            {
                iconRect.anchoredPosition = Vector2.zero;
            }

            iconRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, iconSize.x);
            iconRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, iconSize.y);
            _image.preserveAspect = true;
            _layoutRefreshPending = false;
        }

        private void OnEnable()
        {
            CacheBaseColor();
            RefreshLayout();
            ApplyVisibility(_image.sprite != null);
        }

        private void OnDisable() => KillTween();

        private void LateUpdate()
        {
            if (_layoutRefreshPending)
                RefreshLayout();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled)
                RefreshLayout();
        }

        // 元の色を一度だけ覚える(透明度だけを変えて戻すため)
        private void CacheBaseColor()
        {
            if (_hasCachedBaseColor)
                return;
            _baseColor = _image.color;
            _hasCachedBaseColor = true;
        }

        private void ApplyVisibility(bool hasIcon)
        {
            bool visible = hasIcon || _emptyAlpha > 0f;
            _image.gameObject.SetActive(visible);
            SetAlpha(hasIcon ? 1f : _emptyAlpha);
        }

        private void SetAlpha(float alpha)
        {
            var color = _baseColor;
            color.a = alpha;
            _image.color = color;
        }
    }
}
