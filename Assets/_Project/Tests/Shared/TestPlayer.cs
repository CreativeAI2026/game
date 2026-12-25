using CreativeAI.Gameplay;
using UnityEngine;

namespace CreativeAI.Tests
{
    /// <summary>
    /// テスト用のプレイヤー。PlayerController を付けて PlayerRegistry に登録する
    /// (EditMode では Awake が走らず、自分では登録されないため)。
    /// </summary>
    public static class TestPlayer
    {
        /// <summary>プレイヤーを作って登録する。</summary>
        public static GameObject Create(string name = "TestPlayer")
        {
            var go = new GameObject(name) { tag = "Player" };
            PlayerRegistry.Register(go.AddComponent<PlayerController>());
            return go;
        }

        /// <summary>
        /// プレイヤーが操作の範囲に入った状態にする(EditMode では OnTriggerEnter が届かないため)。
        /// プレイヤーを省くと、範囲そのものの Collider を代わりに使い、ずっと中に居る扱いにする。
        /// </summary>
        public static void Enter(ProximityInteractor interactor, GameObject player = null) =>
            TestReflection.SetField(
                interactor,
                "_playerInside",
                (player != null ? player : interactor.gameObject).GetComponent<Collider>()
            );

        /// <summary>登録を外して破棄する。</summary>
        public static void Destroy(GameObject player)
        {
            if (player == null)
                return;
            if (player.TryGetComponent(out PlayerController controller))
                PlayerRegistry.Unregister(controller);
            Object.DestroyImmediate(player);
        }
    }
}
