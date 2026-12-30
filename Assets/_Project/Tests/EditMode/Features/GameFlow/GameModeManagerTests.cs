using System.Collections.Generic;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// ゲームモードの状態遷移(探索・会話・戦闘とメニュー)の可否・戻り先・変化通知の検証。
    /// </summary>
    public class GameModeManagerTests
    {
        private GameModeManager _gmm;

        [SetUp]
        public void SetUp() => _gmm = new GameModeManager();

        [Test]
        public void Initially_FieldWithMenuClosed()
        {
            Assert.AreEqual(GameMode.Field, _gmm.Mode);
            Assert.IsFalse(_gmm.IsMenuOpen);
            Assert.IsTrue(_gmm.CanPlayerAct);
        }

        [Test]
        public void Dialogue_StartsFromField_AndEndsBackToField()
        {
            Assert.IsTrue(_gmm.TryStartDialogue());
            Assert.AreEqual(GameMode.Dialogue, _gmm.Mode);

            _gmm.EndDialogue();

            Assert.AreEqual(GameMode.Field, _gmm.Mode);
        }

        [Test]
        public void Dialogue_CannotStart_WhileMenuIsOpenOrInBattle()
        {
            _gmm.TryOpenMenu();
            Assert.IsFalse(_gmm.TryStartDialogue(), "メニュー中は会話を始めない");

            _gmm.CloseMenu();
            _gmm.TryStartBattle();
            Assert.IsFalse(_gmm.TryStartDialogue(), "戦闘中は会話を始めない");
            Assert.AreEqual(GameMode.Battle, _gmm.Mode);
        }

        [Test]
        public void Battle_FromField_ReturnsToField()
        {
            Assert.IsTrue(_gmm.TryStartBattle());

            _gmm.EndBattle();

            Assert.AreEqual(GameMode.Field, _gmm.Mode);
        }

        [Test]
        public void Battle_FromDialogue_ReturnsToDialogue_WithoutPassingField()
        {
            _gmm.TryStartDialogue();
            Assert.IsTrue(_gmm.TryStartBattle());
            var modes = new List<GameMode>();
            _gmm.Changed += () => modes.Add(_gmm.Mode);

            _gmm.EndBattle();

            CollectionAssert.AreEqual(
                new[] { GameMode.Dialogue },
                modes,
                "会話の途中で探索を挟まない"
            );
        }

        [Test]
        public void DialogueEndedDuringItsBattle_ReturnsToFieldAfterBattle()
        {
            _gmm.TryStartDialogue();
            _gmm.TryStartBattle();

            _gmm.EndDialogue(); // 戦闘の途中でイベントが打ち切られた

            Assert.AreEqual(GameMode.Battle, _gmm.Mode);
            _gmm.EndBattle();
            Assert.AreEqual(GameMode.Field, _gmm.Mode);
        }

        [Test]
        public void Menu_OpensOnlyInField_AndKeepsTheMode()
        {
            Assert.IsTrue(_gmm.TryOpenMenu());
            Assert.AreEqual(GameMode.Field, _gmm.Mode, "メニュー中も進行の状態は探索のまま");
            Assert.IsFalse(_gmm.CanPlayerAct);

            _gmm.CloseMenu();
            _gmm.TryStartDialogue();

            Assert.IsFalse(_gmm.TryOpenMenu(), "会話中はメニューを開けない");
            Assert.IsFalse(_gmm.IsMenuOpen);
        }

        [Test]
        public void Battle_WhileMenuIsOpen_StartsAndClosesMenu()
        {
            _gmm.TryOpenMenu();

            Assert.IsTrue(_gmm.TryStartBattle());
            Assert.AreEqual(GameMode.Battle, _gmm.Mode);
            Assert.IsFalse(_gmm.IsMenuOpen, "戦闘が始まったらメニューは閉じる");
        }

        [Test]
        public void Pursued_StaysInField_ButClosesMenuAndBlocksOpeningIt()
        {
            _gmm.TryOpenMenu();

            _gmm.SetPursued(true);

            Assert.IsTrue(_gmm.IsPursued);
            Assert.AreEqual(GameMode.Field, _gmm.Mode, "追われていても探索のまま動ける");
            Assert.IsFalse(_gmm.IsMenuOpen, "追われ始めたらメニューは閉じる");
            Assert.IsFalse(_gmm.TryOpenMenu(), "追われている間はメニューを開けない");

            _gmm.SetPursued(false);

            Assert.IsTrue(_gmm.TryOpenMenu(), "追われなくなれば開ける");
        }

        [Test]
        public void SetPursued_NotifiesOnlyWhenChanged()
        {
            int calls = 0;
            _gmm.Changed += () => calls++;

            _gmm.SetPursued(true);
            _gmm.SetPursued(true);
            _gmm.SetPursued(false);

            Assert.AreEqual(2, calls);
        }

        [Test]
        public void AfterBattle_LastsUntilNextBattle()
        {
            Assert.IsFalse(_gmm.IsAfterBattle, "まだ戦っていない");

            _gmm.TryStartBattle();
            Assert.IsFalse(_gmm.IsAfterBattle);

            _gmm.EndBattle();
            Assert.IsTrue(_gmm.IsAfterBattle);

            _gmm.TryStartBattle();
            Assert.IsFalse(_gmm.IsAfterBattle, "次の戦闘では攻撃が効く");
        }

        [Test]
        public void AfterBattle_EndsWhenPursued()
        {
            _gmm.TryStartBattle();
            _gmm.EndBattle();

            _gmm.SetPursued(true);

            Assert.IsFalse(_gmm.IsAfterBattle, "追ってくる敵の攻撃は効く");
        }

        [Test]
        public void AfterBattle_DoesNotStartWhilePursued()
        {
            _gmm.SetPursued(true);
            _gmm.TryStartBattle();

            _gmm.EndBattle();

            Assert.IsFalse(_gmm.IsAfterBattle, "追ってくる敵が残っている");
        }

        [Test]
        public void RequestsThatChangeNothing_DoNotNotify()
        {
            _gmm.TryOpenMenu();
            int calls = 0;
            _gmm.Changed += () => calls++;

            _gmm.TryOpenMenu(); // 開いたまま切り替え
            _gmm.EndBattle(); // 戦闘していない

            Assert.AreEqual(0, calls);
        }
    }
}
