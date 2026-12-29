using System;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 絞り込みタブのボタン1つ。選択中は背景を明るくする。
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class TabButton : MonoBehaviour
    {
        [SerializeField]
        private Image _background;

        [SerializeField]
        [Tooltip("選んでいるかで色を変える文字とアイコン")]
        private Graphic[] _inks = Array.Empty<Graphic>();

        private Button _button;

        /// <summary>押されたときに知らせる。</summary>
        public event Action<TabButton> Clicked;

        /// <summary>タブのボタン。</summary>
        public Button Button
        {
            get
            {
                if (_button == null)
                    _button = GetComponent<Button>();
                return _button;
            }
        }

        private void OnEnable() => Button.onClick.AddListener(NotifyClicked);

        private void OnDisable() => Button.onClick.RemoveListener(NotifyClicked);

        /// <summary>選んでいるかで見た目を切り替える。</summary>
        public void SetSelected(bool selected)
        {
            if (_background != null)
                _background.color = selected ? UIVisualTheme.SelectedTab : UIVisualTheme.Tab;
            foreach (var ink in _inks)
                if (ink != null)
                    ink.color = selected ? UIVisualTheme.Ink : UIVisualTheme.Muted;
        }

        private void NotifyClicked() => Clicked?.Invoke(this);
    }
}
