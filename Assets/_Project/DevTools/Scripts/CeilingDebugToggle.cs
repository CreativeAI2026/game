using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CreativeAI.DevTools
{
    /// <summary>
    /// 指定キー（既定: F7）で、マップの天井（名前が "Ceiling" のオブジェクト）の表示を切り替えるデバッグ用コンポーネント。
    /// イベントなどの配置を上から確かめるための一時的な機能で、描画だけを消し、当たり判定はそのまま残す。
    /// 起動時に自動で常駐するので、シーンへ置く必要はない。開発用ビルドとエディタでだけ動く。
    /// </summary>
    public sealed class CeilingDebugToggle : MonoBehaviour
    {
        // MapLayoutBuilder が天井(屋根を含む)のグループにつける名前
        private const string CeilingName = "Ceiling";

        [Tooltip(
            "天井の表示を切り替えるキー。他のデバッグ機能のキー(F1・F2・F3・F9・F10)と重ねない"
        )]
        [SerializeField]
        private Key _toggleKey = Key.F7;

        private bool _hidden;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!Debug.isDebugBuild)
                return;

            var go = new GameObject(nameof(CeilingDebugToggle));
            DontDestroyOnLoad(go);
            go.AddComponent<CeilingDebugToggle>();
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard[_toggleKey].wasPressedThisFrame)
                return;

            _hidden = !_hidden;
            Apply();
        }

        // 非表示のまま別のシーンへ移っても、移った先の天井も隠す
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_hidden)
                Apply();
        }

        /// <summary>全ての天井の描画を現在の状態に合わせる。キーを押したときとシーンを読み込んだときだけ呼ぶ。</summary>
        private void Apply()
        {
            var transforms = FindObjectsByType<Transform>();
            foreach (var t in transforms)
            {
                if (t.name != CeilingName)
                    continue;

                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    r.enabled = !_hidden;
            }

            Debug.Log(
                $"[{nameof(CeilingDebugToggle)}] 天井を{(_hidden ? "非表示" : "表示")}にしました"
            );
        }
    }
}
