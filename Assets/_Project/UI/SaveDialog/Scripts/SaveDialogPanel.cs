using System.Collections;
using CreativeAI.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>セーブの確認ダイアログ。「はい」を押すと結果を一瞬見せてから閉じる。</summary>
    public sealed class SaveDialogPanel : UIPanel
    {
        private const string SavedMessage = "セーブしました";
        private const string FailedMessage = "セーブできませんでした";

        [SerializeField]
        private Button _yesButton;

        [SerializeField]
        private Button _noButton;

        [SerializeField]
        private TMP_Text _messageText;

        [SerializeField]
        [Tooltip("結果を見せてから閉じるまでの秒数")]
        private float _resultSeconds = 1.2f;

        private string _promptText;

        protected override void Awake()
        {
            base.Awake();
            if (_messageText != null)
                _promptText = _messageText.text;
            if (_yesButton != null)
                _yesButton.onClick.AddListener(OnYes);
            if (_noButton != null)
                _noButton.onClick.AddListener(OnNo);
        }

        private void OnEnable()
        {
            // 前回の結果表示のまま開かないよう、確認の文言とボタンに戻す
            if (_messageText != null && _promptText != null)
                _messageText.text = _promptText;
            SetButtonsActive(true);
            if (_yesButton != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(_yesButton.gameObject);
            }
        }

        private void Update()
        {
            if (
                EventSystem.current != null
                && EventSystem.current.currentSelectedGameObject == null
                && _yesButton != null
                && _yesButton.gameObject.activeInHierarchy
            )
            {
                EventSystem.current.SetSelectedGameObject(_yesButton.gameObject);
            }
        }

        private void OnDestroy()
        {
            if (_yesButton != null)
                _yesButton.onClick.RemoveListener(OnYes);
            if (_noButton != null)
                _noButton.onClick.RemoveListener(OnNo);
        }

        private void OnYes()
        {
            bool saved = SaveService.Save();
            if (saved)
                GameSounds.Play(s => s.Save, this);

            if (_messageText == null)
            {
                Close();
                return;
            }
            _messageText.text = saved ? SavedMessage : FailedMessage;
            SetButtonsActive(false);
            StartCoroutine(CloseAfterResult());
        }

        private void OnNo()
        {
            Close();
        }

        private IEnumerator CloseAfterResult()
        {
            yield return new WaitForSecondsRealtime(_resultSeconds);
            Close();
        }

        private void SetButtonsActive(bool active)
        {
            if (_yesButton != null)
                _yesButton.gameObject.SetActive(active);
            if (_noButton != null)
                _noButton.gameObject.SetActive(active);
        }
    }
}
