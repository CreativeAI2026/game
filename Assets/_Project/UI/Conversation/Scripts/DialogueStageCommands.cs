using System;
using System.Collections;
using System.Globalization;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>command ステップ(演出コマンド)を実行する。背景画像が未登録なら警告だけ出して続行する。</summary>
    internal sealed class DialogueStageCommands
    {
        public const float DefaultFadeSeconds = 1f;
        public const float DefaultPictureFadeSeconds = 0.5f;

        private const float PortraitFadeSeconds = 0.5f;
        private const float MaxWaitSeconds = 10f;

        private readonly DialogueBackdrop _backdrop;
        private readonly DialoguePortraitView _portraits;
        private readonly Action<bool> _setWindowHidden;
        private readonly Func<string, Sprite> _findBackground;
        private readonly DialogueEndingCaption _endingCaption;
        private readonly Func<bool> _returnToTitle;
        private readonly DialogueRewardView _rewards;
        private readonly Func<string, Sprite> _findItemIcon;

        /// <param name="portraits">portrait.* の対象</param>
        /// <param name="setWindowHidden">window.hide で呼ぶ</param>
        /// <param name="findBackground">background.image のキーから背景画像を引く。無ければ null。</param>
        /// <param name="endingCaption">ending.caption の表示先</param>
        /// <param name="returnToTitle">game.title で呼ぶ。タイトルへ戻る処理を始められたら true を返す</param>
        /// <param name="rewards">item.show / item.hide の表示先</param>
        /// <param name="findItemIcon">item.show のキーからアイテムの画像を引く。無ければ null。</param>
        public DialogueStageCommands(
            DialogueBackdrop backdrop,
            DialoguePortraitView portraits = null,
            Action<bool> setWindowHidden = null,
            Func<string, Sprite> findBackground = null,
            DialogueEndingCaption endingCaption = null,
            Func<bool> returnToTitle = null,
            DialogueRewardView rewards = null,
            Func<string, Sprite> findItemIcon = null
        )
        {
            _backdrop = backdrop;
            _portraits = portraits;
            _setWindowHidden = setWindowHidden;
            _findBackground = findBackground;
            _endingCaption = endingCaption;
            _returnToTitle = returnToTitle;
            _rewards = rewards;
            _findItemIcon = findItemIcon;
        }

        /// <summary>コマンドの実行コルーチンを返す。知らないコマンドなら null。</summary>
        public IEnumerator Create(string command, string argument)
        {
            string[] args = SplitArguments(argument);
            switch (command?.Trim().ToLowerInvariant())
            {
                case "window.hide":
                    return Run(() => _setWindowHidden(true));
                case "wait":
                    return Wait(ParseNumber(Arg(args, 0), 0f));
                case "portrait.left.hide":
                    return Run(() => _portraits.SetVisible(DialoguePortraitSide.Left, false));
                case "portrait.right.hide":
                    return Run(() => _portraits.SetVisible(DialoguePortraitSide.Right, false));
                case "portrait.left.obscure":
                    return _portraits.SetObscured(
                        DialoguePortraitSide.Left,
                        true,
                        PortraitFadeSeconds
                    );
                case "portrait.right.obscure":
                    return _portraits.SetObscured(
                        DialoguePortraitSide.Right,
                        true,
                        PortraitFadeSeconds
                    );
                case "portrait.left.reveal":
                    return _portraits.SetObscured(
                        DialoguePortraitSide.Left,
                        false,
                        PortraitFadeSeconds
                    );
                case "portrait.right.reveal":
                    return _portraits.SetObscured(
                        DialoguePortraitSide.Right,
                        false,
                        PortraitFadeSeconds
                    );
                case "background.black":
                    return Run(() => _backdrop.SetColor(Color.black));
                case "background.black.fill":
                    return _backdrop.FadeTo(
                        Color.black,
                        ParseSeconds(Arg(args, 0), DefaultFadeSeconds)
                    );
                case "background.black.clear":
                    return _backdrop.FadeToClear(ParseSeconds(Arg(args, 0), DefaultFadeSeconds));
                case "background.image":
                    return ShowPicture(
                        Arg(args, 0),
                        ParseSeconds(Arg(args, 1), DefaultPictureFadeSeconds)
                    );
                case "item.show":
                    return ShowItem(Arg(args, 0));
                case "item.hide":
                    return HideItem();
                case "ending.caption":
                    return ShowEndingCaption(argument);
                case "game.title":
                    return ReturnToTitle();
                default:
                    return null;
            }
        }

        // 話に出てくるアイテムを、入手演出なし(効果音も、送り入力待ちもなし)で出す。item.hide まで出したままにする。
        private IEnumerator ShowItem(string key)
        {
            if (_rewards == null)
                yield break;
            var sprite = string.IsNullOrEmpty(key) ? null : _findItemIcon?.Invoke(key);
            if (sprite == null)
                Debug.LogWarning(
                    $"[ConversationPanel] アイテム '{key}' の画像が見つかりません(ItemData の icon を確認してください)。"
                );
            _rewards.ShowPinnedItem(sprite);
            yield return _rewards.AnimateItemIn(playSound: false);
        }

        private IEnumerator HideItem()
        {
            if (_rewards == null)
                yield break;
            yield return _rewards.AnimateItemOut();
            _rewards.HideItem();
        }

        private IEnumerator ShowPicture(string key, float seconds)
        {
            var sprite = string.IsNullOrEmpty(key) ? null : _findBackground?.Invoke(key);
            if (sprite == null)
            {
                Debug.LogWarning(
                    $"[ConversationPanel] 背景画像 '{key}' が登録されていません"
                        + "(ConversationPanel の Backgrounds にキーと画像を登録してください)。"
                );
                yield break;
            }
            yield return _backdrop.ShowPicture(sprite, seconds);
        }

        // 引数は「秒数,題名」。題名にカンマを含められるよう、最初のカンマだけで分ける。
        private IEnumerator ShowEndingCaption(string argument)
        {
            if (_endingCaption == null || string.IsNullOrWhiteSpace(argument))
                yield break;
            int comma = argument.IndexOf(',');
            if (comma < 0)
                yield break;
            string text = argument[(comma + 1)..].Trim();
            float seconds = ParseNumber(argument[..comma], DialogueEndingCaption.DefaultSeconds);
            if (text.Length > 0)
                yield return _endingCaption.Show(text, seconds);
        }

        // タイトルへ戻る処理が始まったら、シーンごと消えるまで待つ(続きの台詞や進行度の更新を流さない)。
        private IEnumerator ReturnToTitle()
        {
            if (_returnToTitle != null && _returnToTitle())
                while (true)
                    yield return null;

            Debug.LogWarning("[ConversationPanel] タイトルへ戻れなかったため、そのまま続けます。");
        }

        private static IEnumerator Run(Action action)
        {
            action();
            yield break;
        }

        private static IEnumerator Wait(float seconds)
        {
            yield return new WaitForSecondsRealtime(Mathf.Clamp(seconds, 0f, MaxWaitSeconds));
        }

        private static string[] SplitArguments(string argument)
        {
            if (string.IsNullOrWhiteSpace(argument))
                return Array.Empty<string>();
            string[] parts = argument.Split(',');
            for (int i = 0; i < parts.Length; i++)
                parts[i] = parts[i].Trim();
            return parts;
        }

        private static string Arg(string[] args, int index) =>
            index < args.Length ? args[index] : null;

        private static float ParseNumber(string text, float fallback) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                ? value
                : fallback;

        private static float ParseSeconds(string text, float fallback) =>
            Mathf.Clamp(ParseNumber(text, fallback), 0f, DialogueBackdrop.MaxFadeSeconds);
    }
}
