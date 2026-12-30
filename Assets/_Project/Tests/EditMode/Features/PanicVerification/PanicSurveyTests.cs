using System.Linq;
using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 検証用ビルドのアンケートの、質問の順番・選択の外れ方・答えの書き出しの検証。
    /// </summary>
    public class PanicSurveyTests
    {
        private static readonly PanicSurveyQuestion Many = PanicSurveyQuestion.ChooseMany(
            "複数",
            "特にない",
            "A",
            "B"
        );

        [Test]
        public void 自由記述は選択肢のある質問より先に聞く()
        {
            bool[] isFreeText = PanicSurveyQuestions.All.Select(q => q.IsFreeText).ToArray();

            CollectionAssert.AreEqual(isFreeText.OrderByDescending(x => x), isFreeText);
        }

        [Test]
        public void 特にないと他の選択肢は同時に選べない()
        {
            var answer = new PanicSurveyAnswer(Many);
            answer.Toggle("A");
            answer.Toggle("B");
            Assert.That(answer.IsSelected("A") && answer.IsSelected("B"));

            answer.Toggle("特にない");
            Assert.That(answer.IsSelected("A") || answer.IsSelected("B"), Is.False);

            answer.Toggle("A");
            Assert.That(answer.IsSelected("特にない"), Is.False);
        }

        [Test]
        public void 一つだけ選ぶ質問は後から押したものに変わる()
        {
            var answer = new PanicSurveyAnswer(PanicSurveyQuestion.ChooseOne("一つ", "A", "B"));
            answer.Toggle("A");
            answer.Toggle("B");

            Assert.That(answer.IsSelected("A"), Is.False);
            Assert.That(answer.IsSelected("B"));
        }

        [Test]
        public void 選ばなかった選択肢と未回答も書き出す()
        {
            var chosen = new PanicSurveyAnswer(Many) { Text = "その他の文" };
            chosen.Toggle("A");
            var empty = new PanicSurveyAnswer(PanicSurveyQuestion.FreeText("自由"));

            Assert.That(
                PanicSurveyFile.BuildCsv(new[] { chosen, empty }),
                Is.EqualTo(
                    "question,item,answer\r\n"
                        + "複数,A,選んだ\r\n"
                        + "複数,B,選ばなかった\r\n"
                        + "複数,特にない,選ばなかった\r\n"
                        + "複数,その他,その他の文\r\n"
                        + "自由,自由記述,未回答\r\n"
                )
            );
        }

        [Test]
        public void 自由記述の改行やカンマで列がずれない()
        {
            var answer = new PanicSurveyAnswer(PanicSurveyQuestion.FreeText("自由"))
            {
                Text = "連打,\n\"逃げ\"",
            };

            StringAssert.Contains(
                "自由,自由記述,\"連打,\n\"\"逃げ\"\"\"\r\n",
                PanicSurveyFile.BuildCsv(new[] { answer })
            );
        }
    }
}
