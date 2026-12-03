using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CreativeAI.Session
{
    /// <summary>
    /// ゲームオーバー画面の「続ける / 終わる」。左右キー・十字キー・スティックで選び、決定キー・決定ボタンで押す。
    /// 続ける は直近のセーブから再開する(セーブが無いときだけ、はじめから始める。セーブはあるのに読めないときは、消してしまわないよう何もせず押せるままにする)。終わる はタイトルへ戻る。
    /// 選んでいる項目は色と大きさ、下の▲で分かるようにする。画面は暗転が明けてから、ゆっくり見えてくる(入力の待ちも暗転が明けてから数える)。
    /// </summary>
    public sealed class GameOverPanel : MonoBehaviour
    {
        [SerializeField]
        private Button _continueButton;

        [SerializeField]
        private Button _quitButton;

        [SerializeField]
        [Tooltip("選んでいる項目の下に出す目印(▲)。選んだ項目の真下へ横に動かす")]
        private RectTransform _marker;

        [SerializeField]
        private string _nextSceneName = SceneNames.FieldArea01;

        [Header("選択の見た目")]
        [SerializeField]
        private Color _selectedColor = Color.white;

        [SerializeField]
        private Color _normalColor = new Color(0.7f, 0.7f, 0.7f, 0.85f);

        [SerializeField, Min(1f)]
        private float _selectedScale = 1.15f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("スティックを倒したとみなす深さ")]
        private float _stickThreshold = 0.6f;

        [SerializeField, Min(0f)]
        [Tooltip(
            "画面が出てから入力を受け付けるまでの秒数(倒れる直前に押していたボタンで決めてしまわないため)"
        )]
        private float _inputDelaySeconds = 0.5f;

        [SerializeField, Min(0f)]
        [Tooltip("画面が出てから、文字とボタンが見えるようになるまでの秒数(0 なら最初から見せる)")]
        private float _fadeInSeconds = 1f;

        // 左から順。TitleMenuSelection.Move に渡すため、どれも選べる項目として並べる。
        private Button[] _items;
        private bool[] _available;
        private Canvas _canvas;
        private CanvasGroup _group;
        private float _shownAt;
        private int _selected;
        private float _acceptInputAt;
        private bool _started;
        private bool _stickWasLeft;
        private bool _stickWasRight;

        private void Awake()
        {
            if (_continueButton == null || _quitButton == null)
            {
                Debug.LogError("[GameOverPanel] ボタンが割り当てられていません。");
                return;
            }
            _continueButton.onClick.AddListener(OnContinue);
            _quitButton.onClick.AddListener(OnQuit);

            _items = new[] { _continueButton, _quitButton };
            _available = new[] { true, true };
            _canvas = _continueButton.GetComponentInParent<Canvas>();
            RestartTimers();
            if (!TryGetComponent(out _group))
                _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = FadeAlpha(0f, _fadeInSeconds);
            Refresh();
        }

        private void OnDestroy()
        {
            if (_continueButton != null)
                _continueButton.onClick.RemoveListener(OnContinue);
            if (_quitButton != null)
                _quitButton.onClick.RemoveListener(OnQuit);
        }

        private void Update()
        {
            if (_items == null)
                return;
            // 暗転が明けるまでは画面を見せず、明けた瞬間から数え始める(暗転と二重にぼやけないように)。選んだあとの暗転では、画面を消さない。
            if (!_started && SceneLoader.Instance != null && SceneLoader.Instance.IsLoading)
            {
                RestartTimers();
                _group.alpha = FadeAlpha(0f, _fadeInSeconds);
                return;
            }
            _group.alpha = FadeAlpha(Time.unscaledTime - _shownAt, _fadeInSeconds);

            if (_started || Time.unscaledTime < _acceptInputAt)
                return;

            int step = ReadMoveStep();
            if (step != 0)
                Select(TitleMenuSelection.Move(_available, _selected, step));

            SelectByMouse();

            if (TitlePanel.WasSubmitPressed())
                _items[_selected].onClick.Invoke();
        }

        /// <summary>画面が出てから <paramref name="elapsed"/> 秒たったときの見え方(0..1)。<paramref name="duration"/> が 0 以下なら最初から 1。</summary>
        internal static float FadeAlpha(float elapsed, float duration) =>
            duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);

        // 画面が出た時刻と、入力を受け付け始める時刻を今から数え直す。
        private void RestartTimers()
        {
            _shownAt = Time.unscaledTime;
            _acceptInputAt = _shownAt + _inputDelaySeconds;
        }

        private void Select(int index)
        {
            if (index < 0 || index == _selected)
                return;
            _selected = index;
            Refresh();
        }

        /// <summary>マウスを動かしたときだけ、乗っている項目へ選択を移す(動かさない間はキーの選択を邪魔しない)。</summary>
        private void SelectByMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null || mouse.delta.ReadValue() == Vector2.zero)
                return;

            var camera = _canvas != null ? _canvas.worldCamera : null;
            for (int i = 0; i < _items.Length; i++)
            {
                var rect = (RectTransform)_items[i].transform;
                if (
                    RectTransformUtility.RectangleContainsScreenPoint(
                        rect,
                        mouse.position.ReadValue(),
                        camera
                    )
                )
                {
                    Select(i);
                    return;
                }
            }
        }

        /// <summary>この瞬間に押された左右の入力。右が +1、左が -1、無ければ 0。</summary>
        private int ReadMoveStep()
        {
            int step = 0;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
                    step += 1;
                if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
                    step -= 1;
            }

            var gamepad = Gamepad.current;
            if (gamepad != null)
            {
                if (gamepad.dpad.right.wasPressedThisFrame)
                    step += 1;
                if (gamepad.dpad.left.wasPressedThisFrame)
                    step -= 1;

                // スティックは倒した瞬間だけ1回動かす(倒しっぱなしで走らせない)。
                float x = gamepad.leftStick.x.ReadValue();
                bool right = x >= _stickThreshold;
                bool left = x <= -_stickThreshold;
                if (right && !_stickWasRight)
                    step += 1;
                if (left && !_stickWasLeft)
                    step -= 1;
                _stickWasRight = right;
                _stickWasLeft = left;
            }
            return Mathf.Clamp(step, -1, 1);
        }

        /// <summary>選択中は色と大きさを変え、▲をその項目の真下へ動かす。</summary>
        private void Refresh()
        {
            for (int i = 0; i < _items.Length; i++)
            {
                bool selected = i == _selected;
                _items[i].targetGraphic.color = selected ? _selectedColor : _normalColor;
                _items[i].transform.localScale = Vector3.one * (selected ? _selectedScale : 1f);
            }

            if (_marker != null)
            {
                var position = _marker.position;
                position.x = _items[_selected].transform.position.x;
                _marker.position = position;
            }
        }

        /// <summary>「続ける」: セーブから再開する。セーブが無いときだけ、はじめからやり直す。</summary>
        private void OnContinue()
        {
            bool hasSave = LoadService.HasSave();
            bool started = hasSave
                ? GameStarter.ContinueGame(_nextSceneName)
                : GameStarter.StartNewGame(_nextSceneName);
            if (started)
                Lock();
            else if (hasSave)
                Debug.LogWarning(
                    "[GameOverPanel] セーブを読み込めませんでした。はじめからにはせず、そのままにします。"
                );
        }

        /// <summary>「終わる」: タイトルへ戻る。戻れなかったときは押せるままにする。</summary>
        private void OnQuit()
        {
            if (GameStarter.ReturnToTitle())
                Lock();
        }

        /// <summary>読み込みが始まったら、どちらも押せなくする。</summary>
        private void Lock()
        {
            _started = true;
            foreach (var item in _items)
                item.interactable = false;
        }
    }
}
