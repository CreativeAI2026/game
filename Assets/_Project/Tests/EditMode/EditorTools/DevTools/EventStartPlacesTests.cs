using CreativeAI.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 開発用の開始位置を、イベントの範囲のそば・中から選ぶ処理の検証。
    /// </summary>
    public sealed class EventStartPlacesTests
    {
        // 床は高さ 0 の平らな面(どこでも立てる)。
        private static Vector3? FlatFloor(Vector3 p) => new Vector3(p.x, 0f, p.z);

        private static readonly Bounds Trigger = new(new Vector3(0f, 4f, 0f), Vector3.one * 5f);

        [Test]
        public void PickSpot_Outside_StandsJustOutsideOnThePreferredSideFacingTheCenter()
        {
            var spot = EventStartPlaces.PickSpot(
                Trigger,
                true,
                Trigger.center,
                new Vector3(0f, 0f, -20f),
                FlatFloor
            );

            Assert.That(spot, Is.Not.Null);
            var p = spot.Value.position;
            Assert.That(p.x, Is.EqualTo(0f).Within(0.01f));
            Assert.That(p.z, Is.EqualTo(-(2.5f + EventStartPlaces.OutsideGap)).Within(0.01f));
            Assert.That(Mathf.DeltaAngle(spot.Value.yaw, 0f), Is.EqualTo(0f).Within(0.5f));
        }

        [Test]
        public void PickSpot_Inside_StandsWithinTheTalkRangeFacingTheTarget()
        {
            var talk = new Bounds(Vector3.zero, Vector3.one * 8f);

            var spot = EventStartPlaces.PickSpot(
                talk,
                false,
                Vector3.zero,
                new Vector3(20f, 0f, 0f),
                FlatFloor
            );

            Assert.That(spot, Is.Not.Null);
            Assert.That(
                spot.Value.position.x,
                Is.EqualTo(4f * EventStartPlaces.InsideFraction).Within(0.01f)
            );
            Assert.That(Mathf.DeltaAngle(spot.Value.yaw, -90f), Is.EqualTo(0f).Within(0.5f));
        }

        [Test]
        public void PickSpot_PreferredSideIsBlocked_UsesTheNearestOtherSide()
        {
            // 南側(z が負)には立てない(壁の向こう・行けない所)。
            var spot = EventStartPlaces.PickSpot(
                Trigger,
                true,
                Trigger.center,
                new Vector3(0f, 0f, -20f),
                p => p.z < -1f ? null : FlatFloor(p)
            );

            Assert.That(spot, Is.Not.Null);
            Assert.That(spot.Value.position.z, Is.GreaterThanOrEqualTo(-1f));
            Assert.That(Mathf.Abs(spot.Value.position.x), Is.GreaterThan(2.5f));
        }

        [Test]
        public void PickSpot_NoFloorAnywhere_ReturnsNull()
        {
            var spot = EventStartPlaces.PickSpot(Trigger, true, Trigger.center, null, _ => null);

            Assert.That(spot, Is.Null);
        }

        [Test]
        public void At_MovesThePlaceOnlyFromTheProgressTheCharacterMoves()
        {
            var place = new EventStartPlace(
                EventStartKind.Talk,
                new Bounds(Vector3.zero, Vector3.one * 8f),
                Vector3.zero,
                new Vector3(0f, 0f, 20f),
                new Vector3(5f, 0f, 0f),
                11
            );

            Assert.That(place.At(10).LookAt, Is.EqualTo(Vector3.zero));
            Assert.That(place.At(11).LookAt, Is.EqualTo(new Vector3(5f, 0f, 0f)));
            Assert.That(place.At(11).Area.center, Is.EqualTo(new Vector3(5f, 0f, 0f)));
            Assert.That(place.At(11).StandSide, Is.EqualTo(new Vector3(5f, 0f, 20f)));
        }
    }
}
