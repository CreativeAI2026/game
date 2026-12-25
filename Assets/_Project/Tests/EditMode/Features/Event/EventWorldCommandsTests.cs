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
        [TestCase(SwingDoor.OpenCommand)]
        [TestCase(CraftMaterialCheck.Command)]
        [TestCase(FieldEventEnemy.AppearCommand)]
        [TestCase(FieldEventEnemy.VanishCommand)]
        [TestCase(BattleEncounter.ClearCommand)]
        [TestCase(EventCharacterCommands.HideCommand)]
        [TestCase(EventCharacterCommands.ShowCommand)]
        [TestCase(EventCharacterCommands.MoveToCommand)]
        [TestCase(EventCharacterCommands.PlayCommand)]
        [TestCase(EventCharacterCommands.AppearAtCommand)]
        [TestCase(EventShotCamera.FixCommand)]
        [TestCase(EventShotCamera.ReleaseCommand)]
        [TestCase(EventPlayerStance.ReadyCommand)]
        [TestCase(EventPlayerStance.ReadyEndCommand)]
        public void Handles_WorldCommands_IsTrue(string command)
        {
            Assert.IsTrue(EventWorldCommands.Handles(command));
        }

        [TestCase(EventShotCamera.ReleaseCommand, false)]
        [TestCase(EventShotCamera.FixCommand, true)]
        [TestCase(EventCharacterCommands.HideCommand, true)]
        [TestCase(SwingDoor.CloseCommand, true)]
        [TestCase(SwingDoor.OpenCommand, true)]
        [TestCase(EventPlayerStance.ReadyCommand, false)]
        [TestCase(EventPlayerStance.ReadyEndCommand, false)]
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
