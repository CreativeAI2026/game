using System.Collections;
using System.Collections.Generic;
using CreativeAI.Gameplay;
using CreativeAI.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 調合画面(CraftPanel)の実行の流れと多重実行の拒否、Prefab の参照の検証。
    /// 流れはローディング → 結果表示 → クローズ。
    /// </summary>
    public class CraftPanelTests
    {
        private GameObject _root;
        private GameObject _loadingRoot;
        private CraftPanel _controller;
        private readonly TestResidents _residents = new();
        private readonly List<Object> _assets = new();

        // 本番と同じ Prefab を読み、EditMode では走らない Awake を通す
        [SetUp]
        public void SetUp()
        {
            _root = PrefabUtility.LoadPrefabContents(
                "Assets/_Project/UI/Crafting/Prefabs/CraftPanel.prefab"
            );
            _controller = _root.GetComponent<CraftPanel>();
            TestReflection.SetField(_controller, "_craftFlowDurationSeconds", 0f);
            TestReflection.Invoke(_controller, "Awake");
            _loadingRoot = TestReflection.GetField<GameObject>(_controller, "_loadingRoot");
            CancelCraft();
        }

        // 調合ボタンから先の流れ(ローディング → 作る → 結果 → 閉じる)を、作る処理を差し替えて直接動かす
        private IEnumerator CraftRoutine(System.Func<ItemStack> craft) =>
            (IEnumerator)TestReflection.Invoke(_controller, "CraftRoutine", craft);

        private void CancelCraft() => TestReflection.Invoke(_controller, "CancelCraft");

        [TearDown]
        public void TearDown()
        {
            CancelCraft();
            PrefabUtility.UnloadPrefabContents(_root);
            _residents.Clear();
            foreach (var asset in _assets)
                Object.DestroyImmediate(asset);
            _assets.Clear();
        }

        [Test]
        public void CraftWarning_StaysCenteredWithoutMovingCraftSlots()
        {
            const string path = "Assets/_Project/UI/Crafting/Prefabs/CraftPanel.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var rect = (RectTransform)root.transform;
                rect.sizeDelta = new Vector2(1920, 1080);
                var controller = root.GetComponent<CraftPanel>();
                var warning = TestReflection.GetField<TMP_Text>(controller, "_warningText");
                var materials = TestReflection.GetField<MaterialSlot[]>(
                    controller,
                    "_materialSlots"
                );
                var crafted = TestReflection.GetField<SlotIconView>(controller, "_craftedItemSlot");
                var button = TestReflection.GetField<Button>(controller, "_craftButton");
                var targets = new Transform[]
                {
                    materials[0].transform,
                    materials[1].transform,
                    crafted.transform,
                    button.transform,
                };
                warning.gameObject.SetActive(false);
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                var positions = System.Array.ConvertAll(targets, t => t.position);
                warning.text = "装備中のアイテムは素材にできません";
                warning.gameObject.SetActive(true);
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                for (int i = 0; i < targets.Length; i++)
                    Assert.That(
                        Vector3.Distance(positions[i], targets[i].position),
                        Is.LessThan(.01f),
                        targets[i].name
                    );
                Assert.AreSame(root.transform, warning.transform.parent);
                Assert.IsTrue(warning.GetComponent<LayoutElement>().ignoreLayout);
                Assert.That(
                    Vector3.Distance(
                        rect.TransformPoint(rect.rect.center),
                        warning.rectTransform.TransformPoint(warning.rectTransform.rect.center)
                    ),
                    Is.LessThan(.01f)
                );
                Assert.AreEqual(TextAlignmentOptions.Center, warning.alignment);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void CraftRoutine_Success_RunsAfterLoadingAndWaitsForResultClose()
        {
            bool crafted = false;
            var routine = CraftRoutine(() =>
            {
                crafted = true;
                return new ItemStack(null);
            });

            Assert.IsTrue(routine.MoveNext(), "最初にローディング待機へ入る");
            Assert.IsTrue(_loadingRoot.activeSelf);
            Assert.IsFalse(crafted, "待機が終わるまではクラフト処理を実行しない");

            Assert.IsTrue(routine.MoveNext(), "結果を出したら閉じるまで待つ");
            Assert.IsTrue(crafted);
            Assert.IsTrue(_controller.IsCrafting, "結果を閉じるまでは操作をロックする");

            CancelCraft();
            Assert.IsFalse(_controller.IsCrafting);
        }

        [Test]
        public void CraftRoutine_Failure_HidesFlowAndUnlocksInteraction()
        {
            var routine = CraftRoutine(() => null);

            Assert.IsTrue(routine.MoveNext());
            Assert.IsFalse(routine.MoveNext());

            Assert.IsFalse(_loadingRoot.activeSelf);
            Assert.IsFalse(_controller.IsCrafting);
        }

        [Test]
        public void StartCraft_WhileCrafting_RejectsSecondCraft()
        {
            // 作れる素材2つを置いた状態で、調合ボタンを2回押す
            var inventory = _residents.Session().Inventory;
            var first = MakeFood();
            var second = MakeFood();
            var result = MakeFood();
            result.material1 = first;
            result.material2 = second;
            ItemCatalog.InjectForTests(new[] { first, second, result });
            TestReflection.SetField(_controller, "_crafting", new CraftingService(inventory));
            var materials = TestReflection.GetField<ItemStack[]>(_controller, "_materials");
            materials[0] = inventory.AddItem(first);
            materials[1] = inventory.AddItem(second);

            TestReflection.Invoke(_controller, "StartCraft");
            var running = TestReflection.GetField<Coroutine>(_controller, "_craftRoutine");
            TestReflection.Invoke(_controller, "StartCraft");

            Assert.IsNotNull(running, "前提: 1回目で調合が始まる");
            Assert.IsTrue(_controller.IsCrafting);
            Assert.AreSame(
                running,
                TestReflection.GetField<Coroutine>(_controller, "_craftRoutine"),
                "調合中に押しても2つ目を始めない"
            );
        }

        private FoodData MakeFood()
        {
            var food = ScriptableObject.CreateInstance<FoodData>();
            food.category = ItemCategory.Food;
            _assets.Add(food);
            return food;
        }

        [Test]
        public void ShowResult_RolledEquipment_ShowsRolledParameters()
        {
            var equipment = ScriptableObject.CreateInstance<ItemData>();
            equipment.category = ItemCategory.Equipment;
            equipment.itemName = "Test Equipment";
            var rolled = new ItemStack(
                equipment,
                new List<RolledStat> { new("AttackPct", 12.5f), new("CritRate", 4f) }
            );

            try
            {
                _controller.ShowResult(rolled, null);

                var parameters = TestReflection.GetField<TMP_Text>(
                    _controller,
                    "_resultItemParameters"
                );
                Assert.IsTrue(parameters.gameObject.activeSelf);
                StringAssert.Contains("攻撃 +12.5%", parameters.text);
                StringAssert.Contains("会心率 +4%", parameters.text);
                StringAssert.DoesNotContain("防御", parameters.text);
                Assert.AreEqual(2, parameters.text.Split('\n').Length);
            }
            finally
            {
                Object.DestroyImmediate(equipment);
            }
        }

        [Test]
        public void UIRootPrefab_CraftResultPanel_HasAttachedItemParametersText()
        {
            const string prefabPath = "Assets/_Project/UI/Root/Prefabs/UIRoot.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            Assert.IsNotNull(prefab, prefabPath);
            var craftPanel = prefab.GetComponentInChildren<CraftPanel>(true);
            Assert.IsNotNull(craftPanel);

            var resultRoot = TestReflection
                .GetField<CanvasGroup>(craftPanel, "_resultCanvasGroup")
                .transform;
            var parameters = TestReflection.GetField<TMP_Text>(craftPanel, "_resultItemParameters");
            Assert.IsNotNull(parameters, "ResultPanelのItemParameters参照が未設定です。");
            Assert.AreEqual("ItemParameters", parameters.gameObject.name);
            Assert.IsTrue(parameters.transform.IsChildOf(resultRoot));
            Assert.IsFalse(parameters.raycastTarget);
        }

        [Test]
        public void AuthoredPrefab_HasAllPresentationAndFlowReferences()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/UI/Crafting/Prefabs/CraftPanel.prefab"
            );
            var layout = new SerializedObject(prefab.GetComponent<CraftPanel>());
            foreach (
                string name in new[]
                {
                    "_quickButton",
                    "_equipmentButton",
                    "_quickCount",
                    "_equipmentCount",
                    "_equipmentParameters",
                    "_quickParameters",
                    "_healValue",
                    "_predictionIcon",
                    "_predictionName",
                }
            )
                Assert.IsNotNull(layout.FindProperty(name).objectReferenceValue, name);
            var values = layout.FindProperty("_equipmentValues");
            Assert.AreEqual(5, values.arraySize);
            for (int i = 0; i < values.arraySize; i++)
                Assert.IsNotNull(values.GetArrayElementAtIndex(i).objectReferenceValue);
            var controller = new SerializedObject(prefab.GetComponent<CraftPanel>());
            foreach (
                string name in new[]
                {
                    "_inventory",
                    "_craftButton",
                    "_craftedItemSlot",
                    "_resultItemImage",
                    "_resultItemName",
                    "_resultItemParameters",
                }
            )
                Assert.IsNotNull(controller.FindProperty(name).objectReferenceValue, name);
        }
    }
}
