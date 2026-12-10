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
        private string _current;

        private void Awake()
        {
            _group = ResidentUIVisibility.GetOrAddGroup(gameObject);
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
        }
    }
}
