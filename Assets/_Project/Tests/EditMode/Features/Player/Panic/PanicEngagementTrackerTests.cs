using System.Collections.Generic;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 焦り度の交戦状況(交戦の始まりと続き・基準にする敵・攻撃中か)の決め方の検証。
    /// </summary>
    public class PanicEngagementTrackerTests
    {
        /// <summary>攻撃中かどうかをテストから決められる敵。</summary>
        private class TestEnemy : EnemyBaseController
        {
            public bool Attacking { get; set; }

            public override bool IsAttacking => Attacking;
        }

        private static readonly IReadOnlyList<Collider> NoneAround = new List<Collider>();

        private readonly List<GameObject> _spawned = new();
        private PanicEngagementTracker _tracker;

        [SetUp]
        public void SetUp()
        {
            _tracker = new PanicEngagementTracker();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned)
                Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private (TestEnemy Enemy, Collider Collider) SpawnEnemy(
            Vector3 position,
            bool alerted = true
        )
        {
            var go = new GameObject("Enemy") { transform = { position = position } };
            _spawned.Add(go);
            var collider = go.AddComponent<BoxCollider>();
            var status = go.AddComponent<EnemyStatus>();
            var enemy = go.AddComponent<TestEnemy>();
            // EditMode では Awake が走らないので、Status を手動で結び付ける。
            TestReflection.SetField(enemy, "<Status>k__BackingField", status);
            enemy.SetAlerted(alerted);
            return (enemy, collider);
        }

        private static void Kill(EnemyBaseController enemy) =>
            TestReflection.SetField(enemy.Status, "<IsDead>k__BackingField", true);

        private static List<Collider> Around(params Collider[] colliders) => new(colliders);

        [Test]
        public void NearestAlertedEnemy_BecomesEngaged()
        {
            var (enemy, collider) = SpawnEnemy(new Vector3(5f, 0f, 0f));

            _tracker.Refresh(collider, Around(collider), Vector3.zero);

            Assert.AreSame(enemy, _tracker.EngagedEnemy);
        }

        [Test]
        public void NearestEnemyNotAlerted_IsNotEngaged()
        {
            var (_, collider) = SpawnEnemy(new Vector3(5f, 0f, 0f), alerted: false);

            _tracker.Refresh(collider, Around(collider), Vector3.zero);

            Assert.IsNull(_tracker.EngagedEnemy);
        }

        [Test]
        public void NearestDeadEnemy_IsNotEngaged()
        {
            var (enemy, collider) = SpawnEnemy(new Vector3(5f, 0f, 0f));
            Kill(enemy);

            _tracker.Refresh(collider, Around(collider), Vector3.zero);

            Assert.IsNull(_tracker.EngagedEnemy);
        }

        [Test]
        public void NoNearestEnemyAndNoPreviousEngagement_StaysNull()
        {
            _tracker.Refresh(null, NoneAround, Vector3.zero);

            Assert.IsNull(_tracker.EngagedEnemy);
        }

        [Test]
        public void AlertedEnemyOutsideDetectionRange_DoesNotStartEngagement()
        {
            // 索敵半径の外にいる気付いた敵だけでは、交戦は始まらない(今までどおり)
            var (_, collider) = SpawnEnemy(new Vector3(20f, 0f, 0f));

            _tracker.Refresh(null, Around(collider), Vector3.zero);

            Assert.IsNull(_tracker.EngagedEnemy);
        }

        [Test]
        public void ColliderWithoutEnemyController_IsNotEngaged()
        {
            var go = new GameObject("Prop");
            _spawned.Add(go);
            var collider = go.AddComponent<BoxCollider>();

            _tracker.Refresh(collider, Around(collider), Vector3.zero);

            Assert.IsNull(_tracker.EngagedEnemy);
        }

        [Test]
        public void EngagedEnemy_IsKeptAfterLeavingDetectionRange_WhileWithinEngagementRadius()
        {
            var (enemy, collider) = SpawnEnemy(new Vector3(25f, 0f, 0f));
            _tracker.Refresh(collider, Around(collider), Vector3.zero);

            _tracker.Refresh(null, Around(collider), Vector3.zero);

            Assert.AreSame(enemy, _tracker.EngagedEnemy);
        }

        [Test]
        public void EngagedEnemy_IsDropped_WhenBeyondEngagementRadius()
        {
            var (_, collider) = SpawnEnemy(new Vector3(25f, 0f, 0f));
            _tracker.Refresh(collider, Around(collider), Vector3.zero);

            // 敵は動かさず、プレイヤーが交戦半径(30m)の外まで逃げる。
            _tracker.Refresh(null, Around(collider), new Vector3(-10f, 0f, 0f));

            Assert.IsNull(_tracker.EngagedEnemy);
        }

        [Test]
        public void EngagementRadius_IgnoresHeightDifference()
        {
            var (enemy, collider) = SpawnEnemy(new Vector3(10f, 100f, 0f));
            _tracker.Refresh(collider, Around(collider), Vector3.zero);

            _tracker.Refresh(null, Around(collider), Vector3.zero);

            Assert.AreSame(enemy, _tracker.EngagedEnemy);
        }

        [Test]
        public void EngagedEnemy_IsDropped_WhenItLosesAlertOrDies()
        {
            var (calm, calmCollider) = SpawnEnemy(new Vector3(5f, 0f, 0f));
            _tracker.Refresh(calmCollider, Around(calmCollider), Vector3.zero);
            calm.SetAlerted(false);

            _tracker.Refresh(null, Around(calmCollider), Vector3.zero);
            Assert.IsNull(_tracker.EngagedEnemy, "警戒を解いたら外す");

            var (victim, victimCollider) = SpawnEnemy(new Vector3(5f, 0f, 0f));
            _tracker.Refresh(victimCollider, Around(victimCollider), Vector3.zero);
            Kill(victim);

            _tracker.Refresh(null, Around(victimCollider), Vector3.zero);
            Assert.IsNull(_tracker.EngagedEnemy, "倒したら外す");
        }

        [Test]
        public void SameColliderRefreshedAgain_ReflectsCurrentAlertState()
        {
            var (enemy, collider) = SpawnEnemy(new Vector3(5f, 0f, 0f));
            _tracker.Refresh(collider, Around(collider), Vector3.zero);
            enemy.SetAlerted(false);

            _tracker.Refresh(collider, Around(collider), Vector3.zero);

            Assert.IsNull(
                _tracker.EngagedEnemy,
                "敵の引き直しをキャッシュしても警戒状態は毎回見る"
            );
        }

        [Test]
        public void ClosestEngagedEnemy_IsTheReference_EvenIfNotTheNearestCollider()
        {
            var (first, firstCollider) = SpawnEnemy(new Vector3(5f, 0f, 0f));
            var (_, secondCollider) = SpawnEnemy(new Vector3(0f, 0f, 8f));

            _tracker.Refresh(secondCollider, Around(firstCollider, secondCollider), Vector3.zero);

            Assert.AreSame(first, _tracker.EngagedEnemy);
        }

        [Test]
        public void Engagement_Continues_WhenNearestLosesAlert_WhileAnotherAlertedEnemyIsAround()
        {
            // 最寄りの敵(幻影など)が気付きを解いて消えていく間も、ほかに気付いている敵がいれば交戦は切れない
            var (near, nearCollider) = SpawnEnemy(new Vector3(3f, 0f, 0f));
            var (far, farCollider) = SpawnEnemy(new Vector3(20f, 0f, 0f));
            _tracker.Refresh(nearCollider, Around(nearCollider, farCollider), Vector3.zero);
            near.SetAlerted(false);

            _tracker.Refresh(nearCollider, Around(nearCollider, farCollider), Vector3.zero);

            Assert.AreSame(far, _tracker.EngagedEnemy);
        }

        [Test]
        public void AttackByAnyEngagedEnemy_CountsAsAttacking_NotOnlyTheClosest()
        {
            var (_, nearCollider) = SpawnEnemy(new Vector3(3f, 0f, 0f));
            var (far, farCollider) = SpawnEnemy(new Vector3(20f, 0f, 0f));
            far.Attacking = true;

            _tracker.Refresh(nearCollider, Around(nearCollider, farCollider), Vector3.zero);

            Assert.IsTrue(_tracker.IsAnyEnemyAttacking);
        }

        [Test]
        public void AttackByEnemyNotAlerted_DoesNotCountAsAttacking()
        {
            var (_, nearCollider) = SpawnEnemy(new Vector3(3f, 0f, 0f));
            var (calm, calmCollider) = SpawnEnemy(new Vector3(10f, 0f, 0f), alerted: false);
            calm.Attacking = true;

            _tracker.Refresh(nearCollider, Around(nearCollider, calmCollider), Vector3.zero);

            Assert.IsFalse(_tracker.IsAnyEnemyAttacking);
        }

        [Test]
        public void Clear_RemovesEngagement()
        {
            var (enemy, collider) = SpawnEnemy(new Vector3(5f, 0f, 0f));
            enemy.Attacking = true;
            _tracker.Refresh(collider, Around(collider), Vector3.zero);

            _tracker.Clear();

            Assert.IsNull(_tracker.EngagedEnemy);
            Assert.IsFalse(_tracker.IsAnyEnemyAttacking);
        }
    }
}
