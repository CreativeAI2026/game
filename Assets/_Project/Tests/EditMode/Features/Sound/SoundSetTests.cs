using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 共通の音の表から、シーンと建物の BGM・環境音を引けるかの検証。
    /// </summary>
    public sealed class SoundSetTests
    {
        private SoundSet _set;
        private SoundCue _fieldBgm;
        private SoundCue _fieldAmbience;
        private SoundCue _labAmbience;

        [SetUp]
        public void SetUp()
        {
            _set = ScriptableObject.CreateInstance<SoundSet>();
            _fieldBgm = ScriptableObject.CreateInstance<SoundCue>();
            _fieldAmbience = ScriptableObject.CreateInstance<SoundCue>();
            _labAmbience = ScriptableObject.CreateInstance<SoundCue>();
            TestReflection.SetField(
                _set,
                "_scenes",
                new[]
                {
                    new SoundSet.SceneEntry
                    {
                        SceneName = "Field_Area01",
                        Bgm = _fieldBgm,
                        Ambience = _fieldAmbience,
                    },
                }
            );
            TestReflection.SetField(
                _set,
                "_buildings",
                new[]
                {
                    new SoundSet.BuildingEntry { BuildingId = "Lab", Ambience = _labAmbience },
                    new SoundSet.BuildingEntry { BuildingId = "Area01", Ambience = null },
                }
            );
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_set);
            Object.DestroyImmediate(_fieldBgm);
            Object.DestroyImmediate(_fieldAmbience);
            Object.DestroyImmediate(_labAmbience);
        }

        [Test]
        public void TryGetScene_ListedScene_ReturnsBgmAndAmbience()
        {
            Assert.IsTrue(_set.TryGetScene("Field_Area01", out var entry));
            Assert.AreSame(_fieldBgm, entry.Bgm);
            Assert.AreSame(_fieldAmbience, entry.Ambience);
        }

        [Test]
        public void TryGetScene_UnlistedScene_ReturnsFalseAndEmpty()
        {
            Assert.IsFalse(_set.TryGetScene("Title", out var entry));
            Assert.IsNull(entry.Bgm);
            Assert.IsNull(entry.Ambience);
        }

        [Test]
        public void BuildingAmbience_ListedBuilding_ReturnsAmbience()
        {
            Assert.AreSame(_labAmbience, _set.BuildingAmbience("Lab"));
        }

        [TestCase("Area01")]
        [TestCase("Unknown")]
        [TestCase(null)]
        public void BuildingAmbience_NoAmbienceOrOutside_ReturnsNull(string buildingId)
        {
            Assert.IsNull(_set.BuildingAmbience(buildingId));
        }
    }
}
