using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// マップに印を出す敵の一覧に、追加・重複の無視・削除が正しくできることの検証。
    /// </summary>
    public class MapEnemyMarkersTests
    {
        private GameObject _enemy;

        [SetUp]
        public void SetUp() => _enemy = new GameObject("Enemy");

        [TearDown]
        public void TearDown()
        {
            MapEnemyMarkers.Remove(_enemy.transform);
            Object.DestroyImmediate(_enemy);
        }

        [Test]
        public void Add_ListsEnemyOnce_EvenWhenAddedTwice()
        {
            MapEnemyMarkers.Add(_enemy.transform);
            MapEnemyMarkers.Add(_enemy.transform);

            int count = 0;
            foreach (var marker in MapEnemyMarkers.Active)
                if (marker == _enemy.transform)
                    count++;
            Assert.AreEqual(1, count);
        }

        [Test]
        public void Remove_DropsEnemyFromList()
        {
            MapEnemyMarkers.Add(_enemy.transform);

            MapEnemyMarkers.Remove(_enemy.transform);

            CollectionAssert.DoesNotContain(MapEnemyMarkers.Active, _enemy.transform);
        }
    }
}
