using CreativeAI.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 全画面マップ(MapPanel)が、いる階を見ているときだけ現在位置を出すかの検証。
    /// </summary>
    public class MapPanelTests
    {
        private GameObject _root;
        private GameObject _player;
        private MapPanel _panel;

        // 本番と同じ Prefab を読み、EditMode では走らない Awake を通す
        [SetUp]
        public void SetUp()
        {
            _root = PrefabUtility.LoadPrefabContents(
                "Assets/_Project/UI/Map/Prefabs/MapScreen.prefab"
            );
            _panel = _root.GetComponent<MapPanel>();
            TestReflection.Invoke(_panel, "Awake");
            _player = new GameObject("Player");
            TestReflection.SetField(_panel, "_player", _player.transform);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_player);
            PrefabUtility.UnloadPrefabContents(_root);
        }

        [Test]
        public void PlayerIcon_IsShownOnlyOnFloorPlayerIsOn()
        {
            var layout = TestReflection.GetField<MinimapLayout>(_panel, "_layout");
            var icon = TestReflection.GetField<RectTransform>(_panel, "_playerIcon").gameObject;
            int playerFloor = layout.FloorOf(layout.FindLevel(_player.transform.position));

            TestReflection.SetField(_panel, "_floorIndex", playerFloor);
            TestReflection.Invoke(_panel, "UpdatePlayer");
            Assert.IsTrue(icon.activeSelf);

            TestReflection.SetField(_panel, "_floorIndex", playerFloor + 1);
            TestReflection.Invoke(_panel, "UpdatePlayer");
            Assert.IsFalse(icon.activeSelf);
        }
    }
}
