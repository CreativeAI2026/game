using DG.Tweening;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// 表示されるたびに、画面の外から元の位置へ滑り込ませる。
    /// </summary>
    public sealed class SlideInPanel : MonoBehaviour
    {
        /// <summary>どちら側の外から滑り込むか。</summary>
        public enum SlideDirection
        {
            Left,
            Right,
            Up,
            Down,
        }

        [SerializeField]
        private SlideDirection _direction = SlideDirection.Left;

        private const float Duration = 0.35f;
        private const Ease SlideEase = Ease.OutCubic;

        private RectTransform _rect;
        private Vector2 _shownPos;
        private Vector2 _hiddenPos;
        private bool _initialized = false;

        private void Awake()
        {
            TryGetComponent(out _rect);
        }

        private void Start()
        {
            if (_rect == null)
                return;

            _shownPos = _rect.anchoredPosition;
            _hiddenPos = GetHiddenPos();
            _rect.anchoredPosition = _hiddenPos;
            _initialized = true;

            PlayShowAnimation();
        }

        private void OnEnable()
        {
            if (!_initialized)
                return;

            PlayShowAnimation();
        }

        private void OnDisable()
        {
            if (_rect != null)
                _rect.DOKill();
        }

        private void PlayShowAnimation()
        {
            if (_rect == null)
                return;

            _rect.DOKill();
            _rect.anchoredPosition = _hiddenPos;
            DOTween
                .To(
                    () => _rect.anchoredPosition,
                    v => _rect.anchoredPosition = v,
                    _shownPos,
                    Duration
                )
                .SetEase(SlideEase)
                .SetUpdate(true)
                .SetTarget(_rect); // ターゲットが無いと _rect.DOKill() で止まらない
        }

        private Vector2 GetHiddenPos() =>
            _direction switch
            {
                SlideDirection.Left => new Vector2(_shownPos.x - _rect.rect.width, _shownPos.y),
                SlideDirection.Right => new Vector2(_shownPos.x + _rect.rect.width, _shownPos.y),
                SlideDirection.Up => new Vector2(_shownPos.x, _shownPos.y + _rect.rect.height),
                SlideDirection.Down => new Vector2(_shownPos.x, _shownPos.y - _rect.rect.height),
                _ => _shownPos,
            };
    }
}
