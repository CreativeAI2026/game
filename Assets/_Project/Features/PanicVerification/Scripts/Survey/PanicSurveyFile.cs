using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// アンケートの答えを、記録と同じフォルダに CSV で書く。1行が1項目で、選択肢は選ばなかったものも書く。
    /// 戦闘の記録（play_*.csv）の集計に混ざらないよう、名前の始まりを変えている。
    /// </summary>
    public sealed class PanicSurveyFile
    {
        private const string NamePrefix = "survey_";
        private const string Selected = "選んだ";
        private const string NotSelected = "選ばなかった";
        private const string NotAnswered = "未回答";
        private const string FreeTextItem = "自由記述";
        private const string OtherItem = "その他";

        private readonly string _path;

        public PanicSurveyFile(string directory)
        {
            _path = Path.Combine(directory, $"{NamePrefix}{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        }

        /// <summary>このフォルダで、もうアンケートに答えたか（もう一度遊んだ人に二度聞かないため）。</summary>
        public static bool Exists(string directory) =>
            Directory.EnumerateFiles(directory, NamePrefix + "*.csv").Any();

        /// <summary>ここまでの答えを書く。1問ごとに呼び、途中で閉じられても答えた分を残す。</summary>
        public void Save(IEnumerable<PanicSurveyAnswer> answers)
        {
            try
            {
                // Excel で文字化けしないよう BOM 付き UTF-8 で書く
                File.WriteAllText(_path, BuildCsv(answers), new UTF8Encoding(true));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[アンケート] 答えを書けませんでした: {_path}\n{e.Message}");
            }
        }

        /// <summary>答えを CSV の文にする。</summary>
        public static string BuildCsv(IEnumerable<PanicSurveyAnswer> answers)
        {
            var csv = new StringBuilder("question,item,answer\r\n");
            foreach (PanicSurveyAnswer answer in answers)
            {
                PanicSurveyQuestion question = answer.Question;
                if (question.IsFreeText || answer.IsEmpty)
                {
                    AppendRow(
                        csv,
                        question,
                        question.IsFreeText ? FreeTextItem : string.Empty,
                        answer.IsEmpty ? NotAnswered : answer.Text.Trim()
                    );
                    continue;
                }

                foreach (string choice in question.Choices)
                    AppendChoice(csv, answer, choice);
                if (question.NoneChoice != null)
                    AppendChoice(csv, answer, question.NoneChoice);
                if (!string.IsNullOrWhiteSpace(answer.Text))
                    AppendRow(csv, question, OtherItem, answer.Text.Trim());
            }
            return csv.ToString();
        }

        private static void AppendChoice(
            StringBuilder csv,
            PanicSurveyAnswer answer,
            string choice
        ) =>
            AppendRow(
                csv,
                answer.Question,
                choice,
                answer.IsSelected(choice) ? Selected : NotSelected
            );

        private static void AppendRow(
            StringBuilder csv,
            PanicSurveyQuestion question,
            string item,
            string answer
        ) =>
            csv.Append(PanicSessionLogger.EscapeCell(question.Text))
                .Append(',')
                .Append(PanicSessionLogger.EscapeCell(item))
                .Append(',')
                .Append(PanicSessionLogger.EscapeCell(answer))
                .Append("\r\n");
    }
}
