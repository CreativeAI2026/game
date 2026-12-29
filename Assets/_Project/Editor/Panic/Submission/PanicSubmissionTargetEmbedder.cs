using CreativeAI.Gameplay;
using UnityEditor.Build;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// 焦り度検証用ビルドを書き出す時に、記録の送信先をビルドの StreamingAssets へ入れる。
    /// 書き出した後に足すと macOS ではアプリの署名が崩れるため、書き出しの途中で入れる。
    /// 送信先はプロジェクトの StreamingAssets に置かない（合言葉が git に入るのを防ぐため）。
    /// </summary>
    internal sealed class PanicSubmissionTargetEmbedder : BuildPlayerProcessor
    {
        /// <summary>送信先を入れるか。PanicVerificationBuild が書き出している間だけ true にし、他のビルドには入れない。</summary>
        public static bool IsEnabled { get; set; }

        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            if (IsEnabled)
                buildPlayerContext.AddAdditionalPathToStreamingAssets(
                    PanicSubmissionTargetWindow.SettingsPath,
                    PanicSubmissionTarget.FileName
                );
        }
    }
}
