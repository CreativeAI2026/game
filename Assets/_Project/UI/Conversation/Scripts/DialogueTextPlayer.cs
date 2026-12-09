using System;
using System.Collections;
using TMPro;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// 本文のタイプライター表示、文字ウェイト、早送りとタイプ音を担当する。
    /// 会話UI(<see cref="ConversationPanel"/>)と同じ GameObject に置き、文字送りの間隔やタイプ音の鳴らし先は自分の Inspector で持つ。
    /// </summary>
    public sealed class DialogueTextPlayer : MonoBehaviour
    {
        [SerializeField]
        private float _charInterval = 0.03f; // タイプライターの1文字あたり待ち時間(秒)

        [SerializeField]
        private float _punctuationDelay = 0.12f;

        [SerializeField]
        [Range(0.05f, 1f)]
        private float _fastForwardMultiplier = 0.2f;

        [SerializeField]
        private AudioSource _audioSource;

        /// <summary>文字送りの速さの倍率。1 文字ごとの待ちと句読点の待ちを、この値で割る。</summary>
        internal float SpeedMultiplier { get; set; } = 1f;

        /// <summary>本文を1文字ずつ出す。送り入力・SKIP で残りを一気に出す。</summary>
        internal IEnumerator Play(
            TMP_Text body,
            string source,
            AudioClip typingSound,
            Func<bool> skipRequested,
            Func<bool> paused,
            Func<bool> inputBlocked
        )
        {
            if (body == null)
                yield break;

            var parsed = DialogueMarkupParser.Parse(source);
            body.text = parsed.Text;
            body.ForceMeshUpdate();
            int total = body.textInfo.characterCount;
            body.maxVisibleCharacters = 0;
            Vector2 basePosition = body.rectTransform.anchoredPosition;
            float speedScale = 1f;
            bool skipped = false;

            // 隠している間・ログを開いている間・入力ブロック中は、送り入力で全文表示にしない
            bool CanSkip() =>
                !paused()
                && !inputBlocked()
                && (ConversationPanel.AdvancePressed() || skipRequested());

            // 本文の先頭に置いた <wait> は、最初の文字を出す前に待つ
            float leadingWait = parsed.GetWaitAfter(-1);
            if (leadingWait > 0f)
                yield return WaitUnlessSkipped(leadingWait, CanSkip, () => skipped = true);

            for (int shown = 1; !skipped && shown <= total; shown++)
            {
                while (paused())
                    yield return null;
                if (CanSkip())
                {
                    skipped = true;
                    break;
                }

                if (parsed.TryGetSpeedChange(shown - 1, out float changedScale))
                    speedScale = changedScale;
                body.maxVisibleCharacters = shown;
                if (_audioSource != null && typingSound != null && shown % 2 == 0)
                    _audioSource.PlayOneShot(typingSound);
                body.rectTransform.anchoredPosition = parsed.IsShaking(shown - 1)
                    ? basePosition + UnityEngine.Random.insideUnitCircle * 2.5f
                    : basePosition;

                float delay = Mathf.Max(0f, _charInterval) / speedScale;
                if (IsPunctuation(body.textInfo.characterInfo[shown - 1].character))
                    delay += Mathf.Max(0f, _punctuationDelay);
                delay /= SpeedMultiplier;
                delay += parsed.GetWaitAfter(shown - 1);
                if (FastForwardHeld())
                    delay *= Mathf.Clamp(_fastForwardMultiplier, 0.05f, 1f);
                yield return WaitUnlessSkipped(delay, CanSkip, () => skipped = true);
            }

            body.rectTransform.anchoredPosition = basePosition;
            body.maxVisibleCharacters = total;
        }

        // 待ち中も毎フレーム送り入力を見る(押したフレームしか true にならないので、待ち中に見逃さない)。
        // 少なくとも 1 フレームは待つ。
        private static IEnumerator WaitUnlessSkipped(
            float seconds,
            Func<bool> canSkip,
            Action onSkipped
        )
        {
            float waitUntil = Time.unscaledTime + Mathf.Max(0f, seconds);
            do
            {
                yield return null;
                if (canSkip())
                {
                    onSkipped();
                    yield break;
                }
            } while (Time.unscaledTime < waitUntil);
        }

        private static bool IsPunctuation(char character) =>
            character is '。' or '、' or '！' or '？' or '!' or '?' or '…' or '・' or ',';

        private static bool FastForwardHeld()
        {
            return UIInputActionMap.IsPressed(UIInputActionMap.DialogueFastForward);
        }
    }
}
