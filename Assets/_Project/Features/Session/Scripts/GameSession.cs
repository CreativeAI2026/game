using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 1回のプレイ(「はじめる/続きから」〜タイトルに戻るまで)の間ずっと残る常駐一式を作る(冪等)。
    /// タイトルからの開始(<see cref="GameStarter"/>)と、開発用の直接 Play(DevTools の FieldDevBootstrap)が同じ手順を通る。
    /// </summary>
    public static class GameSession
    {
        /// <summary>
        /// 常駐を生成順どおりに作る。既に在るものはそのまま使う。
        /// 順番: プレイの状態(<see cref="SessionState"/>) → UI
        /// (UI はプレイの状態を購読し、会話UIは UIManager が子から見つけるため)。
        /// カメラリグ・プレイヤーリグはタイトルのカメラと重ならないようフィールドに入ってから
        /// <see cref="EnsureCameraRig"/> → <see cref="EnsurePlayerRig"/> の順で別に呼ぶ。
        /// </summary>
        public static void EnsureResidents(GameObject uiRootPrefab)
        {
            if (SessionState.Current == null)
                SessionState.Begin();
            UIManager.EnsureResident(uiRootPrefab);
        }

        /// <summary>
        /// プレイヤーリグを1体だけ生成して常駐させ、それを返す。Player タグが既に居ればそれを返す。
        /// Prefab 未割当なら警告して null(フィールドは読み込めるがプレイヤーは出ない)。
        /// 常駐とカメラリグの後に呼ぶ(プレイヤーはプレイの状態を読み、
        /// Awake で MainCamera を探すため)。
        /// </summary>
        public static GameObject EnsurePlayerRig(GameObject prefab)
        {
            var existing = GameObject.FindWithTag("Player");
            if (existing != null)
                return existing;

            if (prefab == null)
            {
                Debug.LogWarning(
                    "[GameSession] playerRigPrefab が未割当です。PlayerRig Prefab を Inspector にドラッグしてください。"
                );
                return null;
            }

            var player = Object.Instantiate(prefab);
            player.name = prefab.name; // "(Clone)" を避ける
            if (Application.isPlaying)
                Object.DontDestroyOnLoad(player); // EditMode では呼べない
            return player;
        }

        /// <summary>
        /// カメラリグを1つだけ生成して常駐させ、それを返す。既に在ればそれを返す。
        /// プレイヤーとは独立しているので、プレイヤーが居なくても出せる(プレイヤーは PlayerRegistry 経由で後から追う)。
        /// Prefab 未割当なら警告して null(画面にカメラが無くなる)。
        /// </summary>
        public static CameraRig EnsureCameraRig(GameObject prefab)
        {
            var existing = Object.FindAnyObjectByType<CameraRig>();
            if (existing != null)
                return existing;

            if (prefab == null)
            {
                Debug.LogWarning(
                    "[GameSession] cameraRigPrefab が未割当です。CameraRig Prefab を Inspector にドラッグしてください。"
                );
                return null;
            }

            var rig = Object.Instantiate(prefab);
            rig.name = prefab.name;
            if (Application.isPlaying)
                Object.DontDestroyOnLoad(rig);
            return rig.GetComponent<CameraRig>();
        }
    }
}
