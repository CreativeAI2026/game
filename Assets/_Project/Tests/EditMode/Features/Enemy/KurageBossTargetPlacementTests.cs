using System.Collections.Generic;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// クラゲの的当てで、的がボスの周りの決めた範囲に離れて並び、一定の向きに回る・昇るかの確認。
    /// </summary>
    public sealed class KurageBossTargetPlacementTests
    {
        // 乱数で毎回位置が変わるので、何通りかの乱数の種で確かめる
        private const int SeedCount = 50;
        private const float Tolerance = 1e-3f;

        private readonly List<KurageBossTargetArcPattern> _created = new();
        private Random.State _randomState;

        [SetUp]
        public void SetUp() => _randomState = Random.state;

        [TearDown]
        public void TearDown()
        {
            // 乱数の種を固定したので、ほかのテストへ持ち越さないよう戻す
            Random.state = _randomState;
            foreach (KurageBossTargetArcPattern pattern in _created)
                Object.DestroyImmediate(pattern);
            _created.Clear();
        }

        [Test]
        public void Orbit_StartsAtItsYaw_AroundTheCenter()
        {
            var center = new Vector3(1f, 2f, 3f);

            Vector3 front = new KurageBossTargetOrbit(10f, 4f, 0f, 8f).PositionAt(center, 0f);
            Vector3 right = new KurageBossTargetOrbit(10f, 4f, 90f, 8f).PositionAt(center, 0f);

            AssertNear(center + new Vector3(0f, 4f, 10f), front);
            AssertNear(center + new Vector3(10f, 4f, 0f), right);
        }

        [Test]
        public void Orbit_KeepsTurningOneWay_AtTheSameDistance()
        {
            var orbit = new KurageBossTargetOrbit(10f, 0f, 0f, 8f);
            float previousYaw = 0f;

            for (float time = 0.5f; time <= 10f; time += 0.5f)
            {
                Vector3 position = orbit.PositionAt(Vector3.zero, time);
                float yaw = KurageBossTargetPattern.YawOf(position);
                // 往復すると照準の切り返しになるので、向きが一方へだけ進むことを確かめる
                Assert.Greater(Mathf.DeltaAngle(previousYaw, yaw), 0f);
                Assert.AreEqual(10f, new Vector2(position.x, position.z).magnitude, Tolerance);
                previousYaw = yaw;
            }
        }

        [Test]
        public void ArcPattern_PlacesEveryTargetInsideTheArc_FacingThePlayer()
        {
            KurageBossTargetArcPattern pattern = CreatePattern(
                count: 5,
                arcWidth: 180f,
                jitter: 0.3f
            );
            const float toPlayerYaw = 40f;

            for (int seed = 0; seed < SeedCount; seed++)
            {
                Random.InitState(seed);
                IReadOnlyList<KurageBossTargetOrbit> orbits = pattern.Build(toPlayerYaw);

                Assert.AreEqual(5, orbits.Count);
                foreach (KurageBossTargetOrbit orbit in orbits)
                {
                    float fromPlayer = Mathf.Abs(Mathf.DeltaAngle(toPlayerYaw, orbit.StartYaw));
                    Assert.LessOrEqual(fromPlayer, 90f + Tolerance);
                    Assert.That(orbit.Radius, Is.InRange(9f, 13f));
                    Assert.That(orbit.Height, Is.InRange(-1f, 6f));
                }
            }
        }

        [Test]
        public void ArcPattern_KeepsNeighboursApart_AndTurnsTogether()
        {
            KurageBossTargetArcPattern pattern = CreatePattern(
                count: 5,
                arcWidth: 360f,
                jitter: 0.3f
            );
            // 枠の幅 72 度 ×（1 − 2 × 0.3）= 28.8 度は必ず空く
            const float minGap = 72f * (1f - 2f * 0.3f);

            for (int seed = 0; seed < SeedCount; seed++)
            {
                Random.InitState(seed);
                IReadOnlyList<KurageBossTargetOrbit> orbits = pattern.Build(0f);

                for (int i = 0; i < orbits.Count; i++)
                {
                    for (int j = i + 1; j < orbits.Count; j++)
                    {
                        float gap = Mathf.Abs(
                            Mathf.DeltaAngle(orbits[i].StartYaw, orbits[j].StartYaw)
                        );
                        Assert.GreaterOrEqual(gap, minGap - Tolerance);
                    }
                    // 的ごとに速さや向きが違うと、的を移るたびに追う向きが変わる
                    Assert.AreEqual(orbits[0].YawSpeed, orbits[i].YawSpeed);
                    Assert.AreEqual(8f, Mathf.Abs(orbits[i].YawSpeed));
                }
            }
        }

        [Test]
        public void Orbit_RisesOneWay_AndStaysAtTheTop()
        {
            var orbit = new KurageBossTargetOrbit(10f, -3f, 0f, 12f, 7f, 16f);

            Assert.AreEqual(-3f, orbit.PositionAt(Vector3.zero, 0f).y, Tolerance);
            Assert.AreEqual(0.5f, orbit.PositionAt(Vector3.zero, 8f).y, Tolerance);
            Assert.AreEqual(4f, orbit.PositionAt(Vector3.zero, 16f).y, Tolerance);
            Assert.AreEqual(4f, orbit.PositionAt(Vector3.zero, 20f).y, Tolerance);
        }

        [Test]
        public void ArcPattern_WithRise_RaisesEveryTargetByTheSameHeight()
        {
            KurageBossTargetArcPattern pattern = CreatePattern(
                count: 5,
                arcWidth: 360f,
                jitter: 0.3f,
                riseHeight: 7f
            );

            foreach (KurageBossTargetOrbit orbit in pattern.Build(0f))
            {
                float start = orbit.PositionAt(Vector3.zero, 0f).y;
                Assert.AreEqual(start + 7f, orbit.PositionAt(Vector3.zero, 16f).y, Tolerance);
            }
        }

        private KurageBossTargetArcPattern CreatePattern(
            int count,
            float arcWidth,
            float jitter,
            float riseHeight = 0f
        )
        {
            var pattern = ScriptableObject.CreateInstance<KurageBossTargetArcPattern>();
            _created.Add(pattern);
            var serialized = new SerializedObject(pattern);
            serialized.FindProperty("_count").intValue = count;
            serialized.FindProperty("_arcWidth").floatValue = arcWidth;
            serialized.FindProperty("_slotJitter").floatValue = jitter;
            serialized.FindProperty("_radiusRange").vector2Value = new Vector2(9f, 13f);
            serialized.FindProperty("_heightRange").vector2Value = new Vector2(-1f, 6f);
            serialized.FindProperty("_yawSpeed").floatValue = 8f;
            serialized.FindProperty("_riseHeight").floatValue = riseHeight;
            serialized.FindProperty("_riseSeconds").floatValue = 16f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return pattern;
        }

        private static void AssertNear(Vector3 expected, Vector3 actual)
        {
            Assert.Less(Vector3.Distance(expected, actual), Tolerance, $"{expected} と {actual}");
        }
    }
}
