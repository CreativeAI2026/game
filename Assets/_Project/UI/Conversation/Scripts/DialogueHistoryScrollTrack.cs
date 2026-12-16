using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>履歴パネル右端のスクロール軌道。つまみにホバーすると大きくなり、クリックやドラッグで触れた位置へスクロールを動かす。</summary>
    public sealed class DialogueHistoryScrollTrack
        : MonoBehaviour,
            IPointerDownHandler,
            IPointerUpHandler,
            IPointerMoveHandler,
            IPointerExitHandler,
            IDragHandler
    {
        [SerializeField]
        private ScrollRect _scrollRect;

        [SerializeField]
        private RectTransform _knob;

        [SerializeField]
        private float _hoverScale = 1.8f;

        [SerializeField]
        private float _scaleSpeed = 14f;

        private RectTransform _rect;
        private bool _hovering;
        private bool _dragging;

        private void Awake()
        {
            _rect = (RectTransform)transform;
        }

        private void OnDisable()
        {
            _hovering = false;
            _dragging = false;
            if (_knob != null)
                _knob.localScale = Vector3.one;
        }

        private void Update()
        {
            if (_knob == null)
                return;
            float target = _hovering || _dragging ? _hoverScale : 1f;
            float scale = Mathf.Lerp(
                _knob.localScale.x,
                target,
                1f - Mathf.Exp(-_scaleSpeed * Time.unscaledDeltaTime)
            );
            _knob.localScale = new Vector3(scale, scale, 1f);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _dragging = true;
            MoveTo(eventData);
        }

        public void OnPointerUp(PointerEventData eventData) => _dragging = false;

        public void OnDrag(PointerEventData eventData) => MoveTo(eventData);

        public void OnPointerMove(PointerEventData eventData) =>
            _hovering =
                eventData.pointerCurrentRaycast.gameObject != null
                && _knob != null
                && eventData.pointerCurrentRaycast.gameObject == _knob.gameObject;

        public void OnPointerExit(PointerEventData eventData) => _hovering = false;

        // 軌道の下端を 0、上端を 1 として、触れた高さをスクロール位置にする
        private void MoveTo(PointerEventData eventData)
        {
            if (
                _scrollRect == null
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _rect,
                    eventData.position,
                    eventData.pressEventCamera,
                    out Vector2 local
                )
            )
                return;
            _scrollRect.verticalNormalizedPosition = Mathf.Clamp01(
                Mathf.InverseLerp(_rect.rect.yMin, _rect.rect.yMax, local.y)
            );
        }
    }
}
