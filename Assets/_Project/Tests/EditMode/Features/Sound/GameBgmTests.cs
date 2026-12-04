using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 状況から流す BGM（フィールド・戦闘・追跡・なし）を正しく選ぶかの検証。
    /// </summary>
    public sealed class GameBgmTests
    {
        private SoundSet _set;
        private SoundCue _field;
        private SoundCue _battle;
        private SoundCue _chase;

        [SetUp]
        public void SetUp()
        {
            _set = ScriptableObject.CreateInstance<SoundSet>();
            _field = ScriptableObject.CreateInstance<SoundCue>();
            _battle = ScriptableObject.CreateInstance<SoundCue>();
            _chase = ScriptableObject.CreateInstance<SoundCue>();
            TestReflection.SetField(_set, "_fieldBgm", _field);
            TestReflection.SetField(_set, "_battleBgm", _battle);
            TestReflection.SetField(_set, "_chaseBgm", _chase);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_set);
            Object.DestroyImmediate(_field);
            Object.DestroyImmediate(_battle);
            Object.DestroyImmediate(_chase);
        }

        [Test]
        public void Pick_NoPlayer_ReturnsNull()
        {
            Assert.IsNull(GameBgm.Pick(_set, hasPlayer: false, chased: true, inBattle: true));
        }

        [Test]
        public void Pick_Exploring_ReturnsField()
        {
            Assert.AreSame(
                _field,
                GameBgm.Pick(_set, hasPlayer: true, chased: false, inBattle: false)
            );
        }

        [Test]
        public void Pick_InBattle_ReturnsBattle()
        {
            Assert.AreSame(
                _battle,
                GameBgm.Pick(_set, hasPlayer: true, chased: false, inBattle: true)
            );
        }

        [Test]
        public void Pick_InBattleWithoutBattleBgm_ReturnsField()
        {
            TestReflection.SetField(_set, "_battleBgm", null);
            Assert.AreSame(
                _field,
                GameBgm.Pick(_set, hasPlayer: true, chased: false, inBattle: true)
            );
        }

        [Test]
        public void Pick_ChasedWithoutChaseBgm_ReturnsField()
        {
            TestReflection.SetField(_set, "_chaseBgm", null);
            Assert.AreSame(
                _field,
                GameBgm.Pick(_set, hasPlayer: true, chased: true, inBattle: false)
            );
        }

        [Test]
        public void Pick_Chased_TakesPriorityOverBattle()
        {
            Assert.AreSame(
                _chase,
                GameBgm.Pick(_set, hasPlayer: true, chased: true, inBattle: true)
            );
        }
    }
}
