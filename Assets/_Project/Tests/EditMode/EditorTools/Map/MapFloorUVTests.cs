using CreativeAI.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 床板の UV がワールド座標から付き、板の大きさや位置によらず柄の縮尺がそろうことの検証。
    /// </summary>
    public sealed class MapFloorUVTests
    {
        private const float Size = 3f;

        [Test]
        public void WorldUV_上の面はXZを柄の大きさで割る()
        {
            var uv = MapLayoutBuilder.WorldUV(new Vector3(6f, 1f, -1.5f), Vector3.up, Size);

            Assert.That(uv.x, Is.EqualTo(2f).Within(1e-5f));
            Assert.That(uv.y, Is.EqualTo(-0.5f).Within(1e-5f));
        }

        [Test]
        public void WorldUV_X向きの側面はZYを使う()
        {
            var uv = MapLayoutBuilder.WorldUV(new Vector3(9f, 0.3f, 3f), Vector3.left, Size);

            Assert.That(uv.x, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(uv.y, Is.EqualTo(0.1f).Within(1e-5f));
        }

        [Test]
        public void WorldUV_Z向きの側面はXYを使う()
        {
            var uv = MapLayoutBuilder.WorldUV(new Vector3(-3f, 0.6f, 9f), Vector3.forward, Size);

            Assert.That(uv.x, Is.EqualTo(-1f).Within(1e-5f));
            Assert.That(uv.y, Is.EqualTo(0.2f).Within(1e-5f));
        }
    }
}
