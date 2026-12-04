using System.Collections.Generic;
using System.Linq;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 武器の持ち物の検証(初期0本 → 入手 → 入手ずみだけ切替 → 選択中の1本の補正 → セーブの往復)。
    /// 入手はイベントの giveWeapon から。
    /// </summary>
    public class WeaponManagerTests
    {
        private GameObject _go;
        private WeaponManager _weapons;
        private readonly List<WeaponData> _createdWeapons = new();

        // カタログの並び = 切り替える順(剣 → 鎌 → ハンマー → 弓)
        private WeaponData _sword;
        private WeaponData _scythe;
        private WeaponData _hammer;
        private WeaponData _bow;

        [SetUp]
        public void SetUp()
        {
            // 剣(攻撃%+25/会心ダメ+50) / 鎌(会心率+50/会心ダメ+50) / ハンマー(攻撃%+50) / 弓(攻撃%+25/会心率+50)
            _sword = Make("sword", 25, 0f, 50f);
            _scythe = Make("scythe", 0, 50f, 50f);
            _hammer = Make("hammer", 50, 0f, 0f);
            _bow = Make("bow", 25, 50f, 0f);
            WeaponCatalog.InjectForTests(new[] { _sword, _scythe, _hammer, _bow });

            _go = new GameObject(nameof(WeaponManager));
            _weapons = _go.AddComponent<WeaponManager>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
            WeaponCatalog.InjectForTests(null);
            foreach (var d in _createdWeapons)
                Object.DestroyImmediate(d);
            _createdWeapons.Clear();
        }

        private WeaponData Make(string key, int attack, float critRate, float critDamage)
        {
            var d = ScriptableObject.CreateInstance<WeaponData>();
            d.key = key;
            d.attack = attack;
            d.criticalRate = critRate;
            d.criticalDamage = critDamage;
            _createdWeapons.Add(d);
            return d;
        }

        [Test]
        public void Initially_NoWeaponOwned()
        {
            // 主人公は最初1本も持たない。
            Assert.AreEqual(0, _weapons.Owned.Count);
            Assert.IsNull(_weapons.Selected);
        }

        [Test]
        public void GiveWeapon_FirstOne_IsOwnedAndAutoSelected()
        {
            _weapons.GiveWeapon("scythe");

            Assert.AreEqual(1, _weapons.Owned.Count);
            Assert.IsTrue(_weapons.IsOwned(_scythe));
            Assert.AreSame(_scythe, _weapons.Selected, "最初の1本は自動で選択される");
        }

        [Test]
        public void GiveWeapon_SameKeyTwice_DoesNotDuplicate()
        {
            _weapons.GiveWeapon("sword");
            _weapons.GiveWeapon("sword");

            Assert.AreEqual(1, _weapons.Owned.Count);
        }

        [Test]
        public void GiveWeapon_UnknownKey_IsIgnored()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("axe"));

            _weapons.GiveWeapon("axe");

            Assert.AreEqual(0, _weapons.Owned.Count);
        }

        [Test]
        public void Give_WeaponNotInCatalog_IsIgnored()
        {
            var stray = Make("axe", 0, 0f, 0f);
            LogAssert.Expect(
                LogType.Warning,
                new System.Text.RegularExpressions.Regex("WeaponCatalog")
            );

            _weapons.Give(stray);

            Assert.AreEqual(0, _weapons.Owned.Count);
            Assert.IsNull(_weapons.Selected);
        }

        [Test]
        public void PositionOf_IsTheIndexInSwitchOrder()
        {
            _weapons.GiveWeapon("bow");
            _weapons.GiveWeapon("sword");

            Assert.AreEqual(0, _weapons.PositionOf(_sword));
            Assert.AreEqual(1, _weapons.PositionOf(_bow));
            Assert.AreEqual(-1, _weapons.PositionOf(_scythe), "未所持は -1");
            Assert.AreEqual(-1, _weapons.PositionOf(null));
        }

        [Test]
        public void GiveWeapon_RaisesOwnedChanged_ForUIVisibility()
        {
            var counts = new List<int>();
            _weapons.OwnedChanged += () => counts.Add(_weapons.Owned.Count);

            _weapons.GiveWeapon("sword");
            _weapons.GiveWeapon("sword"); // 重複は通知しない
            _weapons.GiveWeapon("bow");

            CollectionAssert.AreEqual(new[] { 1, 2 }, counts);
        }

        [Test]
        public void Select_OnlyCyclesOwnedWeapons()
        {
            // 剣とハンマーだけ所持。間の鎌は未入手なのでスキップされる。
            _weapons.GiveWeapon("sword");
            _weapons.GiveWeapon("hammer");
            Assert.AreSame(_sword, _weapons.Selected);

            Assert.IsTrue(_weapons.SelectNext());
            Assert.AreSame(_hammer, _weapons.Selected, "未入手の鎌を飛ばしてハンマーへ");

            Assert.IsTrue(_weapons.SelectNext());
            Assert.AreSame(_sword, _weapons.Selected, "一周して剣へ戻る");

            Assert.IsTrue(_weapons.SelectPrevious());
            Assert.AreSame(_hammer, _weapons.Selected);
        }

        [Test]
        public void Select_FollowsCatalogOrder_NotGivenOrder()
        {
            // 切り替える順はカタログの並び(E = 剣→鎌→ハンマー→弓、Q はその逆)。
            _weapons.GiveWeapon("bow");
            _weapons.GiveWeapon("hammer");
            _weapons.GiveWeapon("sword");
            _weapons.GiveWeapon("scythe");

            CollectionAssert.AreEqual(
                new[] { _sword, _scythe, _hammer, _bow },
                _weapons.Owned,
                "入手順に関係なくカタログの並びになる"
            );
            Assert.AreSame(_bow, _weapons.Selected, "最初に入手した弓が選ばれている");

            _weapons.SelectNext();
            Assert.AreSame(_sword, _weapons.Selected, "E: 弓 → 剣");
            _weapons.SelectNext();
            Assert.AreSame(_scythe, _weapons.Selected, "E: 剣 → 鎌");

            _weapons.SelectPrevious();
            Assert.AreSame(_sword, _weapons.Selected, "Q: 鎌 → 剣");
        }

        [Test]
        public void Select_DoesNothing_WhenZeroOrOneWeapon()
        {
            Assert.IsFalse(_weapons.SelectNext(), "0本なら切り替わらない");
            Assert.IsNull(_weapons.Selected);

            _weapons.GiveWeapon("bow");

            Assert.IsFalse(_weapons.SelectPrevious(), "1本なら押しても変化なし");
            Assert.AreSame(_bow, _weapons.Selected);
        }

        // --- セーブ復元 ---

        [Test]
        public void SaveState_RoundTrip_PreservesOwnedAndSelected()
        {
            _weapons.GiveWeapon("sword");
            _weapons.GiveWeapon("scythe");
            _weapons.SelectNext(); // 鎌を選択

            var ownedKeys = _weapons.CaptureOwnedWeaponKeys().ToList();
            string selected = _weapons.Selected.key;
            CollectionAssert.AreEqual(new[] { "sword", "scythe" }, ownedKeys);
            Assert.AreEqual("scythe", selected);

            var restoredGo = new GameObject("restored");
            try
            {
                var restored = restoredGo.AddComponent<WeaponManager>();
                restored.RestoreWeapons(ownedKeys, selected);

                Assert.AreEqual(2, restored.Owned.Count);
                Assert.IsTrue(restored.IsOwned(_sword));
                Assert.IsTrue(restored.IsOwned(_scythe));
                Assert.IsFalse(restored.IsOwned(_bow));
                Assert.AreSame(_scythe, restored.Selected);
            }
            finally
            {
                Object.DestroyImmediate(restoredGo);
            }
        }

        [Test]
        public void RestoreWeapons_Empty_RestoresZeroWeapons()
        {
            // 武器を1本も持たないセーブは 0本・未選択で復元される。
            _weapons.RestoreWeapons(new List<string>(), "sword");

            Assert.AreEqual(0, _weapons.Owned.Count);
            Assert.IsNull(_weapons.Selected);
        }

        [Test]
        public void RestoreWeapons_SelectedNotOwned_FallsBackToFirstOwned()
        {
            _weapons.RestoreWeapons(new List<string> { "bow", "hammer" }, "sword");

            Assert.AreSame(_hammer, _weapons.Selected, "所持の先頭(カタログの並びで先のハンマー)");
        }

        [Test]
        public void Clear_DropsAllWeapons()
        {
            _weapons.GiveWeapon("sword");

            _weapons.Clear();

            Assert.AreEqual(0, _weapons.Owned.Count);
            Assert.IsNull(_weapons.Selected);
        }

        [Test]
        public void RestoreWeapons_UnknownKeysAreDropped()
        {
            _weapons.RestoreWeapons(new List<string> { "axe", "bow", "bow" }, "bow");

            Assert.AreEqual(1, _weapons.Owned.Count);
            Assert.IsTrue(_weapons.IsOwned(_bow));
        }

        // --- 選択中の武器の補正 ---

        [Test]
        public void NoWeapon_BonusIsZero()
        {
            var b = _weapons.GetSelectedBonus();

            Assert.AreEqual(0f, b.attackPct);
            Assert.AreEqual(0f, b.criticalChance);
            Assert.AreEqual(0f, b.criticalDamage);
        }

        [Test]
        public void SelectedWeapon_BonusComesFromItsDefinition()
        {
            _weapons.GiveWeapon("sword");
            _weapons.GiveWeapon("bow");

            var sword = _weapons.GetSelectedBonus();
            Assert.AreEqual(25f, sword.attackPct);
            Assert.AreEqual(50f, sword.criticalDamage);
            Assert.AreEqual(0f, sword.criticalChance);

            _weapons.SelectNext();
            var bow = _weapons.GetSelectedBonus();
            Assert.AreEqual(25f, bow.attackPct);
            Assert.AreEqual(0f, bow.criticalDamage);
            Assert.AreEqual(50f, bow.criticalChance, "選択中の1本の補正だけが乗る(合算しない)");
        }
    }
}
