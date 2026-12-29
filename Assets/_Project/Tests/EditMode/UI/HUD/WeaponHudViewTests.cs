using CreativeAI.Gameplay;
using CreativeAI.UI;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 武器切替UIの出し分けの検証(武器の所持本数と、会話中かどうかで決める)。
    /// 0本=非表示 / 1本以上=表示。会話中は隠す。
    /// GameObject ごと止めると WeaponManager の購読が切れるため CanvasGroup で出し入れする。
    /// </summary>
    public class WeaponHudViewTests
    {
        private GameObject _go;
        private readonly TestResidents _residents = new();
        private WeaponManager _weapons;
        private WeaponHudView _hud;
        private CanvasGroup _group;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("WeaponSwitchUI");
            _group = _go.AddComponent<CanvasGroup>();
            _weapons = _residents.Session().Weapons;
            _hud = _go.AddComponent<WeaponHudView>();

            // EditMode では Awake/OnEnable が走らないので、Awake が解決する参照を入れて OnEnable を叩く。
            TestReflection.SetField(_hud, "_group", _group);
            TestReflection.Invoke(_hud, "OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            TestReflection.Invoke(_hud, "OnDisable");
            Object.DestroyImmediate(_go);
            _residents.Clear();
        }

        private bool IsShown => _group.IsShown() && _group.blocksRaycasts;

        [Test]
        public void ZeroWeapons_IsHidden()
        {
            Assert.AreEqual(0, _weapons.Owned.Count); // 前提: 初期0本
            Assert.IsFalse(IsShown, "武器0本のときは非表示");
        }

        [Test]
        public void FirstWeapon_ShowsIt()
        {
            _weapons.GiveWeapon("sword");

            Assert.IsTrue(IsShown, "1本でも入手すると表示される");
        }

        [Test]
        public void DuringDialogue_IsHiddenEvenWithWeapons_ThenShownAgain()
        {
            _weapons.GiveWeapon("sword");
            Assert.IsTrue(IsShown);

            _residents.Session().GameMode.TryStartDialogue();
            Assert.IsFalse(IsShown, "会話中は隠す");

            _residents.Session().GameMode.EndDialogue();
            Assert.IsTrue(IsShown, "会話が終わったら戻る");
        }

        [Test]
        public void MoreWeapons_StaysShown()
        {
            _weapons.GiveWeapon("sword");
            _weapons.GiveWeapon("bow");

            Assert.IsTrue(IsShown);
        }

        [Test]
        public void RestoringASaveWithoutWeapons_IsHidden()
        {
            _weapons.GiveWeapon("sword");
            Assert.IsTrue(IsShown);

            _weapons.Clear(); // 0本のセーブから再開

            Assert.IsFalse(IsShown);
        }

        [Test]
        public void RestoringASaveWithWeapons_IsShown()
        {
            _weapons.RestoreWeapons(new[] { "scythe" }, "scythe");

            Assert.IsTrue(IsShown);
        }

        [Test]
        public void GameObjectStaysActive_SoSubscriptionsSurvive()
        {
            Assert.IsTrue(
                _go.activeSelf,
                "SetActive(false) で自分を止めると WeaponManager の通知を受け取れなくなる"
            );
        }

        [Test]
        public void SwitchingWeapons_DoesNotHideIt()
        {
            _weapons.GiveWeapon("sword");
            _weapons.GiveWeapon("bow");

            _weapons.SelectNext();

            Assert.IsTrue(IsShown, "切替は表示状態に影響しない(所持本数だけが軸)");
        }
    }
}
