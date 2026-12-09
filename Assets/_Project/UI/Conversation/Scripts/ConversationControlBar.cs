using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>会話操作バーの登場、無操作時の減光、ツールチップを管理する。</summary>
    public sealed class ConversationControlBar : MonoBehaviour
    {
        [SerializeField]
        private CanvasGroup _group;

        private RectTransform _rect;
        private Vector2 _basePosition;
        private float _enabledAt;
        private float _lastInteractionAt;
        private ConversationControlButton[] _controls;
        private bool _idleDimmed;

        private void Awake() => CacheView();

        private void OnEnable()
        {
            CacheView();
            _enabledAt = Time.unscaledTime;
            _lastInteractionAt = _enabledAt;
            SetIdleDimmed(false);
            if (_group != null)
                _group.alpha = 0f;
            if (_rect != null)
                _rect.anchoredPosition = _basePosition + Vector2.down * 10f;
        }

        private void Update()
        {
            float intro = Mathf.Clamp01((Time.unscaledTime - _enabledAt) / 0.2f);
            float idle = Time.unscaledTime - _lastInteractionAt;
            SetIdleDimmed(idle >= 3.5f);
            if (_group != null)
                _group.alpha = Mathf.SmoothStep(0f, 1f, intro);
            if (_rect != null)
                _rect.anchoredPosition = Vector2.Lerp(
                    _basePosition + Vector2.down * 10f,
                    _basePosition,
                    Mathf.SmoothStep(0f, 1f, intro)
                );
        }

        public void NotifyInteraction()
        {
            _lastInteractionAt = Time.unscaledTime;
            SetIdleDimmed(false);
        }

        private void CacheView()
        {
            _rect = transform as RectTransform;
            if (_rect != null)
                _basePosition = _rect.anchoredPosition;
            _controls = GetComponentsInChildren<ConversationControlButton>(true);
        }

        private void SetIdleDimmed(bool dimmed)
        {
            if (_idleDimmed == dimmed && _controls != null)
                return;
            _idleDimmed = dimmed;
            _controls ??= GetComponentsInChildren<ConversationControlButton>(true);
            foreach (var control in _controls)
                if (control != null)
                    control.SetIdleDimmed(dimmed);
        }
    }
}
