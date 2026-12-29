using System;
using System.Collections;
using System.Globalization;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 会話イベントの command のうち、イベントの進み方を止めるもの(待つ・タイトルへ戻る)を実行する。
    /// 画面の演出ではないので、会話UIではなくここで扱う。
    /// </summary>
    public sealed class EventFlowCommands
    {
        /// <summary>arg の秒数だけ待つ command 名。画面は止めずに、次のステップへ進むのを待たせる。</summary>
        public const string WaitCommand = "wait";

        /// <summary>タイトルへ戻る command 名。戻り始めたら、続きのステップは流さない。</summary>
        public const string TitleCommand = "game.title";

        /// <summary>wait で待てる秒数の上限。範囲外は 0〜この秒数に丸める。</summary>
        public const float MaxWaitSeconds = 10f;

        private readonly Func<bool> _returnToTitle;

        /// <param name="returnToTitle">game.title で呼ぶ。タイトルへ戻る処理を始められたら true を返す。null なら本番の処理。</param>
        public EventFlowCommands(Func<bool> returnToTitle = null)
        {
            _returnToTitle = returnToTitle ?? GameStarter.ReturnToTitle;
        }

        /// <summary>command がここで扱うものか。</summary>
        public static bool Handles(string command) =>
            command == WaitCommand || command == TitleCommand;

        /// <summary>command を実行する。<see cref="Handles"/> が true のものだけ渡す。</summary>
        public IEnumerator Run(string command, string arg) =>
            command == WaitCommand ? Wait(arg) : ReturnToTitle();

        private static IEnumerator Wait(string arg)
        {
            float seconds = float.TryParse(
                arg?.Trim(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out float value
            )
                ? value
                : 0f;
            yield return new WaitForSecondsRealtime(Mathf.Clamp(seconds, 0f, MaxWaitSeconds));
        }

        // タイトルへ戻る処理が始まったら、シーンごと消えるまで待つ(続きの台詞や進行度の更新を流さない)。
        private IEnumerator ReturnToTitle()
        {
            if (_returnToTitle())
                while (true)
                    yield return null;

            Debug.LogWarning("[EventFlowCommands] タイトルへ戻れなかったため、そのまま続けます。");
        }
    }
}
