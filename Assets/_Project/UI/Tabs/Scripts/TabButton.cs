using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 絞り込みタブのボタン1つ。選んでいる間は背景を少し明るくして下線を出し、選んでいないタブの文字を控えめにする。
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

        [Header("下線のアニメーション")]
        [SerializeField, Min(0f)]
        private float _underlineShowDuration = 0.2f;

        [SerializeField, Min(0f)]
        private float _underlineHideDuration = 0.12f;

        private Button _button;
        private HoverScaleOnPointer _hoverScale;
        private bool _hoverResolved;
        private bool _lockHoverWhenSelected;
        private bool? _selected;

        /// <summary>選んでいるか。</summary>
        public bool IsSelected => _selected == true;

        /// <summary>押されたとき、押されたタブを知らせる。</summary>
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

        /// <summary>同じ列のタブで、選んでいるタブの揺れを分け合う組を決める。決めたタブは、選んでいる間は拡大したままにする。</summary>
        public void SetSelectionGroup(string group, bool allowSelectedBounce)
        {
            if (!TryGetHoverScale(out var hoverScale))
                return;
            _lockHoverWhenSelected = true;
            hoverScale.SetGroup(group);
            hoverScale.SetBounceAllowed(allowSelectedBounce);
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

            if (!_lockHoverWhenSelected || !TryGetHoverScale(out var hoverScale))
                return;
            if (selected)
                hoverScale.AcquireLock();
            else if (hoverScale.IsLocked())
                hoverScale.ReleaseLock();
        }

        private void NotifyClicked() => Clicked?.Invoke(this);

        private bool TryGetHoverScale(out HoverScaleOnPointer hoverScale)
        {
            if (!_hoverResolved)
            {
                TryGetComponent(out _hoverScale);
                _hoverResolved = true;
            }
            hoverScale = _hoverScale;
            return hoverScale != null;
        }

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
