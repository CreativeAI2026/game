using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 絞り込みタブのボタン1つ。選択中は背景を明るくして下線を出す。
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class TabButton : MonoBehaviour
    {
        [SerializeField]
        private Image _background;

        [SerializeField]
        private RectTransform _underline;

        [SerializeField]
        [Tooltip("選んでいるかで色を変える文字とアイコン")]
        private Graphic[] _inks = Array.Empty<Graphic>();

        [SerializeField]
        [Tooltip("タブの中身の数を出す文字(出さないタブは空のまま)")]
        private TMP_Text _countLabel;

        [Header("下線のアニメーション")]
        [SerializeField, Min(0f)]
        private float _underlineShowDuration = 0.2f;

        [SerializeField, Min(0f)]
        private float _underlineHideDuration = 0.12f;

        private Button _button;
        private bool? _selected;

        /// <summary>押されたときに知らせる。</summary>
        public event Action<TabButton> Clicked;

        /// <summary>タブのボタン。</summary>
        public Button Button
        {
            get
            {
                if (_button == null)
                    _button = GetComponent<Button>();
                return _button;
            }
        }

        private void OnEnable() => Button.onClick.AddListener(NotifyClicked);

        private void OnDisable()
        {
            Button.onClick.RemoveListener(NotifyClicked);
            if (_underline == null)
                return;
            _underline.DOKill();
            ApplyUnderline(_selected == true);
        }

        /// <summary>選んでいるかを切り替える。初めての呼び出しと非表示中はアニメーションせずに切り替える。</summary>
        public void SetSelected(bool selected)
        {
            bool animate = _selected.HasValue && isActiveAndEnabled;
            if (_selected == selected)
                return;
            _selected = selected;

            if (_background != null)
                _background.color = selected ? UIVisualTheme.SelectedTab : UIVisualTheme.Tab;
            foreach (var ink in _inks)
                if (ink != null)
                    ink.color = selected ? UIVisualTheme.Ink : UIVisualTheme.Muted;
            AnimateUnderline(selected, animate);
        }

        /// <summary>タブの中身の数を出す。数の文字が無いタブでは何もしない。</summary>
        public void SetCount(int count)
        {
            if (_countLabel != null)
                _countLabel.SetText("{0}", count);
        }

        private void NotifyClicked() => Clicked?.Invoke(this);

        private void AnimateUnderline(bool visible, bool animate)
        {
            if (_underline == null)
                return;
            _underline.DOKill();
            float duration = visible ? _underlineShowDuration : _underlineHideDuration;
            if (!animate || duration <= 0f)
            {
                ApplyUnderline(visible);
                return;
            }
            if (visible)
            {
                ApplyUnderline(true);
                _underline.localScale = new Vector3(0f, 1f, 1f);
                _underline.DOScaleX(1f, duration).SetEase(Ease.InOutSine).SetUpdate(true);
                return;
            }
            _underline
                .DOScaleX(0f, duration)
                .SetEase(Ease.InCubic)
                .SetUpdate(true)
                .OnComplete(() => ApplyUnderline(_selected == true));
        }

        private void ApplyUnderline(bool visible)
        {
            _underline.localScale = visible ? Vector3.one : new Vector3(0f, 1f, 1f);
            _underline.gameObject.SetActive(visible);
        }
    }
}
