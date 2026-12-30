using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 立体音の減衰カーブが、近くは最大音量・遠くでも下限が残る形になるかの検証。
    /// </summary>
    public sealed class SoundRolloffTests
    {
        private const float FullVolumeRatio = 0.1f;

        private GameObject _go;
        private AnimationCurve _curve;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("SoundRolloffTests");
            var source = _go.AddComponent<AudioSource>();
            SoundRolloff.ApplyTo(source, FullVolumeRatio);
            Assert.AreEqual(AudioRolloffMode.Custom, source.rolloffMode);
            _curve = source.GetCustomCurve(AudioSourceCurveType.CustomRolloff);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        [Test]
        public void ApplyTo_WithinFullVolumeDistance_IsFullVolume()
        {
            Assert.AreEqual(1f, _curve.Evaluate(0f), 0.001f);
            Assert.AreEqual(1f, _curve.Evaluate(FullVolumeRatio), 0.001f);
        }

        [Test]
        public void ApplyTo_GetsQuieterTowardMaxDistance()
        {
            float near = _curve.Evaluate(0.3f);
            float far = _curve.Evaluate(0.8f);
            Assert.Less(far, near);
            Assert.Less(near, 1f);
        }

        [Test]
        public void ApplyTo_AtMaxDistance_KeepsAudibleVolume()
        {
            float atMax = _curve.Evaluate(1f);
            Assert.Greater(atMax, 0f);
            Assert.Less(atMax, 1f);
        }

        [Test]
        public void ApplyTo_NotAudibleBeyondMax_IsSilentAtMaxDistance()
        {
            var source = _go.AddComponent<AudioSource>();
            SoundRolloff.ApplyTo(source, FullVolumeRatio, audibleBeyondMaxDistance: false);
            var curve = source.GetCustomCurve(AudioSourceCurveType.CustomRolloff);

            Assert.AreEqual(1f, curve.Evaluate(FullVolumeRatio), 0.001f);
            Assert.AreEqual(0f, curve.Evaluate(1f), 0.001f);
            // 下限を残す型のカーブは変わらない
            Assert.Greater(_curve.Evaluate(1f), 0f);
        }
    }
}
