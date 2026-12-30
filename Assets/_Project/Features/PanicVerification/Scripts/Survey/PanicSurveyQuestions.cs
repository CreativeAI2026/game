using System.Collections.Generic;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 全部の戦闘が終わった後に聞くアンケートの質問。焦り度の指標に選び漏れや的外れなものがないかを見るため。
    /// 本人の記憶に頼る答えなので、指標が正しい証拠にはしない（それは記録と振り返りで確かめる）。
    /// </summary>
    public static class PanicSurveyQuestions
    {
        /// <summary>
        /// 聞く順の質問。自由記述は必ず選択肢より先に置く
        /// （選択肢を先に見せると答えが引っ張られ、こちらが思い付いていない操作が出てこなくなるため）。
        /// </summary>
        public static readonly IReadOnlyList<PanicSurveyQuestion> All = new[]
        {
            PanicSurveyQuestion.FreeText(
                "アクションゲームで焦った時、自分はどんな操作をしがちですか？"
            ),
            PanicSurveyQuestion.FreeText(
                "他の人のプレイを見ていて、「焦っているな」と感じるのはどんな操作ですか？"
            ),
            PanicSurveyQuestion.ChooseMany(
                "アクションゲームで焦った時、自分がしがちなものを全部選んでください。",
                "特にない",
                // 今の8つの指標
                "敵に背を向けて逃げ続ける",
                "防御ボタンを何度も押してしまう",
                "狙いが定まらず、照準が行ったり来たりする",
                "壁や物に引っかかって動けなくなる",
                "弓などを構えたのに、撃たずにやめてしまう",
                "攻撃を避けきれず、続けて食らう",
                "使いたい武器にうまく切り替えられない",
                "HPが満タンなのに回復を押してしまう",
                // 指標に無い操作。何にでも印を付ける人を見分け、多く選ばれれば指標に足す候補にする
                "攻撃ボタンを連打する",
                "何もできずに固まる",
                "カメラをぐるぐる回す"
            ),
            PanicSurveyQuestion.ChooseOne(
                "この種のアクションゲームには、どのくらい慣れていますか？",
                "ほとんど遊ばない",
                "たまに遊ぶ",
                "よく遊ぶ",
                "かなりやり込んでいる"
            ),
        };
    }
}
