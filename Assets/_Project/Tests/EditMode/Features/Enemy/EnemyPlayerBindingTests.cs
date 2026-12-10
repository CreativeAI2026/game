using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 敵がプレイヤーを生成順に関係なく受け取り、入れ替わりにも追従することの検証。
    /// </summary>
    public sealed class EnemyPlayerBindingTests
    {
        private GameObject _enemyGo;
        private EnemyBaseController _enemy;
        private GameObject _player;

        [SetUp]
        public void SetUp()
        {
            _enemyGo = new GameObject("Enemy");
            _enemy = _enemyGo.AddComponent<EnemyBaseController>();
        }

        [TearDown]
        public void TearDown()
        {
            TestReflection.Invoke(_enemy, "OnDestroy");
            Object.DestroyImmediate(_enemyGo);
            TestPlayer.Destroy(_player);
        }

        [Test]
        public void 敵より後に生成されたプレイヤーを受け取る()
        {
            TestReflection.Invoke(_enemy, "Awake");
            Assert.IsNull(_enemy.Player);

            _player = TestPlayer.Create();

            Assert.AreEqual(_player, _enemy.Player);
        }

        [Test]
        public void 先にいるプレイヤーを起動時に受け取る()
        {
            _player = TestPlayer.Create();

            TestReflection.Invoke(_enemy, "Awake");

            Assert.AreEqual(_player, _enemy.Player);
        }

        [Test]
        public void プレイヤーが外れたら空になる()
        {
            _player = TestPlayer.Create();
            TestReflection.Invoke(_enemy, "Awake");

            TestPlayer.Destroy(_player);
            _player = null;

            Assert.IsNull(_enemy.Player);
        }
    }
}
