using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// TBoss の掴みで、狙い時間を変えると構えて狙う長さだけが変わることの検証。
    /// 振り上げと打ち出しの長さは、狙い時間やフレームレートによらず元のモーションのまま。
    /// </summary>
    public sealed class TutorialBossSpecialAttackSettingsTests
    {
        private const float ClipAimStart = 0.8f;
        private const float ClipAimEnd = 1.7f;
        private const float ClipPoseReady = 2.2f;

        [Test]
        public void 狙い時間のぶんだけ構えて残りは元の長さで進む(
            [Values(0f, 0.1f, 0.6f, 0.9f, 2f)] float aimDuration,
            [Values(30, 60, 144)] int framesPerSecond
        )
        {
            float frame = 1f / framesPerSecond;

            // どの区間も、着いたと分かるのは次のフレームなので最大1フレーム遅れる
            Assert.AreEqual(
                ClipAimStart,
                SecondsToReach(ClipAimStart, aimDuration, frame),
                frame * 1.01f,
                "振り上げ"
            );
            Assert.AreEqual(
                ClipAimStart + aimDuration,
                SecondsToReach(ClipAimEnd, aimDuration, frame),
                frame * 1.01f,
                "狙い終わり"
            );
            Assert.AreEqual(
                ClipAimStart + aimDuration + (ClipPoseReady - ClipAimEnd),
                SecondsToReach(ClipPoseReady, aimDuration, frame),
                frame * 1.01f,
                "打ち出し"
            );
        }

        private static float SecondsToReach(float targetClipTime, float aimDuration, float frame)
        {
            var settings = new TutorialBossSpecialAttackSettings();
            TestReflection.SetField(settings, "_aimDuration", aimDuration);
            TestReflection.SetField(settings, "_clipAimStart", ClipAimStart);
            TestReflection.SetField(settings, "_clipAimEnd", ClipAimEnd);

            float clipTime = 0f;
            int frames = 0;
            // 浮動小数の誤差で1フレーム余計に数えないための余裕
            while (clipTime < targetClipTime - 1e-4f)
            {
                clipTime += settings.ClipAdvance(clipTime, frame);
                frames++;
                Assert.Less(frames, 1000, "モーションが進まなくなった");
            }
            return frames * frame;
        }
    }
}
