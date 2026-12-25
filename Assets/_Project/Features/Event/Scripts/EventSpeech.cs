using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 会話でいま話している人(台詞の立ち絵)と、話す動きの強さ。<see cref="EventPlayer"/> が台詞を出す間だけ載せ、
    /// <see cref="EventTalkMotion"/> が立ち絵の名前の頭(aoi_ など)で自分の番かを見て体を動かす。
    /// 強さは出だしで上がり、台詞の長さぶん話したら(表示が残っていても)、または送ったら少しかけて下がる。
    /// </summary>
    public static class EventSpeech
    {
        // 動き始めてから全力になるまで・止め始めてから止まるまでの秒数
        private const float RiseSeconds = 0.15f;
        private const float FallSeconds = 0.25f;

        // 1 文字を話す秒数と、話す時間の下限・上限
        private const float SecondsPerChar = 0.08f;
        private const float MinTalkSeconds = 0.8f;
        private const float MaxTalkSeconds = 4f;

        private static string _portrait; // 最後に話し始めた台詞の立ち絵(送ったあとも止まるまで持つ)
        private static float _startedAt;
        private static float _talkSeconds;
        private static float _endedAt = float.PositiveInfinity; // 送った時刻。表示中は無限

        /// <summary>最後に話し始めた台詞ごとに変わる値(身振りの出方を台詞ごとに変えるのに使う)。</summary>
        public static float LineSeed => _startedAt;

        /// <summary>いま表示している台詞の立ち絵。台詞を出していなければ null。</summary>
        public static string CurrentPortrait { get; private set; }

        /// <summary>最後に話し始めた台詞の立ち絵。送ったあとも、動きが止まるまで持つ。</summary>
        public static string LinePortrait => _portrait;

        /// <summary>台詞を話し終えるまでの秒数(文字数から決める)。</summary>
        public static float TalkSeconds(string text) =>
            Mathf.Clamp((text?.Length ?? 0) * SecondsPerChar, MinTalkSeconds, MaxTalkSeconds);

        /// <summary>台詞を出し始めた。</summary>
        public static void Begin(string portrait, string text, float now)
        {
            _portrait = portrait;
            CurrentPortrait = portrait;
            _startedAt = now;
            _talkSeconds = TalkSeconds(text);
            _endedAt = float.PositiveInfinity;
        }

        /// <summary>台詞を送った(または打ち切った)。動きは少しかけて止まる。</summary>
        public static void End(float now)
        {
            CurrentPortrait = null;
            _endedAt = Mathf.Min(_endedAt, now);
        }

        /// <summary>
        /// 立ち絵の名前が <paramref name="portraitPrefix"/> で始まる人が話している(止まりかけも含む)なら true。
        /// <paramref name="weight"/> は動きの強さ(0〜1)、<paramref name="elapsed"/> は話し始めてからの秒数。
        /// </summary>
        public static bool TryGet(
            string portraitPrefix,
            float now,
            out float weight,
            out float elapsed
        )
        {
            weight = 0f;
            elapsed = now - _startedAt;
            if (
                string.IsNullOrEmpty(portraitPrefix)
                || string.IsNullOrEmpty(_portrait)
                || !_portrait.StartsWith(portraitPrefix, System.StringComparison.Ordinal)
            )
                return false;

            var stopAt = Mathf.Min(_startedAt + _talkSeconds, _endedAt);
            var fall = now <= stopAt ? 1f : 1f - (now - stopAt) / FallSeconds;
            if (fall <= 0f)
                return false;
            weight = Mathf.Clamp01(elapsed / RiseSeconds) * fall;
            return true;
        }

        /// <summary>テストや Play の繰り返しで持ち越さないよう、話していない状態へ戻す。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetState()
        {
            _portrait = null;
            CurrentPortrait = null;
            _startedAt = 0f;
            _talkSeconds = 0f;
            _endedAt = float.PositiveInfinity;
        }
    }
}
