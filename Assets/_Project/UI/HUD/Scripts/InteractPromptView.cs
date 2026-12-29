using CreativeAI.Gameplay;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// キーの印と「扉を開ける」のような文を並べた操作プロンプト(常駐)。プレイヤーが動けない間は購読を切らないよう CanvasGroup で隠す。
    /// </summary>
    public sealed class InteractPromptView : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("キーの印と文を載せた板。出るときに少し浮き上がる")]
        private CanvasGroup _plate;

        [SerializeField]
        private Image _keyCap;

        [SerializeField]
        private TMP_Text _keyLabel;

        [SerializeField]
        private TMP_Text _label;

        private const float AppearDuration = 0.18f;
        private const float RiseDistance = 16f;

        private CanvasGroup _group;
        private GameModeManager _gameMode;
        private RectTransform _plateRect;
        private Vector2 _platePosition;
        private Color _normalLabelColor;
        private Color _normalKeyCapColor;

        private void Awake()
        {
            _group = ResidentUIVisibility.GetOrAddGroup(gameObject);
            _group.SetShown(false);
            _plateRect = (RectTransform)_plate.transform;
            _platePosition = _plateRect.anchoredPosition;
            _normalLabelColor = _label.color;
            _normalKeyCapColor = _keyCap.color;
        }

        private void OnEnable()
        {
            InteractPromptService.Changed += Apply;
            _gameMode = SessionState.Current?.GameMode;
            if (_gameMode != null)
                _gameMode.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            InteractPromptService.Changed -= Apply;
            if (_gameMode != null)
                _gameMode.Changed -= Apply;
            _plate.DOKill();
        }

        private void Apply()
        {
            string label = InteractPromptService.Label;
            bool shown = !string.IsNullOrEmpty(label) && GameModeManager.PlayerCanAct;
            bool appears = shown && !_group.IsShown();

            _group.SetShown(shown);
            if (!shown)
                return;

            string key = InteractPromptService.Key;
            bool highlighted = InteractPromptService.Highlighted;
            _label.text = label;
            _label.color = highlighted ? UIVisualTheme.Guide : _normalLabelColor;
            _keyCap.gameObject.SetActive(!string.IsNullOrEmpty(key));
            _keyLabel.text = key;
            _keyCap.color = highlighted ? UIVisualTheme.Guide : _normalKeyCapColor;
            if (appears)
                PlayAppear();
        }

        private void PlayAppear()
        {
            _plate.DOKill();
            SetAppearance(0f);
            DOVirtual
                .Float(0f, 1f, AppearDuration, SetAppearance)
                .SetEase(Ease.OutCubic)
                .SetTarget(_plate);
        }

        private void SetAppearance(float progress)
        {
            _plate.alpha = progress;
            _plateRect.anchoredPosition =
                _platePosition + Vector2.down * (RiseDistance * (1f - progress));
        }
    }
}
