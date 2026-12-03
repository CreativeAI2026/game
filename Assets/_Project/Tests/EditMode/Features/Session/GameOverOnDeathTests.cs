using CreativeAI.Gameplay;
using CreativeAI.Session;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// プレイヤーが倒れたらゲームオーバー画面へ移し始めることの検証。
    /// </summary>
    public sealed class GameOverOnDeathTests
    {
        private GameObject _player;
        private PlayerStatus _status;
        private PlayerParameterData _parameters;
        private GameOverOnDeath _gameOver;

        [SetUp]
        public void SetUp()
        {
            _player = new GameObject("Player");
            _status = _player.AddComponent<PlayerStatus>();
            // 被ダメージの計算に素のステータスが要る(Prefab なしで作るのでここで渡す)。
            _parameters = ScriptableObject.CreateInstance<PlayerParameterData>();
            TestReflection.SetField(_status, "_playerData", _parameters);

            _gameOver = _player.AddComponent<GameOverOnDeath>();
            // EditMode では Awake / OnEnable が自動で走らないので、自分で呼んで購読を始める。
            TestReflection.Invoke(_gameOver, "Awake");
            TestReflection.Invoke(_gameOver, "OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            TestReflection.Invoke(_gameOver, "OnDisable");
            Object.DestroyImmediate(_player);
            Object.DestroyImmediate(_parameters);
        }

        [Test]
        public void Alive_DoesNotStartGameOver()
        {
            Assert.IsFalse(IsStarted());
        }

        [Test]
        public void Died_StartsGameOver()
        {
            Kill();

            Assert.IsTrue(IsStarted(), "倒れる動きを見せてからゲームオーバー画面へ移し始める");
        }

        // 倒れるまでダメージを与える(持続ダメージ扱いにして無敵時間に止められないようにする)。
        private void Kill() => _status.TakeDamage(float.MaxValue, false, suppressFlinch: true);

        private bool IsStarted() => TestReflection.GetField<bool>(_gameOver, "_started");
    }
}
