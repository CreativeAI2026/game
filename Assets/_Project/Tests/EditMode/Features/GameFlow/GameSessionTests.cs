using System.Collections.Generic;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// プレイヤーとカメラのリグを1つだけ生成する処理(GameSession)の検証。
    /// EditMode では Application.isPlaying=false のため
    /// DontDestroyOnLoad は呼ばれない(GameSession 側でガード済み)。
    /// </summary>
    public class GameSessionTests
    {
        private readonly List<GameObject> _cleanup = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _cleanup)
                if (go != null)
                    Object.DestroyImmediate(go);
            _cleanup.Clear();
        }

        [Test]
        public void EnsurePlayerRig_NullPrefab_ReturnsNull_NoThrow()
        {
            GameObject result = null;
            Assert.DoesNotThrow(() => result = GameSession.EnsurePlayerRig(null));
            Assert.IsNull(result);
        }

        [Test]
        public void EnsurePlayerRig_WithPrefab_SpawnsInstance()
        {
            var prefab = new GameObject("PlayerRig");
            _cleanup.Add(prefab);

            var spawned = GameSession.EnsurePlayerRig(prefab);

            Assert.IsNotNull(spawned);
            Assert.AreNotSame(prefab, spawned); // テンプレでなく実体が生成される
            Assert.AreEqual("PlayerRig", spawned.name); // "(Clone)" が付かない
            _cleanup.Add(spawned);
        }

        [Test]
        public void EnsurePlayerRig_SecondCall_ReturnsExisting()
        {
            // シーン上のテンプレだと FindWithTag がテンプレ自身を拾うので、本物の Prefab アセットを使う
            var prefab = Resources
                .Load<ResidentBootstrapConfig>(nameof(ResidentBootstrapConfig))
                .PlayerRigPrefab;
            Assert.IsNull(GameObject.FindWithTag("Player"), "前提: シーンにプレイヤーが居ない");

            var first = GameSession.EnsurePlayerRig(prefab);
            _cleanup.Add(first);
            var second = GameSession.EnsurePlayerRig(prefab);

            Assert.AreNotSame(prefab, first, "1回目は Prefab から生成する");
            Assert.AreSame(first, second, "既に Player タグが居れば作らない(連打・タイトル復帰)");
        }

        [Test]
        public void EnsureCameraRig_NullPrefab_ReturnsNull_NoThrow()
        {
            CameraRig result = null;
            Assert.DoesNotThrow(() => result = GameSession.EnsureCameraRig(null));
            Assert.IsNull(result);
        }

        [Test]
        public void EnsureCameraRig_SecondCall_ReturnsExisting()
        {
            // シーン上のテンプレだと Find がテンプレ自身を拾うので、本物の Prefab アセットを使う
            var prefab = Resources
                .Load<ResidentBootstrapConfig>(nameof(ResidentBootstrapConfig))
                .CameraRigPrefab;

            var first = GameSession.EnsureCameraRig(prefab);
            _cleanup.Add(first.gameObject);
            var second = GameSession.EnsureCameraRig(prefab);

            Assert.AreSame(first, second); // 2つ目は作らない
        }
    }
}
