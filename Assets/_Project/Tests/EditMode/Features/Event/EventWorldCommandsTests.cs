using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 会話UIを介さず状態を動かす command の一覧の検証。
    /// 扉・素材・敵・人物・カメラを動かすものだけを扱い、arg が要るかどうかも見る。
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
        [TestCase(EventShotCamera.FixCommand)]
        [TestCase(EventShotCamera.ReleaseCommand)]
        public void Handles_WorldCommands_IsTrue(string command)
        {
            Assert.IsTrue(EventWorldCommands.Handles(command));
        }

        [TestCase(EventShotCamera.ReleaseCommand, false)]
        [TestCase(EventShotCamera.FixCommand, true)]
        [TestCase(EventCharacterPresence.HideCommand, true)]
        [TestCase(SwingDoor.CloseCommand, true)]
        public void RequiresArg_OnlyTheArglessCommandsDoNot(string command, bool expected)
        {
            Assert.AreEqual(expected, EventWorldCommands.RequiresArg(command));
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
