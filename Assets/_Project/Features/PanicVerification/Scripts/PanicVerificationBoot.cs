using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.SceneManagement;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度検証用ビルドの最初のシーンに置き、どちらのボスから遊ぶかを無作為に決めてそのシーンを読む。
    /// 全員が同じボスから始めると、後に遊ぶボスほど慣れた状態になり、ボスの違いと慣れの影響を見分けられないため。
    /// どちらから始めたかは、各記録の情報ファイル（シーン名と記録開始の日時）で分かる。
    /// </summary>
    public sealed class PanicVerificationBoot : MonoBehaviour
    {
        [Tooltip("最初に遊ぶ候補のシーン名。この中から1つを無作為に選ぶ")]
        [SerializeField]
        private string[] _firstSceneNames = { "PanicVerify_TBoss", "PanicVerify_Kurage" };

        private void Start()
        {
            Assert.IsTrue(
                _firstSceneNames.Length > 0,
                $"{name}: 最初に遊ぶシーンが設定されていません"
            );
            string sceneName = _firstSceneNames[Random.Range(0, _firstSceneNames.Length)];
            SceneManager.LoadScene(sceneName);
        }
    }
}
