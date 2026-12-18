using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// タイトルシーンを開いたときに、アプリを閉じるまで残る常駐(シーン切り替え・暗転・UI 入力)を作る。
    /// 暗転つきのシーン切り替えと UI 入力は、タイトルを開いた時点から要るため、タイトルシーンに置く。
    /// </summary>
    public sealed class TitleBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            var config = ResidentBootstrapConfig.Load();
            GameSession.EnsurePersistentSystems(
                config != null ? config.PersistentSystemsPrefab : null
            );
        }
    }
}
