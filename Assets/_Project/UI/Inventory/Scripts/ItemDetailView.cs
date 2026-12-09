using CreativeAI.Gameplay;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 選んだ所持品1つ分の詳細(アイコン・名前・分類・性能・説明・パラメータ)を表示する。
    /// </summary>
    public sealed class ItemDetailView : MonoBehaviour
    {
        [SerializeField]
        private Image _icon;

        [SerializeField]
        private TMP_Text _name;

        [SerializeField]
        private TMP_Text _category;

        [SerializeField]
        private TMP_Text _stats;

        [SerializeField]
        private TMP_Text _description;

        [SerializeField]
        private ItemParameterListView _parameters;

        [SerializeField]
        private float _iconSpinDuration = 1f;

        [SerializeField, Min(0.001f)]
        private float _characterInterval = 1f / 60f;

        private ItemStack _displayedStack;
        private FontStyles _defaultNameFontStyle;
        private bool _hasDefaultNameFontStyle;
        private TextTypewriter _typewriter;

        private TextTypewriter Typewriter => _typewriter ??= new TextTypewriter(this);

        private void Awake() => Clear();

        /// <summary>何も表示していない状態に戻す。</summary>
        public void Clear()
        {
            KillTweens();
            _displayedStack = null;

            if (_icon != null)
            {
                _icon.sprite = null;
                _icon.color = Color.clear;
                _icon.rectTransform.localRotation = Quaternion.identity;
            }

            ApplyNameUnderline(false);
            SetTextImmediately(_name, string.Empty);
            SetTextImmediately(_category, string.Empty);
            SetTextImmediately(_stats, string.Empty);
            SetTextImmediately(_description, string.Empty);
            if (_parameters != null)
                _parameters.SetItem(null);
        }

        /// <summary>
        /// 所持品1つ分を表示する。個体ごとにロール値が違うので ItemStack を受け取る。
        /// </summary>
        public void Show(ItemStack stack)
        {
            if (stack?.Data == null)
            {
                Clear();
                return;
            }

            ApplyNameUnderline(true);

            if (stack == _displayedStack)
            {
                PlayIconSpin(0f);
                return;
            }

            KillTweens();
            _displayedStack = stack;

            RefreshIcon(stack.Data);
            RefreshTexts(stack);
        }

        private void RefreshIcon(ItemData item)
        {
            if (_icon == null)
                return;

            bool hasIcon = item.icon != null;
            _icon.sprite = hasIcon ? item.icon : null;
            _icon.color = hasIcon ? Color.white : Color.clear;

            if (hasIcon)
                PlayIconSpin(180f);
            else
                _icon.rectTransform.localRotation = Quaternion.identity;
        }

        private void RefreshTexts(ItemStack stack)
        {
            var item = stack.Data;
            SetTextImmediately(_name, item.itemName);
            SetTextImmediately(_category, $"[{item.category.ToDisplayName()}]");
            TypeText(_stats, ItemStatTextFormatter.BuildStatsText(stack));
            TypeText(_description, item.description);
            if (_parameters != null && _description != null)
                _description.gameObject.SetActive(!string.IsNullOrWhiteSpace(item.description));
            if (_parameters != null)
                _parameters.SetItem(stack);
            RebuildLayout();
            if (_parameters != null)
            {
                var scroll = _parameters.GetComponentInParent<ScrollRect>();
                if (scroll != null)
                    scroll.verticalNormalizedPosition = 1;
            }
        }

        private void RebuildLayout()
        {
            if (transform is not RectTransform rectTransform)
                return;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
        }

        // 閉じると文字送りのコルーチンが止まるので、途中で止まったままにならないよう全文を出しておく
        private void OnDisable() => _typewriter?.CompleteAll();

        private void KillTweens()
        {
            DOTween.Kill(this);
            if (_icon != null)
                _icon.rectTransform.DOKill();
        }

        private void CaptureDefaultNameFontStyle()
        {
            if (_hasDefaultNameFontStyle || _name == null)
                return;

            _defaultNameFontStyle = _name.fontStyle;
            _hasDefaultNameFontStyle = true;
        }

        private void ApplyNameUnderline(bool hasItem)
        {
            if (_name == null)
                return;

            CaptureDefaultNameFontStyle();
            _name.fontStyle = hasItem
                ? _defaultNameFontStyle
                : _defaultNameFontStyle & ~FontStyles.Underline;
        }

        private static void SetTextImmediately(TMP_Text target, string text)
        {
            if (target == null)
                return;

            target.text = text;
            target.maxVisibleCharacters = int.MaxValue;
        }

        private void TypeText(TMP_Text target, string text) =>
            Typewriter.Play(target, text, 0f, _characterInterval);

        private void PlayIconSpin(float startYaw)
        {
            if (_icon == null || _icon.sprite == null)
                return;

            var iconRect = _icon.rectTransform;
            iconRect.DOKill();
            iconRect.localRotation = Quaternion.Euler(0f, startYaw, 0f);

            iconRect
                .DORotate(new Vector3(0f, 360f, 0f), _iconSpinDuration, RotateMode.FastBeyond360)
                .SetEase(Ease.OutQuint)
                .SetUpdate(true);
        }
    }
}
