using System.Collections;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 遷移中に出す暗転・読み込み表示の窓口。実体は UI 側(LoadingOverlayView)で、
    /// Gameplay は UI を参照できないためこの契約を挟む。SceneLoader が子から探して使う。
    /// </summary>
    public interface ILoadingOverlay
    {
        /// <summary>duration 秒かけて表示を出す。出し終えたら終わる。</summary>
        IEnumerator ShowCoroutine(float duration);

        /// <summary>duration 秒かけて表示を消す。消し終えたら終わる。</summary>
        IEnumerator HideCoroutine(float duration);

        /// <summary>読み込みの進み具合(0〜1)を表示に反映する。</summary>
        void SetProgress(float progress01);
    }
}
