using System.Runtime.CompilerServices;
using CreativeAI.Gameplay;
using UnityEngine;

[assembly: InternalsVisibleTo("CreativeAI.Tests.EditMode")]
[assembly: InternalsVisibleTo("CreativeAI.Tests.PlayMode")]

namespace CreativeAI.Session
{
    /// <summary>
    /// タイトルの「はじめる / 続きから」と、タイトルへ戻る処理の中身。常駐を作り、フィールドを読み込んでプレイヤーを置く。
    /// 使う Prefab は <see cref="ResidentBootstrapConfig"/> から読む(開発用の直接 Play と同じもの)。
    /// </summary>
    public static class GameStarter
    {
        // 会話の演出コマンド(game.title)など、Session を参照できない側からタイトルへ戻れるようにする。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void RegisterTitleReturn() => TitleReturn.Handler = ReturnToTitle;

        /// <summary>新しいプレイを始めてフィールドへ(所持品はまっさら)。ロード後に開始位置へ置く。</summary>
        public static bool StartNewGame(string sceneName)
        {
            if (!BeginSession(out var config))
                return false;

            SceneLoader.Instance.LoadScene(
                sceneName,
                onSceneActivated: () =>
                {
                    var player = SpawnRigs(config);
                    ShowUi();
                    SpawnPoint.Place(player, NewGameSpawnId());
                }
            );
            return true;
        }

        /// <summary>新しいプレイを始め、セーブを戻してフィールドへ。ロード後にプレイヤーを保存座標へ置く。</summary>
        public static bool ContinueGame(string sceneName)
        {
            if (!BeginSession(out var config))
                return false;

            // 進行度・フラグ・所持品はここで同期復元される(ItemCatalog は Resources 経由でシーン非依存)。
            var data = LoadService.Load();
            if (data == null)
            {
                // 読めなければタイトルに留まるので、作りかけのプレイを捨てる(次の開始で UI が古い状態を見ないように)。
                LeaveSession();
                return false;
            }

            // 座標・現在HP はシーンロード後でないと配置できないため、完了コールバックで復元する。
            SceneLoader.Instance.LoadScene(
                sceneName,
                onSceneActivated: () =>
                {
                    SpawnRigs(config);
                    ShowUi();
                    LoadService.RestorePlayerState(data);
                }
            );
            return true;
        }

        /// <summary>プレイを打ち切ってタイトルへ戻る(ゲームオーバー画面の「終わる」)。始められなければ false。</summary>
        public static bool ReturnToTitle() => LeaveTo(SceneNames.Title);

        /// <summary>プレイを打ち切ってゲームオーバー画面へ移る(プレイヤーが倒れたとき)。始められなければ false。</summary>
        public static bool ShowGameOver() => LeaveTo(SceneNames.GameOver);

        private static bool LeaveTo(string sceneName)
        {
            if (SceneLoader.Instance == null)
            {
                Debug.LogError(
                    $"[GameStarter] SceneLoader が無いため {sceneName} へ移れません(Title から始めてください)。"
                );
                return false;
            }
            SceneLoader.Instance.LoadScene(sceneName, onSceneActivated: LeaveSession);
            return true;
        }

        // プレイの状態を捨て、それを見ている UI・プレイヤーも消す(次の開始で作り直す)。
        // カメラはタイトルのカメラと重なるので消し、次の開始で SpawnRigs が作り直す。
        private static void LeaveSession()
        {
            var player = PlayerRegistry.Current;
            if (player != null)
                Object.Destroy(player.gameObject);
            var cameraRig = Object.FindAnyObjectByType<CameraRig>();
            if (cameraRig != null)
                Object.Destroy(cameraRig.gameObject);
            if (UIManager.Instance != null)
                Object.Destroy(UIManager.Instance.gameObject);
            if (GameModeManager.Instance != null)
                GameModeManager.Instance.ResetToField();
            SessionState.End();
            // プレイ中はカーソルを固定しているので、タイトルのボタンを押せるように戻す。
            Cursor.lockState = CursorLockMode.None;
        }

        // 常駐 UI はタイトルの上に出てしまうので、暗転が降りている間は隠し、読み込みが終わったらここで戻す。
        private static void ShowUi()
        {
            if (UIManager.Instance != null)
                UIManager.Instance.SetVisible(true);
        }

        // はじめからの開始位置。専用の目印(new_game)があればそこ、無いシーンでは start に置く。
        private static string NewGameSpawnId() =>
            SpawnPoint.Find(SpawnPoint.NewGameId) != null
                ? SpawnPoint.NewGameId
                : SpawnPoint.StartId;

        /// <summary>
        /// 空のプレイの状態で新しいプレイを始め、常駐を作る。SceneLoader が居ないか、プレイ中(タイトルへ戻っていない)なら
        /// 何も作らず false。プレイ中に始め直すと、今の UI が古いプレイの状態を見たまま残ってしまうため。
        /// </summary>
        internal static bool BeginSession(out ResidentBootstrapConfig config)
        {
            config = null;
            if (SceneLoader.Instance == null)
            {
                Debug.LogError(
                    "[GameStarter] SceneLoader.Instance is null. Title シーンに PersistentSystems(SceneLoader)がありません。"
                );
                return false;
            }
            if (SessionState.Current != null)
            {
                Debug.LogWarning("[GameStarter] プレイ中のため、新しいプレイを始めません。");
                return false;
            }

            config = ResidentBootstrapConfig.Load();
            SessionState.Begin();
            GameSession.EnsureResidents(config != null ? config.uiRootPrefab : null);
            GameSession.MarkStartedFromTitle();
            if (UIManager.Instance != null)
                UIManager.Instance.SetVisible(false);
            return true;
        }

        // フィールドに入った時点でカメラリグ→プレイヤーリグの順に出し、プレイヤーを返す。
        // タイトルのカメラを掴まないようロード後に出す。プレイヤーは Awake で MainCamera を探すのでカメラが先。
        // タイトルから始めたプレイでだけ、倒れたらゲームオーバー画面へ移す部品をここで付ける(Prefab には付けない)。
        private static GameObject SpawnRigs(ResidentBootstrapConfig config)
        {
            GameSession.EnsureCameraRig(config != null ? config.cameraRigPrefab : null);
            var player = GameSession.EnsurePlayerRig(
                config != null ? config.playerRigPrefab : null
            );
            if (player != null && !player.TryGetComponent(out GameOverOnDeath _))
                player.AddComponent<GameOverOnDeath>();
            return player;
        }
    }
}
