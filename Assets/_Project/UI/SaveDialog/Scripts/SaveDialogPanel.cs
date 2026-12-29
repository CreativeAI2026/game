using System.Collections;
using CreativeAI.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>セーブの確認ダイアログ。「はい」を押すと、セーブ中 → 結果の順に見せてから閉じる。</summary>
    public sealed class SaveDialogPanel : UIPanel
    {
        private const string SavingMessage = "セーブ中";
        private const string SavedMessage = "セーブ完了";
        private const string FailedMessage = "セーブできませんでした";
        private const float SpinnerSpeed = 180f; // 度/秒

        [Header("確認")]
        [SerializeField]
        private GameObject _promptRoot;

        [SerializeField]
        private Button _yesButton;

        [SerializeField]
        private Button _noButton;

        [Header("セーブ中と結果")]
        [SerializeField]
        private GameObject _resultRoot;

        [SerializeField]
        private RectTransform _spinner;

        [SerializeField]
        private TMP_Text _resultText;

        [SerializeField]
        [Tooltip("セーブ中を見せる秒数。セーブ自体は一瞬で終わる")]
        private float _savingSeconds = 0.6f;

        [SerializeField]
        [Tooltip("結果を見せてから閉じるまでの秒数")]
        private float _resultSeconds = 1.2f;

        protected override void Awake()
        {
            base.Awake();
            _yesButton.onClick.AddListener(OnYes);
            _noButton.onClick.AddListener(Close);
        }

        private void OnEnable()
        {
            // 前回の結果表示のまま開かないよう、確認に戻す
            ShowResultView(false);
            SelectYesButton();
        }

        private void Update()
        {
            if (_spinner.gameObject.activeInHierarchy)
                _spinner.Rotate(0f, 0f, -SpinnerSpeed * Time.unscaledDeltaTime);
            if (
                _yesButton.gameObject.activeInHierarchy
                && EventSystem.current != null
                && EventSystem.current.currentSelectedGameObject == null
            )
                SelectYesButton();
        }

        private void SelectYesButton()
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_yesButton.gameObject);
        }

        // 途中で閉じられてもセーブが抜けないよう、見せる前に済ませる
        private void OnYes() => StartCoroutine(ShowProgress(SaveService.Save()));

        private IEnumerator ShowProgress(bool saved)
        {
            ShowResultView(true);
            _spinner.gameObject.SetActive(true);
            _resultText.text = SavingMessage;
            yield return new WaitForSecondsRealtime(_savingSeconds);

            _spinner.gameObject.SetActive(false);
            _resultText.text = saved ? SavedMessage : FailedMessage;
            if (saved)
                GameSounds.Play(s => s.Save, this);
            yield return new WaitForSecondsRealtime(_resultSeconds);
            Close();
        }

        private void ShowResultView(bool showsResult)
        {
            _promptRoot.SetActive(!showsResult);
            _resultRoot.SetActive(showsResult);
        }
    }
}
