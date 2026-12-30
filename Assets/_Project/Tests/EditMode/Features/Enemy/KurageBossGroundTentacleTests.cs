using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// クラゲボスが倒れた時に、地面の触手が攻撃をやめて引っ込むことの検証。
    /// どの段階で倒れても、当たり判定が消え、位置が飛ばず、ボスが消える前にポータルへ戻り切る。
    /// </summary>
    public class KurageBossGroundTentacleTests
    {
        private const string PrefabPath =
            "Assets/_Project/Features/Enemy/Prefabs/KurageGroundTentacle.prefab";

        private const float DeltaTime = 1f / 60f;

        // EnemyStatus が倒れてから消えるまでの時間
        private const float BossRemainSeconds = 5f;

        // 1フレームで動いてよい量(触手の長さに対する割合)。引っ込む速さの最大より少し大きい
        private const float MaxBuriedStep = 0.05f;

        private GameObject _boss;
        private GameObject _player;
        private EnemyStatus _status;
        private KurageBossGroundTentacle _tentacle;
        private BoneChainHitbox _hitbox;
        private bool _finished;

        [SetUp]
        public void SetUp()
        {
            _boss = new GameObject("Boss");
            _status = _boss.AddComponent<EnemyStatus>();
            var restraint = _boss.AddComponent<KurageBossRingRestraint>();
            var sounds = _boss.AddComponent<KurageBossSounds>();
            _player = new GameObject("Player");
            _player.transform.position = new Vector3(3f, 0f, 0f);

            _tentacle = Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<KurageBossGroundTentacle>(PrefabPath)
            );
            _hitbox = _tentacle.GetComponent<BoneChainHitbox>();
            // EditMode では Awake が走らない
            TestReflection.Invoke(_tentacle, "Awake");
            _finished = false;
            _tentacle.Begin(
                _status,
                sounds,
                restraint,
                _player.transform,
                sweep: true,
                _ => _finished = true
            );
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_tentacle.gameObject);
            Object.DestroyImmediate(_player);
            Object.DestroyImmediate(_boss);
        }

        [TestCase("PortalOpen", 0.1f, false)]
        [TestCase("PortalOpen", 0.5f, false)]
        [TestCase("Thrust", 0.05f, true)]
        [TestCase("Wiggle", 0.5f, false)]
        [TestCase("SweepWindup", 0.3f, false)]
        [TestCase("Sweep", 0.2f, true)]
        public void ボスが倒れたら当たり判定を消して引っ込む(
            string phase,
            float secondsInPhase,
            bool wasHitting
        )
        {
            AdvanceTo(phase, secondsInPhase);
            Assert.AreEqual(wasHitting, IsHitting, "倒れる前の当たり判定");
            bool wasEmerged = phase != "PortalOpen";

            TestReflection.Invoke(_status, "set_IsDead", true);

            float buried = Buried;
            for (float time = 0f; !_finished && time < BossRemainSeconds; time += DeltaTime)
            {
                Step();
                Assert.IsFalse(IsHitting, "倒れた後は当たらない");
                Assert.AreEqual(buried, Buried, MaxBuriedStep, "位置が飛ばない");
                if (!wasEmerged)
                    Assert.AreEqual(1f, Buried, 1e-3f, "突き出す前なら出てこない");
                buried = Buried;
            }

            Assert.IsTrue(_finished, "ボスが消える前に戻り切る");
        }

        [Test]
        public void ボスが生きていれば薙ぎ払いまで進む()
        {
            AdvanceTo("Sweep", 0.1f);

            Assert.IsTrue(IsHitting);
        }

        private bool IsHitting => TestReflection.GetField<bool>(_hitbox, "_isActive");

        private string CurrentPhase =>
            TestReflection.GetField<object>(_tentacle, "_phase").ToString();

        // 1 で触手全体が地面の下、0 で根元まで地上
        private float Buried =>
            -TestReflection.GetField<Transform>(_tentacle, "_pivot").localPosition.y
            / TestReflection.GetField<float>(_tentacle, "_chainLength");

        private void Step()
        {
            TestReflection.Invoke(_tentacle, "Tick", DeltaTime);
            TestReflection.Invoke(_tentacle, "ApplyPose", DeltaTime);
        }

        private void AdvanceTo(string phase, float secondsInPhase)
        {
            for (int i = 0; i < 600; i++)
            {
                if (
                    CurrentPhase == phase
                    && TestReflection.GetField<float>(_tentacle, "_timer") >= secondsInPhase
                )
                    return;
                Step();
            }
            Assert.Fail($"{phase} まで進みませんでした");
        }
    }
}
