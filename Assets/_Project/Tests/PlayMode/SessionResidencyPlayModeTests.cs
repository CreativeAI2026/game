using System.Collections;
using CreativeAI.Gameplay;
using CreativeAI.Session;
using CreativeAI.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CreativeAI.Tests.PlayMode
{
    /// <summary>
    /// タイトルから常駐一式(プレイの状態・モード・UI・プレイヤー)を組み立て、タイトルへ戻って捨てる流れの検証。
    /// Awake で立つ Instance(二重生成ガード)とシーンの読み込みに依存するため PlayMode で回す。
    /// </summary>
    public class SessionResidencyPlayModeTests
    {
        private GameObject _sceneLoaderGo;

        [SetUp]
        public void SetUp()
        {
            _sceneLoaderGo = new GameObject("PersistentSystems");
            _sceneLoaderGo.AddComponent<SceneLoader>();
        }

        [UnityTearDown]
        public IEnumerator TearDownRoutine()
        {
            DestroyResident<GameModeManager>();
            DestroyResident<UIManager>();
            Object.Destroy(_sceneLoaderGo);
            yield return null; // Destroy の反映を待つ(次のテストへ持ち越さない)
        }

        private static void DestroyResident<T>()
            where T : MonoBehaviour
        {
            foreach (var found in Object.FindObjectsByType<T>(FindObjectsInactive.Exclude))
                Object.Destroy(found.gameObject);
        }

        private static int CountOf<T>()
            where T : MonoBehaviour =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Exclude).Length;

        [UnityTest]
        public IEnumerator EnsureResidents_PublishesTheSessionAndManagers()
        {
            // プレイヤーは GameModeManager を購読するので、先に立っている必要がある。
            GameSession.EnsureResidents(null);
            yield return null; // Awake で Instance が立つ

            Assert.IsNotNull(GameModeManager.Instance, "モードの単一ソース");
            Assert.IsNotNull(SessionState.Current, "プレイの状態");
        }

        [UnityTest]
        public IEnumerator EnsureResidents_DoubleCall_KeepsASingleInstance()
        {
            GameSession.EnsureResidents(null);
            yield return null;
            var session = SessionState.Current;

            GameSession.EnsureResidents(null);
            yield return null;

            Assert.AreSame(session, SessionState.Current, "同じプレイの状態を使い回す");
            Assert.AreEqual(1, CountOf<GameModeManager>());
        }

        [UnityTest]
        public IEnumerator ReturnToTitle_LoadsTitle_AndDiscardsThePlay()
        {
            Assert.IsTrue(GameStarter.BeginSession(out var config));
            var cameraRig = GameSession.EnsureCameraRig(config.cameraRigPrefab);
            var player = GameSession.EnsurePlayerRig(config.playerRigPrefab);
            var ui = UIManager.Instance;
            yield return null;

            GameStarter.ReturnToTitle();
            yield return PlayModeWait.Until(
                () => player == null && cameraRig == null && ui == null,
                "プレイヤー・カメラ・UI を次の開始へ持ち越さない"
            );

            Assert.AreEqual(
                "Title",
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name
            );
            Assert.IsNull(PlayerRegistry.Current);
            Assert.IsNull(SessionState.Current, "プレイの状態も捨てる");
        }

        [UnityTest]
        public IEnumerator BeginSession_AfterReturningToTitle_StartsAFreshPlayWithAFreshUi()
        {
            Assert.IsTrue(GameStarter.BeginSession(out _));
            var previousUi = UIManager.Instance;
            SessionState.Current.Progress.AdvanceTo(5);
            SessionState.Current.Progress.SetFlag("hero_choice", "same");

            GameStarter.ReturnToTitle();
            yield return PlayModeWait.Until(() => previousUi == null, "前のプレイの UI を消す");

            Assert.IsTrue(GameStarter.BeginSession(out _));
            yield return null;

            Assert.AreEqual(0, SessionState.Current.Progress.Progress, "進行度は 0 から");
            Assert.AreEqual(string.Empty, SessionState.Current.Progress.GetFlag("hero_choice"));
            Assert.IsNotNull(UIManager.Instance, "UI は作り直す");
        }

        [UnityTest]
        public IEnumerator ShowGameOver_LoadsGameOver_AndRemovesThePlayerAndCamera()
        {
            Assert.IsTrue(GameStarter.BeginSession(out var config));
            var cameraRig = GameSession.EnsureCameraRig(config.cameraRigPrefab);
            var player = GameSession.EnsurePlayerRig(config.playerRigPrefab);
            yield return null;

            Assert.IsTrue(GameStarter.ShowGameOver());
            yield return PlayModeWait.Until(
                () => player == null && cameraRig == null,
                "倒れたプレイヤーとカメラを次の開始へ持ち越さない"
            );

            Assert.AreEqual(
                "GameOver",
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name
            );
            Assert.IsNull(PlayerRegistry.Current);
        }

        [UnityTest]
        public IEnumerator Residents_SurviveASceneLoad()
        {
            // プレイの状態と常駐は、フィールド間のエリア遷移をまたぐ。
            GameSession.EnsureResidents(null);
            yield return null;
            var session = SessionState.Current;
            var mode = GameModeManager.Instance;

            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Title");

            Assert.AreSame(session, SessionState.Current, "プレイの状態はシーンをまたいで生き残る");
            Assert.AreSame(mode, GameModeManager.Instance, "モードもまたぐ");
        }
    }
}
