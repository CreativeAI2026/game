using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>会話ウィンドウ、操作ガイド、AUTO表示、送りインジケーターを担当する。</summary>
    public sealed class ConversationChrome : MonoBehaviour
    {
        [Header("ルート表示")]
        [SerializeField]
        private CanvasGroup _root; // ウィンドウ全体の表示/非表示。非会話時は alpha=0

        [SerializeField]
        private RectTransform _window;

        [SerializeField]
        private GameObject _controls; // AUTO・SKIP・SPEED・LOG のボタン置き場。window.hide の間は隠す

        [Header("送りインジケーター")]
        [SerializeField]
        private GameObject _nextIndicator; // 送り待ちに小さくバウンドするインジケーター

        [SerializeField]
        private float _bounceHeight = 8f; // 基準位置から上へ動く距離(px)

        [SerializeField]
        private float _bounceDuration = 0.6f; // 上昇して基準位置へ戻るまでの時間(秒)

        [Header("ウィンドウの出入り")]
        [SerializeField]
        private float _enterDuration = 0.2f;

        [SerializeField]
        private float _enterOffsetY = -24f;

        [Header("オートモード")]
        [SerializeField]
        private TMP_Text _autoIndicator;

        [SerializeField]
        private string _autoLabel = "AUTO";

        [SerializeField]
        private Image _autoProgress;

        private Coroutine _bounceCoroutine;
        private Vector2 _indicatorBasePosition;
        private bool _hasIndicatorBasePosition;
        private Vector2 _windowBasePosition;
        private bool _hasWindowBasePosition;
        private float _autoWaveStartTime;

        // AUTO の文字の元の頂点。毎フレームここからずらして書き込み、文字のメッシュを作り直さない
        private TMP_MeshInfo[] _autoBaseMeshInfo;

        // 前のフレームに書き込んだ頂点の1つ。TMP が作り直すと値が変わるので、元の頂点を取り直す合図にする
        private int _autoProbeMaterial = -1;
        private int _autoProbeVertex;
        private Vector3 _autoProbeValue;
        private Coroutine _lineTextAnimation;
        private RectTransform _nameRect;
        private RectTransform _bodyRect;
        private CanvasGroup _nameGroup;
        private CanvasGroup _bodyGroup;
        private Vector2 _nameBasePosition;
        private Vector2 _bodyBasePosition;

        /// <summary>ウィンドウ全体の表示を切り替える CanvasGroup。背景などの演出はこの下に作る。</summary>
        public CanvasGroup Root => _root;

        private RectTransform AutoProgressRect =>
            _autoProgress != null ? _autoProgress.rectTransform : null;

        internal void Tick(bool autoMode, bool progressVisible, float progress)
        {
            if (_autoProgress != null)
            {
                SetAutoProgress(progress);
                _autoProgress.gameObject.SetActive(autoMode && progressVisible);
            }
            if (_autoIndicator == null || !autoMode)
                return;
            // color を変えると TMP が文字を作り直すので、明滅は CanvasRenderer の透明度で付ける
            _autoIndicator.canvasRenderer.SetAlpha(
                0.72f + Mathf.Sin(Time.unscaledTime * 3.5f) * 0.18f
            );
            AnimateAutoText();
        }

        internal void SetAutoMode(bool enabled)
        {
            if (_autoIndicator == null)
                return;
            if (enabled && !_autoIndicator.gameObject.activeSelf)
                _autoWaveStartTime = Time.unscaledTime;
            _autoIndicator.text = _autoLabel;
            if (enabled)
            {
                Color color = _autoIndicator.color;
                color.a = 1f;
                _autoIndicator.color = color;
            }
            _autoIndicator.gameObject.SetActive(enabled);
        }

        internal void SetWindowHidden(bool hidden)
        {
            if (_window != null)
                _window.gameObject.SetActive(!hidden);
            if (_controls != null)
                _controls.SetActive(!hidden);
        }

        /// <summary>名前と本文の出入りを動かす対象を受け取り、元の位置を覚える。</summary>
        internal void BindLineText(TMP_Text name, TMP_Text body)
        {
            if (name == null || body == null)
                return;
            _nameRect = name.rectTransform;
            _bodyRect = body.rectTransform;
            _nameGroup = ResidentUIVisibility.GetOrAddGroup(name.gameObject);
            _bodyGroup = ResidentUIVisibility.GetOrAddGroup(body.gameObject);
            _nameBasePosition = _nameRect.anchoredPosition;
            _bodyBasePosition = _bodyRect.anchoredPosition;
        }

        internal void PrepareLineText()
        {
            if (_lineTextAnimation != null)
            {
                StopCoroutine(_lineTextAnimation);
                _lineTextAnimation = null;
            }
            if (_nameGroup == null)
                return;
            _nameGroup.alpha = 0f;
            _bodyGroup.alpha = 0f;
            _nameRect.anchoredPosition = _nameBasePosition + Vector2.down * 12f;
            _bodyRect.anchoredPosition = _bodyBasePosition;
        }

        internal void PlayLineTextEntrance(bool showName)
        {
            if (_nameGroup == null)
                return;
            _nameRect.gameObject.SetActive(showName);
            if (!Application.isPlaying)
            {
                _nameGroup.alpha = showName ? 1f : 0f;
                _bodyGroup.alpha = 1f;
                _nameRect.anchoredPosition = _nameBasePosition;
                _bodyRect.anchoredPosition = _bodyBasePosition;
                return;
            }
            _lineTextAnimation = StartCoroutine(AnimateLineText(showName));
        }

        internal void StartBounce()
        {
            StopBounce();
            if (_nextIndicator == null || _nextIndicator.transform is not RectTransform rect)
                return;
            _indicatorBasePosition = rect.anchoredPosition;
            _hasIndicatorBasePosition = true;
            _nextIndicator.SetActive(true);
            _bounceCoroutine = StartCoroutine(Bounce(rect));
        }

        internal void StopBounce()
        {
            if (_bounceCoroutine != null)
            {
                StopCoroutine(_bounceCoroutine);
                _bounceCoroutine = null;
            }
            if (
                _hasIndicatorBasePosition
                && _nextIndicator != null
                && _nextIndicator.transform is RectTransform rect
            )
                rect.anchoredPosition = _indicatorBasePosition;
            _hasIndicatorBasePosition = false;
            if (_nextIndicator != null)
                _nextIndicator.SetActive(false);
        }

        private void SetAutoProgress(float progress)
        {
            if (AutoProgressRect == null)
                return;

            float amount = Mathf.Clamp01(progress);
            AutoProgressRect.anchorMin = Vector2.zero;
            AutoProgressRect.anchorMax = new Vector2(amount, 1f);
            AutoProgressRect.pivot = new Vector2(0f, 0.5f);
            AutoProgressRect.offsetMin = Vector2.zero;
            AutoProgressRect.offsetMax = Vector2.zero;
        }

        private void AnimateAutoText()
        {
            var textInfo = _autoIndicator.textInfo;
            if (AutoBaseIsStale(textInfo))
            {
                _autoIndicator.ForceMeshUpdate();
                textInfo = _autoIndicator.textInfo;
                _autoBaseMeshInfo = textInfo.CopyMeshInfoVertexData();
            }

            _autoProbeMaterial = -1;
            for (int i = 0; i < textInfo.characterCount; i++)
            {
                var character = textInfo.characterInfo[i];
                if (!character.isVisible)
                    continue;

                const float characterDuration = 0.42f;
                const float characterDelay = 0.11f;
                const float pauseDuration = 1.5f;
                float waveDuration =
                    characterDuration + characterDelay * (textInfo.characterCount - 1);
                float cycle = Mathf.Repeat(
                    Time.unscaledTime - _autoWaveStartTime,
                    waveDuration + pauseDuration
                );
                float characterTime = cycle - i * characterDelay;
                float offsetY =
                    characterTime >= 0f && characterTime <= characterDuration
                        ? Mathf.Sin(characterTime / characterDuration * Mathf.PI) * 5f
                        : 0f;
                int vertexIndex = character.vertexIndex;
                int material = character.materialReferenceIndex;
                var vertices = textInfo.meshInfo[material].vertices;
                var source = _autoBaseMeshInfo[material].vertices;
                var offset = Vector3.up * offsetY;
                for (int v = 0; v < 4; v++)
                    vertices[vertexIndex + v] = source[vertexIndex + v] + offset;

                if (_autoProbeMaterial < 0)
                {
                    _autoProbeMaterial = material;
                    _autoProbeVertex = vertexIndex;
                    _autoProbeValue = vertices[vertexIndex];
                }
            }

            _autoIndicator.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }

        // 元の頂点を取り直す必要があるか(未取得、または TMP が文字を作り直した)
        private bool AutoBaseIsStale(TMP_TextInfo textInfo)
        {
            if (_autoBaseMeshInfo == null || _autoProbeMaterial < 0)
                return true;
            if (_autoProbeMaterial >= textInfo.meshInfo.Length)
                return true;
            var vertices = textInfo.meshInfo[_autoProbeMaterial].vertices;
            return vertices == null
                || _autoProbeVertex + 3 >= vertices.Length
                || vertices[_autoProbeVertex] != _autoProbeValue;
        }

        private void CaptureWindowPosition()
        {
            if (_window == null || _hasWindowBasePosition)
                return;
            _windowBasePosition = _window.anchoredPosition;
            _hasWindowBasePosition = true;
        }

        private void RestoreWindowPosition()
        {
            if (_window != null && _hasWindowBasePosition)
                _window.anchoredPosition = _windowBasePosition;
        }

        private static float FrameDelta() => Mathf.Max(Time.unscaledDeltaTime, 1f / 60f);

        internal IEnumerator Show()
        {
            if (_root == null)
                yield break;
            _root.interactable = false;
            _root.blocksRaycasts = true;
            if (_root.alpha >= 0.999f)
            {
                _root.interactable = true;
                yield break;
            }
            CaptureWindowPosition();
            float duration = Mathf.Max(0.01f, _enterDuration);
            for (float elapsed = 0f; elapsed < duration; elapsed += FrameDelta())
            {
                float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                _root.alpha = t;
                if (_window != null && _hasWindowBasePosition)
                    _window.anchoredPosition =
                        _windowBasePosition + Vector2.up * Mathf.Lerp(_enterOffsetY, 0f, t);
                yield return null;
            }
            _root.alpha = 1f;
            _root.interactable = true;
            RestoreWindowPosition();
        }

        internal IEnumerator Hide(float duration)
        {
            StopBounce();
            if (_root == null)
                yield break;
            float start = _root.alpha;
            duration = Mathf.Max(0.01f, duration);
            _root.interactable = false;
            _root.blocksRaycasts = false;
            for (float elapsed = 0f; elapsed < duration; elapsed += FrameDelta())
            {
                _root.alpha = Mathf.Lerp(start, 0f, elapsed / duration);
                yield return null;
            }
            _root.alpha = 0f;
        }

        internal IEnumerator HideLineText(float duration)
        {
            duration = Mathf.Max(0.01f, duration);
            float nameStart = _nameGroup != null ? _nameGroup.alpha : 0f;
            float bodyStart = _bodyGroup != null ? _bodyGroup.alpha : 0f;
            for (float elapsed = 0f; elapsed < duration; elapsed += FrameDelta())
            {
                float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                if (_bodyGroup != null)
                    _bodyGroup.alpha = Mathf.Lerp(bodyStart, 0f, t);
                if (_nameGroup != null)
                    _nameGroup.alpha = Mathf.Lerp(nameStart, 0f, Mathf.Clamp01(t * 1.2f));
                yield return null;
            }
            if (_bodyGroup != null)
                _bodyGroup.alpha = 0f;
            if (_nameGroup != null)
                _nameGroup.alpha = 0f;
        }

        internal void HideImmediate()
        {
            StopBounce();
            if (_root != null)
            {
                _root.alpha = 0f;
                _root.interactable = false;
                _root.blocksRaycasts = false;
            }
            RestoreWindowPosition();
        }

        private IEnumerator Bounce(RectTransform rect)
        {
            for (float elapsed = 0f; ; elapsed += Time.unscaledDeltaTime)
            {
                float phase = Mathf.Repeat(elapsed / Mathf.Max(0.01f, _bounceDuration), 1f);
                rect.anchoredPosition =
                    _indicatorBasePosition
                    + Vector2.up * CalculateIndicatorBounceOffset(phase, _bounceHeight);
                yield return null;
            }
        }

        // 1 周期(phase 0〜1)で 0 → height → 0 と跳ねる高さ
        internal static float CalculateIndicatorBounceOffset(float phase, float height) =>
            Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI) * height;

        private IEnumerator AnimateLineText(bool showName)
        {
            const float duration = 0.24f;
            const float bodyDelay = 0.06f;
            for (float elapsed = 0f; elapsed < duration + bodyDelay; elapsed += FrameDelta())
            {
                float nameT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                float bodyT = Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.Clamp01((elapsed - bodyDelay) / duration)
                );
                _nameGroup.alpha = showName ? nameT : 0f;
                _bodyGroup.alpha = bodyT;
                _nameRect.anchoredPosition = Vector2.Lerp(
                    _nameBasePosition + Vector2.down * 12f,
                    _nameBasePosition,
                    nameT
                );
                yield return null;
            }
            _nameGroup.alpha = showName ? 1f : 0f;
            _bodyGroup.alpha = 1f;
            _nameRect.anchoredPosition = _nameBasePosition;
            _lineTextAnimation = null;
        }
    }
}
