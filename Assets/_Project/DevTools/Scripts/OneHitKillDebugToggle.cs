using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreativeAI.DevTools
{
    /// <summary>
    /// 指定キー（既定: F10）で、敵を一撃で倒せるデバッグ用の「ワンパン」を切り替える。
    /// 起動時に自動で常駐するので、シーンへ置く必要はない。開発用ビルドとエディタでだけ動く。
    /// </summary>
    public sealed class OneHitKillDebugToggle : MonoBehaviour
    {
        private const Key ToggleKey = Key.F10;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!Debug.isDebugBuild)
                return;

            var go = new GameObject(nameof(OneHitKillDebugToggle));
            DontDestroyOnLoad(go);
            go.AddComponent<OneHitKillDebugToggle>();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard[ToggleKey].wasPressedThisFrame)
                return;

            EnemyStatus.OneHitKill = !EnemyStatus.OneHitKill;
            Debug.Log(
                $"[{nameof(OneHitKillDebugToggle)}] ワンパンを{(EnemyStatus.OneHitKill ? "オン" : "オフ")}にしました"
            );
        }

        // ドメインの再読み込みを切っていても、次の再生へ持ち越さないよう戻す
        private void OnDestroy() => EnemyStatus.OneHitKill = false;

        private void OnGUI()
        {
            if (EnemyStatus.OneHitKill)
                DebugStatusLabel.Draw(
                    DebugStatusLabel.OneHitKillSlot,
                    $"ONE HIT KILL ON ({ToggleKey})"
                );
        }
    }
}
