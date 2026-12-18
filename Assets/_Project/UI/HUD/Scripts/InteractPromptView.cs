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

        // 話を先へ進める操作の文字色(金色)。ミニマップのピン・方向矢印の黄色と揃える。
        private static readonly Color HighlightColor = new(1f, 0.8f, 0.15f, 1f);

        private CanvasGroup _group;
        private GameModeManager _gameMode;
        private string _current;
        private Color _normalColor;

        private void Awake()
        {
            _group = ResidentUIVisibility.GetOrAddGroup(gameObject);
            if (_label != null)
                _normalColor = _label.color;
        }

        private void OnEnable()
        {
            _current = InteractPromptService.Label;
            InteractPromptService.LabelChanged += OnLabelChanged;
            _gameMode = SessionState.Current?.GameMode;
            if (_gameMode != null)
                _gameMode.Changed += OnModeChanged;
            Apply();
        }

        private void OnDisable()
        {
            InteractPromptService.LabelChanged -= OnLabelChanged;
            if (_gameMode != null)
                _gameMode.Changed -= OnModeChanged;
        }

        private void OnLabelChanged(string label)
        {
            _current = label;
            Apply();
        }

        private void OnModeChanged() => Apply();

        private void Apply()
        {
            bool blocked = string.IsNullOrEmpty(_current) || !GameModeManager.PlayerCanAct;

            if (_group != null)
                _group.SetShown(!blocked);
            if (!blocked && _label != null && _label.text != _current)
                _label.text = _current;
            if (!blocked && _label != null)
                _label.color = InteractPromptService.Highlighted ? HighlightColor : _normalColor;
        }
    }
}
