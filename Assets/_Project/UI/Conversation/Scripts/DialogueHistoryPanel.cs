using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>会話中に表示済みの行を読み返す、画面全体の履歴パネル。</summary>
    public sealed class DialogueHistoryPanel : MonoBehaviour
    {
        [SerializeField]
        private int _maxEntries = 200;

        [Header("行の雛形(種類ごと)")]
        [SerializeField]
        private DialogueHistoryRow _dialogueRow;

        [SerializeField]
        private DialogueHistoryRow _choiceRow;

        [SerializeField]
        private DialogueHistoryRow _narrationRow;

        [SerializeField]
        private DialogueHistoryRow _rewardRow;

        [Header("パネル")]
        [SerializeField]
        private GameObject _panel;

        [SerializeField]
        private Button _closeButton;

        [SerializeField]
        private GameObject _openButton;

        [SerializeField]
        private RectTransform _content;

        [SerializeField]
        private ScrollRect _scrollRect;

        [SerializeField]
        private CanvasGroup _panelGroup;

        private const int PageEntryCount = 5; // Shift を押しながら上下で送る件数
        private bool _isOpen;

        [SerializeField]
        private Image _scrollIndicator;

        private readonly List<DialogueHistoryRow> _rows = new();
        private int _recordedCount; // これまでに記録した行の数。古い行を捨てても減らさず、行の通し番号に使う
        private Coroutine _fade;

        public bool IsOpen => _isOpen;
        public int EntryCount => _rows.Count;
        public event Action Closed;

        /// <summary>ボタンやスクロールの通知をつなぐ。会話UIの起動時に1回呼ぶ。</summary>
        public void Initialize()
        {
            BindViewEvents();
        }

        private void Update()
        {
            if (UIInputActionMap.WasPressedThisFrame(UIInputActionMap.DialogueHistory))
            {
                if (
                    _openButton != null
                    && _openButton.TryGetComponent<ConversationControlButton>(out var control)
                )
                    control.PlayShortcutFeedback();
                SetOpen(!IsOpen);
            }
            else if (IsOpen && UIInputActionMap.WasCancelPressedThisFrame())
            {
                SetOpen(false);
            }

            // 上下キーで1件、Shift を押しながらで5件ずつ、読み返す方向(上)/新しい方向(下)へ送る
            if (IsOpen && _scrollRect != null && UIInputActionMap.TryReadDiscreteMove(out var step))
            {
                if (step.y != 0)
                {
                    int count = UIInputActionMap.IsPressed(UIInputActionMap.DialogueHistoryPage)
                        ? PageEntryCount
                        : 1;
                    ScrollByEntries(-step.y * count);
                }
            }
        }

        // 画面の一番上に見えている行を基準に、delta 件ずつ離れた行の上端が一番上に来るよう送る
        private void ScrollByEntries(int delta)
        {
            if (_rows.Count == 0 || _content == null || _scrollRect.viewport == null)
                return;
            float scrollable = _content.rect.height - _scrollRect.viewport.rect.height;
            if (scrollable <= 0f)
                return;

            var tops = new float[_rows.Count];
            var bottoms = new float[_rows.Count];
            for (int i = 0; i < _rows.Count; i++)
            {
                var rowRect = (RectTransform)_rows[i].transform;
                float localTop = _content
                    .InverseTransformPoint(
                        rowRect.TransformPoint(new Vector3(0f, rowRect.rect.yMax))
                    )
                    .y;
                tops[i] = _content.rect.yMax - localTop;
                bottoms[i] = tops[i] + rowRect.rect.height;
            }

            float offset = (1f - _scrollRect.verticalNormalizedPosition) * scrollable;
            int current = FindTopRowIndex(bottoms, offset);
            // 一番上の行が途中で切れているとき、上へ戻る基準は、その1つ下(丸ごと見えている行)にする。
            // 最下端で押しても2件分戻らないようにするため
            if (delta < 0 && tops[current] < offset - 1f && current < _rows.Count - 1)
                current++;
            int target = Mathf.Clamp(current + delta, 0, _rows.Count - 1);
            _scrollRect.velocity = Vector2.zero;
            _scrollRect.verticalNormalizedPosition = 1f - Mathf.Clamp01(tops[target] / scrollable);
        }

        /// <summary>上端からの位置が offset の画面で、一番上に見えている行の番号を返す。</summary>
        /// <param name="bottoms">各行の下端の、コンテンツ上端からの距離(上の行から順)。</param>
        public static int FindTopRowIndex(IReadOnlyList<float> bottoms, float offset)
        {
            for (int i = 0; i < bottoms.Count; i++)
            {
                if (bottoms[i] > offset + 1f)
                    return i;
            }
            return Mathf.Max(0, bottoms.Count - 1);
        }

        public void AddEntry(
            string speaker,
            string body,
            Sprite portrait,
            Color themeColor,
            bool portraitObscured = false
        )
        {
            AppendEntry(
                new DialogueHistoryEntry(
                    speaker ?? string.Empty,
                    body ?? string.Empty,
                    portrait,
                    themeColor,
                    portraitObscured,
                    ++_recordedCount
                )
            );
        }

        public void AddRewardEntry(string rewardText, bool weapon)
        {
            if (string.IsNullOrWhiteSpace(rewardText))
                return;
            AppendEntry(new DialogueHistoryEntry(rewardText, weapon, ++_recordedCount));
        }

        private void AppendEntry(DialogueHistoryEntry entry)
        {
            // 最新の行を見ている(か閉じている)なら、足した行へ送る
            bool followLatest = !_isOpen || _scrollRect == null || !IsScrolledUp();
            var row = Instantiate(RowTemplate(entry.Kind), _content);
            row.Set(entry);
            _rows.Add(row);
            TrimOldEntries();
            RefreshCurrentMarker();
            // 閉じている間はスクロールしない(全 Canvas の強制更新が重い)。開くときに SetOpen が最新へ送る
            if (!_isOpen)
                return;
            if (followLatest)
                ScrollToLatest();
        }

        public void AddChoiceEntry(IReadOnlyList<ChoiceOption> options, string selectedText)
        {
            if (string.IsNullOrWhiteSpace(selectedText))
                return;

            var list = new StringBuilder();
            foreach (var option in options ?? Array.Empty<ChoiceOption>())
            {
                if (option == null)
                    continue;
                if (list.Length > 0)
                    list.AppendLine();
                list.Append(option.Text == selectedText ? "✓ " : "・ ").Append(option.Text);
            }
            string selected = "✓ " + selectedText;
            AppendEntry(
                new DialogueHistoryEntry(
                    selected,
                    list.Length > 0 ? list.ToString() : selected,
                    ++_recordedCount
                )
            );
        }

        public void SetOpen(bool open)
        {
            if (_panel == null)
                return;

            _isOpen = open;
            if (_openButton != null)
                _openButton.SetActive(!open);

            if (open)
            {
                bool wasActive = _panel.activeSelf;
                _panel.SetActive(true);
                if (!wasActive && _panelGroup != null)
                    _panelGroup.alpha = 0f;
                _panel.transform.SetAsLastSibling();
                ScrollToLatest();
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(null);
            }

            if (!Application.isPlaying)
            {
                _panel.SetActive(open);
                if (_panelGroup != null)
                    _panelGroup.alpha = open ? 1f : 0f;
                return;
            }

            if (_fade != null)
                StopCoroutine(_fade);
            _fade = StartCoroutine(Fade(open));
        }

        // 開閉のフェード。閉じ終えたらパネルを隠して Closed を出す
        private IEnumerator Fade(bool opening)
        {
            float start = _panelGroup != null ? _panelGroup.alpha : (opening ? 0f : 1f);
            float target = opening ? 1f : 0f;
            const float duration = 0.18f;
            for (float elapsed = 0f; elapsed < duration; )
            {
                if (_panelGroup != null)
                    _panelGroup.alpha = Mathf.Lerp(
                        start,
                        target,
                        Mathf.SmoothStep(0f, 1f, elapsed / duration)
                    );
                elapsed += Mathf.Max(Time.unscaledDeltaTime, 1f / 60f);
                yield return null;
            }

            if (_panelGroup != null)
                _panelGroup.alpha = target;
            if (!opening)
            {
                _panel.SetActive(false);
                Closed?.Invoke();
            }
            _fade = null;
        }

        private DialogueHistoryRow RowTemplate(DialogueHistoryEntryKind kind) =>
            kind switch
            {
                DialogueHistoryEntryKind.Dialogue => _dialogueRow,
                DialogueHistoryEntryKind.Choice => _choiceRow,
                DialogueHistoryEntryKind.Narration => _narrationRow,
                _ => _rewardRow,
            };

        private void BindViewEvents()
        {
            if (_openButton != null && _openButton.TryGetComponent<Button>(out var openButton))
            {
                openButton.onClick.RemoveAllListeners();
                openButton.onClick.AddListener(() => SetOpen(true));
            }
            _closeButton.onClick.RemoveAllListeners();
            _closeButton.onClick.AddListener(() => SetOpen(false));
            if (_scrollRect != null)
            {
                _scrollRect.onValueChanged.RemoveAllListeners();
                _scrollRect.onValueChanged.AddListener(_ => RefreshScrollIndicator());
            }
        }

        private void RefreshCurrentMarker()
        {
            for (int i = 0; i < _rows.Count; i++)
                _rows[i].SetCurrent(i == _rows.Count - 1);
        }

        private void TrimOldEntries()
        {
            while (_rows.Count > Mathf.Max(1, _maxEntries))
            {
                var oldest = _rows[0].gameObject;
                _rows.RemoveAt(0);
                if (Application.isPlaying)
                    Destroy(oldest);
                else
                    DestroyImmediate(oldest);
            }
        }

        private bool IsScrolledUp() => _scrollRect.verticalNormalizedPosition > 0.03f;

        private void ScrollToLatest()
        {
            if (_scrollRect == null || _content == null)
                return;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            _scrollRect.verticalNormalizedPosition = 0f;
            RefreshScrollIndicator();
        }

        // 右端の丸いつまみを、スクロール位置の高さへ動かす
        private void RefreshScrollIndicator()
        {
            if (_scrollIndicator == null || _scrollRect == null || _content == null)
                return;
            float viewportHeight = Mathf.Max(1f, _scrollRect.viewport.rect.height);
            float contentHeight = Mathf.Max(viewportHeight, _content.rect.height);
            var rect = _scrollIndicator.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(
                0.5f,
                _scrollRect.verticalNormalizedPosition
            );
            rect.anchoredPosition = Vector2.zero;
            _scrollIndicator.gameObject.SetActive(viewportHeight / contentHeight < 0.995f);
        }
    }
}
