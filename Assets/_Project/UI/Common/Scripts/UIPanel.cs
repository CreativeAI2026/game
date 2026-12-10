using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 汎用パネル基底。開くのは UIManager が SetActive で行う。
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
