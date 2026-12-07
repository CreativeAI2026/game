using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 汎用パネル基底。Close() で非表示にする(開くのは UIManager が SetActive で行う)。
    /// 戻るボタン (_closeButton) があれば Awake で自動的に Close に配線する。
    /// </summary>
    public class UIPanel : MonoBehaviour
    {
        [SerializeField]
        private Button _closeButton;

        protected virtual void Awake()
        {
            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(Close);
            }
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }
    }
}
