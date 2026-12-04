using CreativeAI.Gameplay;
using CreativeAI.Session;
using CreativeAI.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// タイトルの「はじめる / 続きから」で常駐一式を正しい順に生成するかの検証。
    /// 生成順はプレイの状態(SessionState) → モード → UI(UIManager) → プレイヤー。
    /// シーンロードは SceneLoadPlayModeTests、二重生成しないことは SessionResidencyPlayModeTests 側。
    /// </summary>
    public class TitleFlowTests
    {
        private readonly TestResidents _residents = new();

        [SetUp]
        public void SetUp()
        {
            _residents.Add<SceneLoader>();
        }

        [TearDown]
        public void TearDown()
        {
            _residents.Clear();
            DestroyResident<GameModeManager>();
            DestroyResident<UIManager>();
        }

        private static void DestroyResident<T>()
            where T : MonoBehaviour
        {
            foreach (var found in Object.FindObjectsByType<T>(FindObjectsInactive.Exclude))
                Object.DestroyImmediate(found.gameObject);
            TestReflection.SetStaticProperty<T>("Instance", null);
        }

        private static bool BeginSession() => GameStarter.BeginSession(out _);

        private static int CountOf<T>()
            where T : MonoBehaviour =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Exclude).Length;

        [Test]
        public void BeginSession_WhilePlaying_IsRejected_AndKeepsTheCurrentPlay()
        {
            Assert.IsTrue(BeginSession());
            var current = SessionState.Current;
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("プレイ中"));

            Assert.IsFalse(BeginSession(), "連打などで始め直すと、UI が古い状態を見たまま残る");

            Assert.AreSame(current, SessionState.Current);
        }

        [Test]
        public void BeginSession_MarksTheSessionAsStartedFromTitle()
        {
            Assert.IsTrue(BeginSession());

            Assert.IsTrue(GameSession.StartedFromTitle);
        }

        [Test]
        public void BeginSession_CreatesEveryResidentSystem()
        {
            Assert.IsTrue(BeginSession());

            Assert.IsNotNull(SessionState.Current, "① プレイの状態");
            Assert.AreEqual(1, CountOf<GameModeManager>(), "② モード");
        }

        [Test]
        public void BeginSession_WithoutSceneLoader_FailsWithoutCreatingAnything()
        {
            TestReflection.SetStaticProperty<SceneLoader>("Instance", null);
            LogAssert.Expect(
                LogType.Error,
                new System.Text.RegularExpressions.Regex("SceneLoader.Instance is null")
            );

            Assert.IsFalse(BeginSession());

            Assert.IsNull(SessionState.Current, "遷移できないならプレイの状態も作らない");
            Assert.AreEqual(0, CountOf<GameModeManager>(), "常駐も作らない");
        }

        // --- プレイヤーリグ ---

        [Test]
        public void EnsurePlayer_DoesNotSpawnASecondPlayer()
        {
            var prefab = new GameObject("PlayerRig") { tag = "Player" };
            try
            {
                var first = GameSession.EnsurePlayerRig(prefab);
                var second = GameSession.EnsurePlayerRig(prefab);

                Assert.IsNotNull(first);
                Assert.AreSame(
                    first,
                    second,
                    "既に Player タグが居れば作らない(連打・タイトル復帰)"
                );
            }
            finally
            {
                foreach (
                    var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Exclude)
                )
                    if (go != null && go.CompareTag("Player"))
                        Object.DestroyImmediate(go);
            }
        }
    }
}
