using System.Collections;
using System.Text.RegularExpressions;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static CreativeAI.Tests.TestCoroutine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// イベントの進み方を止める command(wait / game.title)の検証。
    /// </summary>
    public class EventFlowCommandsTests
    {
        [TestCase("wait", true)]
        [TestCase("game.title", true)]
        [TestCase("window.hide", false)]
        [TestCase("player.walkTo", false)]
        [TestCase("player.runTo", false)]
        public void Handles_OnlyWaitAndGameTitle(string command, bool expected)
        {
            Assert.AreEqual(expected, EventFlowCommands.Handles(command));
        }

        [TestCase("0")]
        [TestCase("-3")]
        [TestCase("abc")]
        [TestCase(null)]
        public void Wait_WithZeroOrInvalidSeconds_FinishesRightAway(string arg)
        {
            var flow = new EventFlowCommands(() => false);

            Assert.DoesNotThrow(() => Drive(flow.Run("wait", arg)));
        }

        [Test]
        public void GameTitle_WhenTheReturnStarts_KeepsWaitingInsteadOfFinishing()
        {
            int calls = 0;
            var flow = new EventFlowCommands(() =>
            {
                calls++;
                return true;
            });
            IEnumerator routine = flow.Run("game.title", null);

            Assert.IsTrue(routine.MoveNext());
            Assert.IsTrue(routine.MoveNext());

            Assert.AreEqual(1, calls);
        }

        [Test]
        public void GameTitle_WhenTheReturnCannotStart_WarnsAndFinishes()
        {
            var flow = new EventFlowCommands(() => false);
            LogAssert.Expect(LogType.Warning, new Regex("タイトルへ戻れなかった"));

            IEnumerator routine = flow.Run("game.title", null);

            Assert.IsFalse(routine.MoveNext());
        }
    }
}
