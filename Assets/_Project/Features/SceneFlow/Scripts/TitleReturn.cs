using System;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 「プレイを打ち切ってタイトルへ戻る」を、Session を参照できない側(会話の演出コマンドなど)から頼むための窓口。
    /// 実際の処理は Session が <see cref="Handler"/> に登録する。
    /// </summary>
    public static class TitleReturn
    {
        /// <summary>タイトルへ戻る処理。始められたら true を返す。Session が起動時に登録する。</summary>
        public static Func<bool> Handler { get; set; }

        /// <summary>タイトルへ戻る。処理が登録されていない・始められないときは false。</summary>
        public static bool Request() => Handler != null && Handler();
    }
}
