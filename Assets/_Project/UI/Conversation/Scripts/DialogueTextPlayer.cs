using System;
using System.Collections;
using TMPro;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>本文のタイプライター表示、文字ウェイト、早送りとタイプ音を担当する。</summary>
    internal sealed class DialogueTextPlayer
    {
        public IEnumerator Play(
            TMP_Text body,
            string source,
            ConversationPanel.TextSpeed speed,
            float characterInterval,
            float punctuationDelay,
            float fastForwardMultiplier,
            bool wasRead,
            AudioSource audioSource,
            AudioClip typingSound,
            Func<bool> skipMode,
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
            bool CanSkip() => !paused() && !inputBlocked() && SkipRequested(wasRead, skipMode);

            // 本文の先頭に置いた <wait> は、最初の文字を出す前に待つ
            float leadingWait = parsed.GetWaitAfter(-1);
            if (leadingWait > 0f)
                yield return WaitUnlessSkipped(leadingWait, CanSkip, () => skipped = true);

            for (int shown = 1; !skipped && shown <= total; shown++)
            {
                while (paused())
                    yield return null;
                if (CanSkip() || speed == ConversationPanel.TextSpeed.Instant)
                {
                    skipped = true;
                    break;
                }

                if (parsed.TryGetSpeedChange(shown - 1, out float changedScale))
                    speedScale = changedScale;
                body.maxVisibleCharacters = shown;
                if (audioSource != null && typingSound != null && shown % 2 == 0)
                    audioSource.PlayOneShot(typingSound);
                body.rectTransform.anchoredPosition = parsed.IsShaking(shown - 1)
                    ? basePosition + UnityEngine.Random.insideUnitCircle * 2.5f
                    : basePosition;

                float delay =
                    Mathf.Max(0f, characterInterval) * SpeedMultiplier(speed) / speedScale;
                if (IsPunctuation(body.textInfo.characterInfo[shown - 1].character))
                    delay += Mathf.Max(0f, punctuationDelay);
                delay += parsed.GetWaitAfter(shown - 1);
                if (FastForwardHeld())
                    delay *= Mathf.Clamp(fastForwardMultiplier, 0.05f, 1f);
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

        // 送り入力・既読 SKIP のどれかで、残りを一気に出す合図が来ているか
        private static bool SkipRequested(bool wasRead, Func<bool> skipMode) =>
            ConversationPanel.AdvancePressed()
            || ConversationPanel.SkipReadHeld(wasRead)
            || (wasRead && skipMode());

        private static float SpeedMultiplier(ConversationPanel.TextSpeed speed) =>
            speed switch
            {
                ConversationPanel.TextSpeed.Slow => 1.6f,
                ConversationPanel.TextSpeed.Fast => 0.45f,
                ConversationPanel.TextSpeed.Instant => 0f,
                _ => 1f,
            };

        private static bool IsPunctuation(char character) =>
            character is '。' or '、' or '！' or '？' or '!' or '?' or '…' or '・' or ',';

        private static bool FastForwardHeld()
        {
            return UIInputActionMap.IsPressed(UIInputActionMap.DialogueFastForward);
        }
    }
}
