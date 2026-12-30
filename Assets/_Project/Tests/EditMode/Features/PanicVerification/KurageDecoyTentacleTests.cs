using System.Collections.Generic;
using System.Linq;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// クラゲの影の触手（検証用）の出し方の検証。
    /// 本物の触手はそのまま出し、影は決めた回数・間隔で別に出す。影のプレハブには当たり判定がない。
    /// </summary>
    public class KurageDecoyTentacleTests
    {
        private const string Data = "Assets/_Project/Features/PanicVerification/Data/";
        private const string EnemyFeature = "Assets/_Project/Features/Enemy/";
        private static readonly Bounds Stage = new(Vector3.zero, new Vector3(50f, 50f, 50f));

        private readonly List<Object> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in _created)
                Object.DestroyImmediate(created);
            _created.Clear();
        }

        [Test]
        public void 囲む出し方では決めた回数と間隔で影を出し本物は変えない()
        {
            (List<KurageBossTentacleSpawn> real, List<KurageBossTentacleSpawn> decoys) = Build(
                "KurageTentacleCircleWithDecoy",
                KurageDecoyTiming.Interval,
                waveCount: 3,
                interval: 2f
            );

            Assert.That(real, Has.Count.EqualTo(12), "本物の本数は本番のまま");
            Assert.That(Delays(decoys), Is.EqualTo(new[] { 0f, 2f, 4f }));
        }

        [Test]
        public void 本物と同じタイミングなら本物の回ごとに影を出す()
        {
            (List<KurageBossTentacleSpawn> real, List<KurageBossTentacleSpawn> decoys) = Build(
                "KurageTentacleRandomWithDecoy",
                KurageDecoyTiming.SameAsReal,
                waveCount: 0,
                interval: 0f
            );

            Assert.That(decoys, Is.Not.Empty);
            Assert.That(Delays(decoys), Is.EqualTo(Delays(real)));
        }

        [Test]
        public void 回数が0なら影を出さない()
        {
            (_, List<KurageBossTentacleSpawn> decoys) = Build(
                "KurageTentacleTrackingWithDecoy",
                KurageDecoyTiming.Interval,
                waveCount: 0,
                interval: 1f
            );

            Assert.That(decoys, Is.Empty);
        }

        [Test]
        public void 影のプレハブだけ当たり判定が切れている()
        {
            Assert.That(
                LoadHitbox(
                    "Assets/_Project/Features/PanicVerification/Prefabs/KurageDecoyTentacle.prefab"
                ).enabled,
                Is.False
            );
            Assert.That(
                LoadHitbox(EnemyFeature + "Prefabs/KurageGroundTentacle.prefab").enabled,
                Is.True
            );
        }

        private static BoneChainHitbox LoadHitbox(string path) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<BoneChainHitbox>();

        private static float[] Delays(IEnumerable<KurageBossTentacleSpawn> spawns) =>
            spawns.Select(spawn => spawn.Delay).Distinct().OrderBy(delay => delay).ToArray();

        // アセットの調整でテストが変わらないよう、写しの値を書き換えて使う
        private (List<KurageBossTentacleSpawn>, List<KurageBossTentacleSpawn>) Build(
            string assetName,
            KurageDecoyTiming timing,
            int waveCount,
            float interval
        )
        {
            var source = AssetDatabase.LoadAssetAtPath<KurageTentacleWithDecoyPattern>(
                Data + assetName + ".asset"
            );
            KurageTentacleWithDecoyPattern pattern = Object.Instantiate(source);
            _created.Add(pattern);

            var serialized = new SerializedObject(pattern);
            serialized.FindProperty("_decoyTiming").enumValueIndex = (int)timing;
            serialized.FindProperty("_decoyWaveCount").intValue = waveCount;
            serialized.FindProperty("_decoyInterval").floatValue = interval;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var decoys = new List<KurageBossTentacleSpawn>();
            pattern.DecoysRequested += spawns => decoys.AddRange(spawns);
            List<KurageBossTentacleSpawn> real = pattern.Build(Vector3.zero, Stage).ToList();
            return (real, decoys);
        }
    }
}
