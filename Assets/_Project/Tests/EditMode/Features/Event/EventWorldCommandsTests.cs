using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 会話UIを介さず状態を動かす command の一覧が、扉を閉じる・素材を調べる・敵や人物を出し入れするものだけを扱うことの検証。
    /// </summary>
    public class EventWorldCommandsTests
    {
        [TestCase(SwingDoor.CloseCommand)]
        [TestCase(CraftMaterialCheck.Command)]
        [TestCase(FieldEventEnemy.AppearCommand)]
        [TestCase(FieldEventEnemy.VanishCommand)]
        [TestCase(EventCharacterPresence.HideCommand)]
        [TestCase(EventCharacterPresence.ShowCommand)]
        [TestCase(EventCharacterPresence.MoveToCommand)]
        public void Handles_WorldCommands_IsTrue(string command)
        {
            Assert.IsTrue(EventWorldCommands.Handles(command));
        }

        [TestCase(EventPlayerMovement.WalkCommand)]
        [TestCase("background.fill")]
        [TestCase("")]
        public void Handles_OtherCommands_IsFalse(string command)
        {
            Assert.IsFalse(EventWorldCommands.Handles(command));
        }
    }
}
