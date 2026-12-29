using System;
using System.Collections;
using System.Collections.Generic;
using CreativeAI.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>会話UIの実体。<see cref="UIRoot"/> が子から見つけて EventPlayer に渡す。</summary>
    public sealed class ConversationPanel : MonoBehaviour, IDialogueView
    {
        /// <summary>正体を隠している間の名前の色。会話画面とログで共通にする。</summary>
        internal static readonly Color ObscuredNameColor = new(0.72f, 0.72f, 0.74f, 1f);

        public enum ConversationState
        {
            Hidden,
            Entering,
            Typing,
            WaitingForAdvance,
            ShowingChoices,
            Exiting,
        }

        public ConversationState State { get; private set; } = ConversationState.Hidden;
        public bool IsAutoMode { get; private set; }

        private bool IsHistoryOpen => _historyPanel != null && _historyPanel.IsOpen;

        [Header("部品")]
        [SerializeField]
        private DialoguePortraitView _portraits;

        [SerializeField]
        private DialogueChoiceView _choices;

        [SerializeField]
        private DialogueRewardView _rewards;

        [SerializeField]
        private DialogueItemPicker _itemPicker;

        [Header("部品(同じ GameObject に置く)")]
        [SerializeField]
        private ConversationChrome _chrome; // ウィンドウ・ガイド・AUTO表示・送りインジケーター

        [SerializeField]
        private DialogueTextPlayer _textPlayer; // 本文のタイプライター表示とタイプ音

        [Header("表示要素")]
        [SerializeField]
        private TMP_Text _nameText;

        [SerializeField]
        private TMP_Text _bodyText;

        [SerializeField]
        private Image _windowImage; // ウィンドウの背景(名前欄つき)

        [SerializeField]
        private Sprite _narrationWindowSprite; // 立ち絵のない地の文で使う、名前欄なしの背景

        [Header("文字送り")]
        [SerializeField]
        private AudioClip _typingSound; // 立ち絵側にタイプ音が無いときに鳴らす音

        [Header("オートモード")]
        [SerializeField]
        private float _autoAdvanceDelay = 1.2f;

        [SerializeField]
        private DialogueHistoryPanel _historyPanel;

        [Header("演出コマンドの素材(events.json にはキーだけ書く)")]
        [SerializeField]
        [Tooltip("background.image のキーと背景画像")]
        private DialogueBackgroundEntry[] _backgrounds = Array.Empty<DialogueBackgroundEntry>();

        [Header("操作ボタン")]
        [SerializeField]
        private ConversationControlButton _autoControl;

        [SerializeField]
        private ConversationControlButton _skipControl;

        [SerializeField]
        private ConversationControlButton _speedControl;

        [SerializeField]
        private TMP_Text _speedLabel;

        private Sprite _dialogueWindowSprite; // 名前欄つきの背景(地の文から戻すときに使う)
        private DialogueStageCommands _commands;
        private DialogueBackdrop _backdrop;
        private DialogueEndingCaption _endingCaption;
        private float _autoProgress; // AUTO 送りまでの進み具合(0〜1)。送り待ちの間だけ動く
        private bool _windowHidden; // window.hide コマンドで隠している間
        private int _textSpeedIndex; // TextSpeeds の何番目の速さで文字を送るか

        private AudioClip _currentTypingSound;
        private bool _skipMode;
        private bool _skipLineRequested;
        private float _advanceBlockedUntil;

        private static readonly float[] TextSpeeds = { 1f, 2f, 3f };

        /// <summary>文字送りの速さ(倍率)。SPEED ボタンで 1・2・3 倍を順に切り替える。</summary>
        internal float TextSpeed => TextSpeeds[_textSpeedIndex];

        private void Awake()
        {
            _backdrop = new DialogueBackdrop(
                _chrome.Root != null ? _chrome.Root.transform : transform
            );
            _endingCaption = new DialogueEndingCaption(_backdrop.Parent, _bodyText.font);
            _commands = new DialogueStageCommands(
                _backdrop,
                _portraits,
                SetWindowHidden,
                FindBackground,
                _endingCaption,
                _rewards,
                FindItemIcon
            );
            _chrome.BindLineText(_nameText, _bodyText);
            _chrome.SetAutoMode(IsAutoMode);
            ApplyTextSpeed();
            BindControlButtons();
            if (_historyPanel != null)
            {
                _historyPanel.Initialize();
                _historyPanel.Closed += HandleHistoryClosed;
            }
            HideImmediate(); // 会話開始まで隠す(編集時は Awake が走らずプレビューが見える)
        }

        private void Update()
        {
            bool historyOpen = IsHistoryOpen;
            bool hidden = _windowHidden || State == ConversationState.Hidden;
            bool choices = State == ConversationState.ShowingChoices;

            _autoControl.SetAvailable(!historyOpen && !hidden);
            _skipControl.SetAvailable(CanRequestLineSkip);
            _speedControl.SetAvailable(!historyOpen && !hidden);
            if (UIInputActionMap.WasPressedThisFrame(UIInputActionMap.DialogueSkip))
                RequestLineSkip();

            if (UIInputActionMap.WasPressedThisFrame(UIInputActionMap.DialogueAuto))
                _autoControl.PressByShortcut();
            if (UIInputActionMap.WasPressedThisFrame(UIInputActionMap.DialogueSpeed))
                _speedControl.PressByShortcut();
            if (choices && !historyOpen)
            {
                _choices.HandleKeyboardInput();
                if (_itemPicker != null)
                    _itemPicker.HandleKeyboardInput();
            }

            // 会話していない間は表示が見えないので、AUTO の進み具合を更新しない
            if (State == ConversationState.Hidden)
                return;
            bool autoProgressVisible =
                State == ConversationState.WaitingForAdvance && !_windowHidden && !historyOpen;
            _chrome.Tick(IsAutoMode, autoProgressVisible, _autoProgress);
        }

        private void OnDisable()
        {
            if (_itemPicker != null)
                _itemPicker.Dismiss();
            _skipLineRequested = false;
            Cursor.visible = true;
        }

        /// <summary>1行を立ち絵付きで表示し、タイプライター送出後にプレイヤーの送り入力を待つ。</summary>
        public IEnumerator ShowLine(string speaker, string portrait, string text)
        {
            var parsed = DialogueMarkupParser.Parse(text);
            yield return PlayLine(speaker, portrait, parsed, addToHistory: true);
            yield return WaitForAdvance(
                parsed.HasAutoAdvance ? parsed.AutoAdvanceSeconds : (float?)null
            );
        }

        // 1行を出し、本文を送り終えるまで待つ(送り入力は待たない)
        private IEnumerator PlayLine(
            string speaker,
            string portrait,
            ParsedDialogueText parsed,
            bool addToHistory
        )
        {
            _rewards.HideUnpinned(); // item.show の話題のアイテムは、台詞を送っても残す
            State = ConversationState.Entering;
            _chrome.PrepareLineText();
            yield return ShowAnimated();
            _choices.SetActive(false);
            yield return PrepareLine(speaker, portrait, parsed, addToHistory);
            yield return TypeBody(parsed);
        }

        /// <summary>選択肢を提示し、選ばれた値を <paramref name="onSelected"/> で返す。</summary>
        public IEnumerator ShowChoice(
            IReadOnlyList<ChoiceOption> options,
            Action<string> onSelected
        ) => PickChoice(options, onSelected, addToHistory: true);

        /// <summary>質問を出したまま選択肢を提示し、選ばれた値を <paramref name="onSelected"/> で返す。ログには残さない。</summary>
        public IEnumerator ShowPrompt(
            string question,
            IReadOnlyList<ChoiceOption> options,
            Action<string> onSelected
        )
        {
            var parsed = DialogueMarkupParser.Parse(question);
            yield return PlayLine(null, null, parsed, addToHistory: false);
            _skipLineRequested = false; // 文字送りを飛ばした入力を、次の会話へ持ち越さない
            yield return PickChoice(options, onSelected, addToHistory: false);
        }

        private IEnumerator PickChoice(
            IReadOnlyList<ChoiceOption> options,
            Action<string> onSelected,
            bool addToHistory
        )
        {
            _rewards.HideAll();
            State = ConversationState.ShowingChoices;
            SetSkipMode(false);
            _chrome.StopBounce();
            yield return ShowAnimated();

            bool hasPicked = false;
            string picked = null;
            string pickedText = null;
            yield return _choices.Choose(
                options,
                (value, text) =>
                {
                    hasPicked = true;
                    picked = value;
                    pickedText = text;
                }
            );
            if (hasPicked)
            {
                if (addToHistory && _historyPanel != null)
                    _historyPanel.AddChoiceEntry(options, pickedText);
                BlockAdvanceInput(0.15f);
            }
            onSelected?.Invoke(picked);
            State = ConversationState.Entering;
        }

        /// <summary>useItem ステップの持ち物ピッカー。選んだ itemKey(やめたら null)を <paramref name="onPicked"/> で返す。</summary>
        public IEnumerator ShowItemPicker(string prompt, Action<string> onPicked)
        {
            _rewards.HideAll();
            State = ConversationState.ShowingChoices; // 送り入力を止め、キー入力をピッカーへ回す
            SetSkipMode(false);
            _chrome.StopBounce();
            yield return ShowAnimated();

            // セリフを送った決定キーで一覧の決定まで通らないよう、次のフレームから出す
            yield return null;

            var inventory = SessionState.Current?.Inventory;
            var entries = inventory != null ? inventory.GetImportantItemCounts() : null;

            bool hasPicked = false;
            string picked = null;
            _itemPicker.Show(
                prompt,
                entries,
                value =>
                {
                    picked = value;
                    hasPicked = true;
                }
            );
            while (!hasPicked)
            {
                // 選ぶ前にシーンごと消えたら、やめた扱いで返す(待ち続けるとイベントが終わらない)
                if (this == null)
                {
                    onPicked?.Invoke(null);
                    yield break;
                }
                yield return null;
            }

            _itemPicker.Clear();
            State = ConversationState.Entering;
            BlockAdvanceInput(0.15f);
            onPicked?.Invoke(picked);
        }

        // 受け取ったアイテムの画像を表示し、送り入力まで待って片付ける
        private IEnumerator PlayItemGet(Sprite sprite, string acquiredMessage)
        {
            _rewards.HideAll();
            State = ConversationState.Entering;
            yield return ShowAnimated();
            _choices.SetActive(false);
            _rewards.ShowItem(sprite);
            yield return PlayReward(
                _rewards.AnimateItemIn(),
                _rewards.AnimateItemOut(),
                acquiredMessage,
                false
            );
            _rewards.HideItem();
        }

        // 受け取った武器の3Dモデルを表示し、送り入力まで待って片付ける
        private IEnumerator PlayWeaponGet(GameObject modelPrefab, string acquiredMessage)
        {
            _rewards.HideAll();
            State = ConversationState.Entering;
            yield return ShowAnimated();
            _choices.SetActive(false);

            // モデルを出せなくても、入手メッセージは出して送り入力を待つ(黙って素通りしない)
            bool hasModel = _rewards.ShowWeapon(modelPrefab);
            yield return PlayReward(
                hasModel ? _rewards.AnimateWeaponIn() : NoAnimation(),
                hasModel ? _rewards.AnimateWeaponOut() : NoAnimation(),
                acquiredMessage,
                true
            );
            _rewards.HideWeapon();
        }

        private static IEnumerator NoAnimation()
        {
            yield break;
        }

        // 立ち絵・名前・本文の見た目を1行分そろえ、必要ならログへ記録する
        private IEnumerator PrepareLine(
            string speaker,
            string portrait,
            ParsedDialogueText parsed,
            bool addToHistory
        )
        {
            bool narration = string.IsNullOrEmpty(portrait);
            var resolved = _portraits.Resolve(portrait);
            yield return _portraits.Set(resolved);
            _currentTypingSound =
                resolved.TypingSound != null ? resolved.TypingSound : _typingSound;

            string displayName = !string.IsNullOrWhiteSpace(speaker)
                ? speaker
                : resolved.DisplayName;
            bool showName = !narration && !string.IsNullOrEmpty(displayName);
            SetWindowSprite(narration);
            _nameText.text = displayName;
            bool portraitObscured =
                !narration
                && (_portraits.IsObscured(resolved.Side) || displayName is "？？？" or "???");
            _nameText.color = portraitObscured ? ObscuredNameColor : resolved.ThemeColor;
            // 折り返した2行目以降も左端から始める
            _bodyText.alignment = TextAlignmentOptions.MidlineLeft;
            _chrome.PlayLineTextEntrance(showName); // 名前欄の出し入れもここでする

            if (addToHistory && _historyPanel != null)
                _historyPanel.AddEntry(
                    displayName,
                    parsed.Text,
                    resolved.Icon,
                    resolved.ThemeColor,
                    portraitObscured
                );
        }

        // 名前を出さない地の文・入手メッセージは名前欄のない背景に、台詞は名前欄つきの背景に切り替える
        private void SetWindowSprite(bool nameless)
        {
            if (_windowImage == null || _narrationWindowSprite == null)
                return;
            if (_dialogueWindowSprite == null)
                _dialogueWindowSprite = _windowImage.sprite;
            _windowImage.sprite = nameless ? _narrationWindowSprite : _dialogueWindowSprite;
        }

        // 入手表示の登場と同時にメッセージを打ち、送り入力を待ってから一緒に退場させる
        private IEnumerator PlayReward(
            IEnumerator animateIn,
            IEnumerator animateOut,
            string message,
            bool weapon
        )
        {
            bool hasMessage = !string.IsNullOrWhiteSpace(message);
            var parsed = hasMessage ? DialogueMarkupParser.Parse(message) : null;
            PrepareRewardText(parsed, weapon);
            Coroutine entrance = StartCoroutine(animateIn);
            if (hasMessage)
                yield return TypeBody(parsed);
            yield return entrance;

            yield return WaitForAdvance(); // AUTO中も表示時間を確保してから次へ進む

            Coroutine textExit = hasMessage ? StartCoroutine(_chrome.HideLineText(0.18f)) : null;
            yield return animateOut;
            if (textExit != null)
                yield return textExit;
        }

        // 入手メッセージは名前なし(地の文と同じ背景)・中央寄せで出し、履歴にも入手として残す
        private void PrepareRewardText(ParsedDialogueText message, bool weapon)
        {
            SetWindowSprite(true);
            _chrome.PrepareLineText();
            _nameText.text = string.Empty;
            _nameText.gameObject.SetActive(false);
            _bodyText.text = string.Empty;
            _bodyText.alignment = TextAlignmentOptions.Center;
            if (message == null)
                return;
            _currentTypingSound = _typingSound;
            _chrome.PlayLineTextEntrance(false);
            if (_historyPanel != null)
                _historyPanel.AddRewardEntry(message.Text, weapon);
        }

        private IEnumerator TypeBody(ParsedDialogueText text)
        {
            State = ConversationState.Typing;
            _chrome.StopBounce();

            yield return _textPlayer.Play(
                _bodyText,
                text,
                _currentTypingSound,
                IsSkipRequested,
                () => _windowHidden,
                () => IsHistoryOpen || Time.unscaledTime < _advanceBlockedUntil
            );
        }

        // 送り入力を待つ。fixedSeconds(<auto=秒>)を渡すとその秒数で、無ければ AUTO のときだけ本文の長さに応じて進む。
        // 隠している間・ログ表示中・入力ブロック中は時間を数えない
        private IEnumerator WaitForAdvance(float? fixedSeconds = null)
        {
            State = ConversationState.WaitingForAdvance;
            bool fixedWait = fixedSeconds.HasValue;
            if (!fixedWait)
                _chrome.StartBounce();
            float elapsed = 0f;
            yield return null;

            while (true)
            {
                if (_windowHidden || IsHistoryOpen || Time.unscaledTime < _advanceBlockedUntil)
                {
                    // AUTO は止めたら数え直す。<auto=秒> は止めた所から続ける
                    if (!fixedWait)
                        elapsed = 0f;
                    _autoProgress = 0f;
                    yield return null;
                    continue;
                }

                if (AdvancePressed() || IsSkipRequested())
                    break;

                float? limit =
                    fixedWait ? fixedSeconds
                    : IsAutoMode ? AutoAdvanceDelay()
                    : null;
                if (limit.HasValue)
                {
                    elapsed += Time.unscaledDeltaTime;
                    if (!fixedWait)
                        _autoProgress = Mathf.Clamp01(elapsed / limit.Value);
                    if (elapsed >= limit.Value)
                        break;
                }
                else
                {
                    elapsed = 0f;
                    _autoProgress = 0f;
                }
                yield return null;
            }

            _skipLineRequested = false;
            _autoProgress = 0f;
            if (!fixedWait)
                _chrome.StopBounce();
            State = ConversationState.Entering;
        }

        // AUTO で次へ進むまでの時間。本文が長いほど長く待つ
        private float AutoAdvanceDelay()
        {
            int length = _bodyText.textInfo.characterCount;
            return Mathf.Max(0.1f, _autoAdvanceDelay + Mathf.Clamp(length * 0.025f, 0f, 2.5f));
        }

        /// <summary>送り入力(キーかクリック)をこのフレームに押したか。</summary>
        internal static bool AdvancePressed() =>
            UIInputActionMap.WasPressedThisFrame(UIInputActionMap.DialogueAdvance)
            || (UIInputActionMap.WasClickPressedThisFrame() && !IsPointerOverControl());

        private static readonly List<RaycastResult> PointerHits = new();

        // ボタンなどの操作部品(AUTO / SKIP / ログなど)の上のクリックは、送り入力に数えない
        private static bool IsPointerOverControl()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null || !UIInputActionMap.TryReadPointerPosition(out var position))
                return false;

            PointerHits.Clear();
            eventSystem.RaycastAll(
                new PointerEventData(eventSystem) { position = position },
                PointerHits
            );
            return PointerHits.Count > 0
                && PointerHits[0].gameObject.GetComponentInParent<Selectable>() != null;
        }

        // SKIP を受け付けるのは、行の登場・文字送り・送り待ちの間だけ
        private bool CanRequestLineSkip =>
            !IsHistoryOpen
            && !_windowHidden
            && State
                is ConversationState.Entering
                    or ConversationState.Typing
                    or ConversationState.WaitingForAdvance;

        /// <summary>今の行の文字送りと送り待ちを飛ばす。登場演出中に押した分も次の送りまで保持する。</summary>
        internal void RequestLineSkip()
        {
            if (!CanRequestLineSkip)
                return;
            _skipLineRequested = true;
            _skipControl.PlayShortcutFeedback();
        }

        private bool IsSkipRequested() =>
            _skipLineRequested
            || _skipMode
            || DialogueDebugSkip.Active
            || UIInputActionMap.IsPressed(UIInputActionMap.DialogueSkip);

        public void SetAutoMode(bool enabled)
        {
            if (IsAutoMode == enabled)
                return;

            IsAutoMode = enabled;
            _chrome.SetAutoMode(enabled);
            _autoControl.SetActiveState(enabled);
        }

        private void BindControlButtons()
        {
            _autoControl.OnClick.AddListener(() => SetAutoMode(!IsAutoMode));
            _skipControl.OnClick.AddListener(() => SetSkipMode(!_skipMode));
            _speedControl.OnClick.AddListener(CycleTextSpeed);
        }

        /// <summary>文字送りの速さを次の倍率に切り替える(最後まで行ったら 1 倍に戻る)。</summary>
        internal void CycleTextSpeed()
        {
            _textSpeedIndex = (_textSpeedIndex + 1) % TextSpeeds.Length;
            ApplyTextSpeed();
        }

        private void ApplyTextSpeed()
        {
            _textPlayer.SpeedMultiplier = TextSpeed;
            if (_speedLabel != null)
                _speedLabel.text = $"SPEED x{TextSpeed:0}";
        }

        // SKIP ボタンのオン・オフ。選択肢を出すときにも切る(選択肢の間はボタンを押せないため)
        private void SetSkipMode(bool enabled)
        {
            _skipMode = enabled;
            _skipControl.SetActiveState(enabled);
        }

        /// <summary>会話ウィンドウを隠す・出す(window.hide 用)。隠している間は送りを止め、カーソルも消す。</summary>
        public void SetWindowHidden(bool hidden)
        {
            _windowHidden = hidden;
            _chrome.SetWindowHidden(hidden);
            // 押せるボタンが無い間(エンディングの暗転など)は、カーソルを画面に残さない
            Cursor.visible = !hidden;
        }

        // 同じキーが複数あれば先に登録したほうを使う
        private Sprite FindBackground(string key)
        {
            foreach (var entry in _backgrounds ?? Array.Empty<DialogueBackgroundEntry>())
                if (entry.Key == key)
                    return entry.Sprite;
            return null;
        }

        // item.show のキーから、ItemData の画像を引く。
        private static Sprite FindItemIcon(string itemKey)
        {
            var data =
                ItemCatalog.Instance != null ? ItemCatalog.Instance.GetItemByKey(itemKey) : null;
            return data != null ? data.icon : null;
        }

        /// <summary>giveItem ステップの入手演出。message 省略時は「〜を手に入れた。」を名前から組み立てる。</summary>
        public IEnumerator ShowItemGet(string itemKey, string message)
        {
            var data =
                ItemCatalog.Instance != null ? ItemCatalog.Instance.GetItemByKey(itemKey) : null;
            string body =
                !string.IsNullOrWhiteSpace(message) ? message
                : data != null && !string.IsNullOrEmpty(data.itemName)
                    ? $"{data.itemName}を手に入れた。"
                : null;
            yield return PlayItemGet(data != null ? data.icon : null, body);
        }

        /// <summary>giveWeapon ステップの入手演出。weaponKey から武器モデルを引いて見せる。</summary>
        public IEnumerator ShowWeaponGet(string weaponKey, string message)
        {
            var data =
                WeaponCatalog.Instance != null ? WeaponCatalog.Instance.Find(weaponKey) : null;
            yield return PlayWeaponGet(data != null ? data.modelPrefab : null, message);
        }

        /// <summary>command ステップの演出コマンド。知らないコマンドは警告して飛ばす。</summary>
        public IEnumerator RunCommand(string command, string argument = null)
        {
            IEnumerator run = _commands.Create(command, argument);
            if (run == null)
            {
                Debug.LogWarning($"[ConversationPanel] 未対応の演出コマンドです: {command}");
                yield break;
            }
            yield return run;
        }

        public IEnumerator Close()
        {
            if (State == ConversationState.Hidden)
                yield break;
            yield return HideAnimated();
        }

        private void HandleHistoryClosed() => BlockAdvanceInput(0.12f);

        private void BlockAdvanceInput(float duration)
        {
            _advanceBlockedUntil = Mathf.Max(
                _advanceBlockedUntil,
                Time.unscaledTime + Mathf.Max(0f, duration)
            );
        }

        private IEnumerator ShowAnimated()
        {
            SetWindowHidden(false); // window.hide で隠したままだと、文字送りも送り入力も止まったままになる
            yield return _chrome.Show();
        }

        /// <summary>本文・立ち絵・ウィンドウの順に消して会話を閉じる。</summary>
        public IEnumerator HideAnimated()
        {
            State = ConversationState.Exiting;
            yield return _chrome.HideLineText(0.07f);
            yield return _portraits.FadeOutAll(0.08f, false);
            yield return _chrome.Hide(0.09f);
            _rewards.HideAll();
            _choices.Clear();
            _choices.SetActive(false);
            if (_itemPicker != null)
                _itemPicker.Dismiss();
            ResetTransientModes();
            State = ConversationState.Hidden;
        }

        /// <summary>演出なしでその場で隠す。</summary>
        public void HideImmediate()
        {
            State = ConversationState.Exiting;
            _rewards.HideAll();
            _portraits.HideImmediate();
            _choices.SetActive(false);
            if (_itemPicker != null)
                _itemPicker.Dismiss();
            ResetTransientModes();
            _chrome.HideImmediate();
            State = ConversationState.Hidden;
        }

        private void ResetTransientModes()
        {
            _backdrop?.Reset();
            _endingCaption?.Reset();
            _skipLineRequested = false;
            SetSkipMode(false);
            SetWindowHidden(false);
            _advanceBlockedUntil = 0f;
            if (_historyPanel != null && _historyPanel.IsOpen)
                _historyPanel.SetOpen(false);
        }
    }

    /// <summary>演出コマンド(background.image)のキーと背景画像の対応。ConversationPanel に登録する。</summary>
    [Serializable]
    public struct DialogueBackgroundEntry
    {
        public string Key;
        public Sprite Sprite;
    }
}
