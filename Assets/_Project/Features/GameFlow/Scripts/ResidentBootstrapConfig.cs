using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 常駐(シーン切り替え一式・UIRoot・カメラリグ・プレイヤーリグ)の Prefab 参照を1箇所に集約する設定アセット。
    /// Resources から読み、タイトルからの開始(<see cref="GameStarter"/>)と
    /// 開発用の直接 Play(DevTools の FieldDevBootstrap)の両方が使う。
    /// </summary>
    [CreateAssetMenu(
        fileName = "ResidentBootstrapConfig",
        menuName = "CreativeAI/Resident Bootstrap Config"
    )]
    public sealed class ResidentBootstrapConfig : ScriptableObject
    {
        [Tooltip(
            "アプリを閉じるまで残る常駐(PersistentSystems Prefab)。シーン切り替え(SceneLoader)・暗転・UI 入力の EventSystem をまとめる"
        )]
        [SerializeField]
        private GameObject _persistentSystemsPrefab;

        [Tooltip(
            "セッション常駐の UI レイヤー(UIRoot Prefab)。会話UI・即時食材使用UI も UIRoot が子として束ねる"
        )]
        [SerializeField]
        private GameObject _uiRootPrefab;

        [Tooltip("プレイヤーリグ Prefab")]
        [SerializeField]
        private GameObject _playerRigPrefab;

        [Tooltip(
            "カメラリグ Prefab(Main Camera + Brain、通常/エイムカメラ)。プレイヤーリグとは別に常駐させる"
        )]
        [SerializeField]
        private GameObject _cameraRigPrefab;

        /// <summary>アプリを閉じるまで残る常駐(PersistentSystems Prefab)。</summary>
        public GameObject PersistentSystemsPrefab => _persistentSystemsPrefab;

        /// <summary>セッション常駐の UI レイヤー(UIRoot Prefab)。</summary>
        public GameObject UiRootPrefab => _uiRootPrefab;

        /// <summary>プレイヤーリグ Prefab。</summary>
        public GameObject PlayerRigPrefab => _playerRigPrefab;

        /// <summary>カメラリグ Prefab。</summary>
        public GameObject CameraRigPrefab => _cameraRigPrefab;

        /// <summary>Resources から読む。見つからなければ警告して null。</summary>
        public static ResidentBootstrapConfig Load()
        {
            var config = Resources.Load<ResidentBootstrapConfig>(nameof(ResidentBootstrapConfig));
            if (config == null)
                Debug.LogWarning(
                    "[ResidentBootstrapConfig] Resources に見つかりません。"
                        + "Assets > Create > CreativeAI > Resident Bootstrap Config で Resources に作成してください。"
                );
            return config;
        }
    }
}
