using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.SceneManagement;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 戦闘の間だけ、<see cref="AdditiveScenes"/> が重ねたシーン(小物など)を非表示にし、決着したら戻す。
    /// 小物は数千個あり Static でもないため、映っていなくても毎フレームの描画判定が重く、戦闘の邪魔になるため。
    /// 別シーンの物は Inspector から参照できないので、シーン名から一番上の物をたどって切り替える。
    /// シーンごと読み捨てないのは、決着後に読み直す瞬間のカクつきを避けるため。
    /// </summary>
    public sealed class AdditiveScenesBattleHider : MonoBehaviour
    {
        [Tooltip("非表示にするシーンの一覧を持つ AdditiveScenes")]
        [SerializeField]
        private AdditiveScenes _additiveScenes;

        [Tooltip("始まったら隠し、決着したら戻す戦闘")]
        [SerializeField]
        private BattleEncounter _encounter;

        // 隠した物だけを戻す(もともと非表示だった物を表示してしまわないため)
        private readonly List<GameObject> _hidden = new();
        private bool _inBattle;

        private void Awake()
        {
            Assert.IsNotNull(_additiveScenes, $"{name}: AdditiveScenes が設定されていません");
            Assert.IsNotNull(_encounter, $"{name}: 戦闘が設定されていません");
        }

        private void OnEnable()
        {
            _encounter.BattleStarted += Hide;
            _encounter.BattleEnded += Show;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            _encounter.BattleStarted -= Hide;
            _encounter.BattleEnded -= Show;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void Hide()
        {
            _inBattle = true;
            foreach (string sceneName in _additiveScenes.SceneNames)
                HideRoots(SceneManager.GetSceneByName(sceneName));
        }

        private void Show()
        {
            _inBattle = false;
            foreach (GameObject root in _hidden)
            {
                // シーンごと閉じられていれば消えている
                if (root != null)
                    root.SetActive(true);
            }
            _hidden.Clear();
        }

        // 読み込みが戦闘開始に間に合わなかったシーンも、戦闘中に出てこないよう読み終わりで隠す
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_inBattle && IsTarget(scene.name))
                HideRoots(scene);
        }

        private void HideRoots(Scene scene)
        {
            if (!scene.isLoaded)
                return;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (!root.activeSelf)
                    continue;
                root.SetActive(false);
                _hidden.Add(root);
            }
        }

        private bool IsTarget(string sceneName)
        {
            foreach (string listed in _additiveScenes.SceneNames)
            {
                if (listed == sceneName)
                    return true;
            }
            return false;
        }
    }
}
