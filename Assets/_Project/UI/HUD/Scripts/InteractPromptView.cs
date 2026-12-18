using CreativeAI.Gameplay;
using TMPro;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// 「[E] 扉を開ける」のような操作プロンプト(常駐)。プレイヤーが動けない間は購読を切らないよう CanvasGroup で隠す。
    /// </summary>
    public sealed class InteractPromptView : MonoBehaviour
    {
        [SerializeField]
        private TextMeshProUGUI _label;

        private CanvasGroup _group;
        private GameModeManager _gameMode;
        private Color _normalColor;

        private void Awake()
        {
            _group = ResidentUIVisibility.GetOrAddGroup(gameObject);
            if (_label != null)
                _normalColor = _label.color;
        }

        private void OnEnable()
        {
            InteractPromptService.Changed += Apply;
            _gameMode = SessionState.Current?.GameMode;
            if (_gameMode != null)
                _gameMode.Changed += OnModeChanged;
            Apply();
        }

        private void OnDisable()
        {
            InteractPromptService.Changed -= Apply;
            if (_gameMode != null)
                _gameMode.Changed -= OnModeChanged;
        }

        private void OnModeChanged() => Apply();

        private void Apply()
        {
            string label = InteractPromptService.Label;
            bool blocked = string.IsNullOrEmpty(label) || !GameModeManager.PlayerCanAct;

            if (_group != null)
                _group.SetShown(!blocked);
            if (!blocked && _label != null && _label.text != label)
                _label.text = label;
            if (!blocked && _label != null)
                _label.color = InteractPromptService.Highlighted
                    ? UIVisualTheme.Guide
                    : _normalColor;
        }
    }
}
