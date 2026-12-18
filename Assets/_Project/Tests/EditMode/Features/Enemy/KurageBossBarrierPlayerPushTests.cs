using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// クラゲのバリアの球と重ならない距離と、球が出るまでに押し出す1フレーム分の距離を正しく求めるかの確認。
    /// </summary>
    public sealed class KurageBossBarrierPlayerPushTests
    {
        // 球: 中心の高さ 12・半径 10（地面 0 から見たクラゲのバリアと同じ形）
        private const float CenterY = 12f;
        private const float Radius = 10f;

        [Test]
        public void RequiredHorizontalDistance_UsesSphereWidthAtHead()
        {
            // 体は高さ 0〜4.5・太さ 0.7。球の中心に最も近いのは頭（中心から 7.5 下）
            float required = KurageBossBarrierPlayerPush.RequiredHorizontalDistance(
                CenterY,
                Radius,
                0f,
                4.5f,
                0.7f
            );

            Assert.AreEqual(System.MathF.Sqrt(100f - 56.25f) + 0.7f, required, 1e-4f);
        }

        [Test]
        public void RequiredHorizontalDistance_IsFullRadiusWhenBodySpansCenter()
        {
            float required = KurageBossBarrierPlayerPush.RequiredHorizontalDistance(
                CenterY,
                Radius,
                10f,
                14f,
                0.7f
            );

            Assert.AreEqual(Radius + 0.7f, required, 1e-4f);
        }

        [TestCase(-5f, 1.9f)]
        [TestCase(22f, 25f)]
        public void RequiredHorizontalDistance_IsZeroWhenBodyMissesSphere(float bottom, float top)
        {
            Assert.AreEqual(
                0f,
                KurageBossBarrierPlayerPush.RequiredHorizontalDistance(
                    CenterY,
                    Radius,
                    bottom,
                    top,
                    0.7f
                )
            );
        }

        [Test]
        public void PushStep_SplitsShortfallOverRemainingTime()
        {
            // 足りない 2m を残り 1 秒で、0.1 秒のフレームなら 0.2m
            Assert.AreEqual(0.2f, KurageBossBarrierPlayerPush.PushStep(5f, 7f, 1f, 0.1f), 1e-4f);
        }

        [Test]
        public void PushStep_GivesAllShortfallOnLastFrame()
        {
            Assert.AreEqual(2f, KurageBossBarrierPlayerPush.PushStep(5f, 7f, 0.01f, 0.02f), 1e-4f);
        }

        [Test]
        public void PushStep_IsZeroWhenAlreadyOutside()
        {
            Assert.AreEqual(0f, KurageBossBarrierPlayerPush.PushStep(8f, 7f, 1f, 0.1f));
        }

        [Test]
        public void PushStep_ArrivesExactlyWhenShieldAppears()
        {
            // 毎フレーム計算し直しても、残り時間がなくなった時にちょうど必要な距離に届く
            float distance = 5f;
            float remaining = 1.28f;
            const float Dt = 1f / 60f;
            while (remaining > 0f)
            {
                distance += KurageBossBarrierPlayerPush.PushStep(distance, 7f, remaining, Dt);
                remaining -= Dt;
            }

            Assert.AreEqual(7f, distance, 1e-3f);
        }
    }
}
