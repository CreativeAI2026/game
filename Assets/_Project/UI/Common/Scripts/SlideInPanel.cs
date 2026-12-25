using DG.Tweening;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// 表示されるたびに、画面の外から元の位置へ滑り込ませる。
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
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
        private bool _sliding;

        private void Awake() => _rect = (RectTransform)transform;

        // 元の位置は画面サイズで変わるので、開くたびにレイアウトが決まるのを待って(描画の直前)読み直す
        private void OnEnable() => Canvas.willRenderCanvases += PlayShowAnimation;

        private void OnDisable()
        {
            Canvas.willRenderCanvases -= PlayShowAnimation;
            _rect.DOKill();
            // 滑り込みの途中で閉じても、次に開くときに途中の位置を元の位置と取り違えない
            if (_sliding)
                _rect.anchoredPosition = _shownPos;
            _sliding = false;
        }

        private void PlayShowAnimation()
        {
            Canvas.willRenderCanvases -= PlayShowAnimation;
            _shownPos = _rect.anchoredPosition;
            _rect.anchoredPosition = GetHiddenPos();
            _sliding = true;
            DOTween
                .To(
                    () => _rect.anchoredPosition,
                    v => _rect.anchoredPosition = v,
                    _shownPos,
                    Duration
                )
                .SetEase(SlideEase)
                .SetUpdate(true)
                .SetTarget(_rect) // ターゲットが無いと _rect.DOKill() で止まらない
                .OnComplete(() => _sliding = false);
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
