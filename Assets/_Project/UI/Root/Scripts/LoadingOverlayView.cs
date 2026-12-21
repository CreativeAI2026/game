using System.Collections;
using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>シーン遷移中の暗転と読み込みの進み具合を表示する。</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class LoadingOverlayView : MonoBehaviour, ILoadingOverlay
    {
        [SerializeField]
        private CanvasGroup _canvasGroup;

        [SerializeField]
        private Slider _progressBar;

        private void Reset()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
        }

        private void Awake()
        {
            if (_canvasGroup == null)
                _canvasGroup = GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;
            if (_progressBar != null)
                _progressBar.value = 0f;
        }

        public IEnumerator ShowCoroutine(float duration)
        {
            _canvasGroup.blocksRaycasts = true;
            if (_progressBar != null)
                _progressBar.value = 0f;
            yield return FadeRoutine(_canvasGroup.alpha, 1f, duration);
        }

        public IEnumerator HideCoroutine(float duration)
        {
            yield return FadeRoutine(_canvasGroup.alpha, 0f, duration);
            _canvasGroup.blocksRaycasts = false;
        }

        public void SetProgress(float progress01)
        {
            if (_progressBar != null)
                _progressBar.value = Mathf.Clamp01(progress01);
        }

        private IEnumerator FadeRoutine(float from, float to, float duration)
        {
            if (duration <= 0f)
            {
                _canvasGroup.alpha = to;
                yield break;
            }
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                _canvasGroup.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            _canvasGroup.alpha = to;
        }
    }
}
