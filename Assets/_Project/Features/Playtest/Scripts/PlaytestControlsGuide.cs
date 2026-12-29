using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.InputSystem;

namespace CreativeAI.Playtest
{
    /// <summary>
    /// ボス体験用・焦り度検証用ビルドの操作説明。準備エリアでは開いた状態で始まり、戦闘が始まると閉じて「H 操作説明」の小さな案内だけにする。
    /// どちらの間も、キー(H / 十字キー下)で開閉できる。
    /// 所持品などの画面を開いている間は、重ならないよう隠す。
    /// 焦り度の検証でも出す。操作が分からずに迷った動きは、焦りの動きと見分けられないため。
    /// </summary>
    public sealed class PlaytestControlsGuide : MonoBehaviour
    {
        [SerializeField]
        private Key _toggleKey = Key.H;

        [Tooltip("操作の一覧")]
        [SerializeField]
        private GameObject _panel;

        [Tooltip("一覧を閉じている間に出す、開くキーの案内")]
        [SerializeField]
        private GameObject _closedHint;

        [Tooltip("一覧のうち、メニューを開けない間は使えない操作の行(装備・所持品)。その間は隠す")]
        [SerializeField]
        private GameObject _prepOnlyRow;

        private bool _isOpen = true;
        private bool _wasInBattle;

        private static bool IsSuppressed => GameModeManager.MenuOpen || PanicReviewGate.IsReviewing;

        // 戦闘中のほか、検証の操作の練習中(追われている間と同じ扱い)もメニューは開けない
        private static bool CanOpenMenu =>
            GameModeManager.Current == GameMode.Field
            && !(SessionState.Current?.GameMode.IsPursued ?? false);

        private void Awake()
        {
            Assert.IsNotNull(_panel, $"{name}: 操作の一覧(_panel)が未設定です");
            Assert.IsNotNull(_closedHint, $"{name}: 開くキーの案内(_closedHint)が未設定です");
            Assert.IsNotNull(_prepOnlyRow, $"{name}: 準備用の行(_prepOnlyRow)が未設定です");
            Refresh();
        }

        private void Update()
        {
            bool inBattle = GameModeManager.Current == GameMode.Battle;
            if (inBattle && !_wasInBattle)
                _isOpen = false;
            _wasInBattle = inBattle;

            if (!IsSuppressed && WasTogglePressed())
                _isOpen = !_isOpen;
            Refresh();
        }

        private void Refresh()
        {
            bool visible = !IsSuppressed;
            _panel.SetActive(visible && _isOpen);
            _closedHint.SetActive(visible && !_isOpen);
            _prepOnlyRow.SetActive(CanOpenMenu);
        }

        private bool WasTogglePressed()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[_toggleKey].wasPressedThisFrame)
                return true;
            var gamepad = Gamepad.current;
            return gamepad != null && gamepad.dpad.down.wasPressedThisFrame;
        }
    }
}
