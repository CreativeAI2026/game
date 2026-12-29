using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// command ステップのうち、会話UIの演出コマンド(立ち絵・背景・ウィンドウ・話に出るアイテム・エンディングの題名)を実行する。
    /// 書けるコマンド名は <see cref="Names"/> の1か所にまとめ、取り込みもこれを見る。背景画像が未登録なら警告だけ出して続行する。
    /// </summary>
    internal sealed class DialogueStageCommands
    {
        public const float DefaultFadeSeconds = 1f;
        public const float DefaultPictureFadeSeconds = 0.5f;

        private const float PortraitFadeSeconds = 0.5f;

        // コマンド名 → 実行(引数は、カンマで分けた引数と元の文字列)。
        private static readonly Dictionary<
            string,
            Func<DialogueStageCommands, string[], string, IEnumerator>
        > Handlers = new(StringComparer.Ordinal)
        {
            ["window.hide"] = (c, _, _) => Run(() => c._setWindowHidden(true)),
            ["portrait.left.hide"] = (c, _, _) =>
                Run(() => c._portraits.SetVisible(DialoguePortraitSide.Left, false)),
            ["portrait.right.hide"] = (c, _, _) =>
                Run(() => c._portraits.SetVisible(DialoguePortraitSide.Right, false)),
            ["portrait.left.obscure"] = (c, _, _) =>
                c._portraits.SetObscured(DialoguePortraitSide.Left, true, PortraitFadeSeconds),
            ["portrait.right.obscure"] = (c, _, _) =>
                c._portraits.SetObscured(DialoguePortraitSide.Right, true, PortraitFadeSeconds),
            ["portrait.left.reveal"] = (c, _, _) =>
                c._portraits.SetObscured(DialoguePortraitSide.Left, false, PortraitFadeSeconds),
            ["portrait.right.reveal"] = (c, _, _) =>
                c._portraits.SetObscured(DialoguePortraitSide.Right, false, PortraitFadeSeconds),
            ["background.black"] = (c, _, _) => Run(() => c._backdrop.SetColor(Color.black)),
            ["background.black.fill"] = (c, args, _) =>
                c._backdrop.FadeTo(Color.black, ParseSeconds(Arg(args, 0), DefaultFadeSeconds)),
            ["background.black.clear"] = (c, args, _) =>
                c._backdrop.FadeToClear(ParseSeconds(Arg(args, 0), DefaultFadeSeconds)),
            ["background.image"] = (c, args, _) =>
                c.ShowPicture(Arg(args, 0), ParseSeconds(Arg(args, 1), DefaultPictureFadeSeconds)),
            ["item.show"] = (c, args, _) => c.ShowItem(Arg(args, 0)),
            ["item.hide"] = (c, _, _) => c.HideItem(),
            ["ending.caption"] = (c, _, argument) => c.ShowEndingCaption(argument),
        };

        // arg が無いと何も起きないコマンド(キーを引く系)。取り込みで書き忘れを弾く。
        private static readonly HashSet<string> ArgRequired = new(StringComparer.Ordinal)
        {
            "background.image",
            "item.show",
            "ending.caption",
        };

        /// <summary>演出コマンドの名前の一覧。</summary>
        public static IReadOnlyCollection<string> Names => Handlers.Keys;

        /// <summary>command が演出コマンドで、arg が必須か。</summary>
        public static bool RequiresArg(string command) => ArgRequired.Contains(command);

        private readonly DialogueBackdrop _backdrop;
        private readonly DialoguePortraitView _portraits;
        private readonly Action<bool> _setWindowHidden;
        private readonly Func<string, Sprite> _findBackground;
        private readonly DialogueEndingCaption _endingCaption;
        private readonly DialogueRewardView _rewards;
        private readonly Func<string, Sprite> _findItemIcon;

        /// <param name="portraits">portrait.* の対象</param>
        /// <param name="setWindowHidden">window.hide で呼ぶ</param>
        /// <param name="findBackground">background.image のキーから背景画像を引く。無ければ null。</param>
        /// <param name="endingCaption">ending.caption の表示先</param>
        /// <param name="rewards">item.show / item.hide の表示先</param>
        /// <param name="findItemIcon">item.show のキーからアイテムの画像を引く。無ければ null。</param>
        public DialogueStageCommands(
            DialogueBackdrop backdrop,
            DialoguePortraitView portraits = null,
            Action<bool> setWindowHidden = null,
            Func<string, Sprite> findBackground = null,
            DialogueEndingCaption endingCaption = null,
            DialogueRewardView rewards = null,
            Func<string, Sprite> findItemIcon = null
        )
        {
            _backdrop = backdrop;
            _portraits = portraits;
            _setWindowHidden = setWindowHidden;
            _findBackground = findBackground;
            _endingCaption = endingCaption;
            _rewards = rewards;
            _findItemIcon = findItemIcon;
        }

        /// <summary>コマンドの実行コルーチンを返す。知らないコマンドなら null。</summary>
        public IEnumerator Create(string command, string argument)
        {
            string name = command?.Trim().ToLowerInvariant();
            if (name == null || !Handlers.TryGetValue(name, out var handler))
                return null;
            return handler(this, SplitArguments(argument), argument);
        }

        // 話に出てくるアイテムを、入手演出なし(効果音も、送り入力待ちもなし)で出す。item.hide まで出したままにする。
        private IEnumerator ShowItem(string key)
        {
            if (_rewards == null)
                yield break;
            var sprite = string.IsNullOrEmpty(key) ? null : _findItemIcon?.Invoke(key);
            if (sprite == null)
                Debug.LogWarning(
                    $"[DialogueStageCommands] アイテム '{key}' の画像が見つかりません(ItemData の icon を確認してください)。"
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
                    $"[DialogueStageCommands] 背景画像 '{key}' が登録されていません"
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

        private static IEnumerator Run(Action action)
        {
            action();
            yield break;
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
