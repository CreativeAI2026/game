using CreativeAI.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 正規化したアイコンの面積と位置を各画面のスロットで保つことの検証。
    /// </summary>
    public class SlotIconViewTests
    {
        [TestCase(100f, 100f, 90f, 45f)]
        [TestCase(160f, 100f, 144f, 72f)]
        [TestCase(100f, 160f, 90f, 45f)]
        public void SetIcon_FitsCanvasWithoutStretching(
            float width,
            float height,
            float expectedWidth,
            float expectedHeight
        )
        {
            var root = new GameObject("Root", typeof(RectTransform));
            root.SetActive(false);
            var fit = new GameObject("Fit", typeof(RectTransform)).GetComponent<RectTransform>();
            fit.SetParent(root.transform, false);
            fit.sizeDelta = new Vector2(width, height);
            fit.anchoredPosition = new Vector2(12f, -8f);
            var image = new GameObject(
                "Icon",
                typeof(RectTransform),
                typeof(Image)
            ).GetComponent<Image>();
            image.transform.SetParent(root.transform, false);
            var view = root.AddComponent<SlotIconView>();
            TestReflection.SetField(view, "_image", image);
            TestReflection.SetField(view, "_fitRect", fit);
            var texture = new Texture2D(1024, 1024);
            var sprite = Sprite.Create(
                texture,
                new Rect(0, 0, 512, 256),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect
            );
            try
            {
                view.SetIcon(sprite);
                Assert.That(view.IconRect.rect.width, Is.EqualTo(expectedWidth).Within(0.01f));
                Assert.That(view.IconRect.rect.height, Is.EqualTo(expectedHeight).Within(0.01f));
                Assert.That(view.IconRect.localPosition.x, Is.EqualTo(12f).Within(0.01f));
                Assert.That(view.IconRect.localPosition.y, Is.EqualTo(-8f).Within(0.01f));
                Assert.That(image.preserveAspect, Is.True);
                view.Clear();
                Assert.That(view.IconRect.gameObject.activeSelf, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }

        [TestCase("Inventory/Prefabs/ItemSlot.prefab")]
        [TestCase("Crafting/Prefabs/CraftListItemSlot.prefab")]
        [TestCase("Slots/Prefabs/ItemLikeSlotBase.prefab")]
        public void ScreenSlot_PreservesEveryNormalizedItemCanvas(string prefabPath)
        {
            var parent = new GameObject("TestRoot", typeof(RectTransform));
            parent.SetActive(false);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Features/UI/" + prefabPath
            );
            Assert.That(prefab, Is.Not.Null);
            var slot = Object.Instantiate(prefab, parent.transform);
            var slotRect = slot.GetComponent<RectTransform>();
            slotRect.sizeDelta = new Vector2(100f, 100f);
            var view = slot.GetComponentInChildren<SlotIconView>(true);
            try
            {
                Assert.That(view, Is.Not.Null);
                Assert.That(view.FitRect, Is.Not.Null);
                slotRect.ForceUpdateRectTransforms();
                var guids = AssetDatabase.FindAssets(
                    "t:Texture2D",
                    new[] { "Assets/_Project/Art/UI/Items" }
                );
                Assert.That(guids, Is.Not.Empty);
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    Assert.That(sprite, Is.Not.Null, path);
                    view.SetIcon(sprite);
                    float fill = TestReflection.GetField<float>(view, "_fillRatio");
                    float expected =
                        Mathf.Min(view.FitRect.rect.width, view.FitRect.rect.height) * fill;
                    Assert.That(expected, Is.GreaterThan(0f), prefabPath);
                    Assert.That(view.IconRect.rect.width, Is.EqualTo(expected).Within(0.01f), path);
                    Assert.That(
                        view.IconRect.rect.height,
                        Is.EqualTo(expected).Within(0.01f),
                        path
                    );
                    Vector3 expectedCenter = view.FitRect.TransformPoint(view.FitRect.rect.center);
                    Assert.That(
                        Vector3.Distance(view.IconRect.position, expectedCenter),
                        Is.LessThan(0.01f),
                        path
                    );
                }
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void LoadoutSlot_PreservesCanvasForEveryItemAndDragPreview()
        {
            var parent = new GameObject("TestRoot", typeof(RectTransform));
            parent.SetActive(false);
            var item = ScriptableObject.CreateInstance<CreativeAI.Gameplay.ItemData>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Features/UI/Character/Prefabs/LoadoutItemSlot.prefab"
            );
            var slotObject = Object.Instantiate(prefab, parent.transform);
            slotObject.GetComponent<RectTransform>().sizeDelta = new Vector2(100f, 100f);
            var slot = slotObject.GetComponent<LoadoutAssignmentSlotView>();
            try
            {
                Assert.That(slot, Is.Not.Null);
                var image = TestReflection.GetField<Image>(slot, "_icon");
                Assert.That(image, Is.Not.Null);
                Vector2 expectedSize = image.rectTransform.rect.size;
                Vector2 expectedPosition = image.rectTransform.anchoredPosition;
                foreach (
                    string guid in AssetDatabase.FindAssets(
                        "t:Texture2D",
                        new[] { "Assets/_Project/Art/UI/Items" }
                    )
                )
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    item.icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    Assert.That(item.icon, Is.Not.Null, path);
                    var stack = new CreativeAI.Gameplay.ItemStack(item);
                    slot.SetStack(stack);
                    Assert.That(image.sprite, Is.SameAs(item.icon), path);
                    Assert.That(image.preserveAspect, Is.True, path);
                    Assert.That(image.rectTransform.rect.size, Is.EqualTo(expectedSize), path);
                    Assert.That(
                        image.rectTransform.anchoredPosition,
                        Is.EqualTo(expectedPosition),
                        path
                    );
                    slot.ShowPreview(stack);
                    slot.ClearPreview();
                    Assert.That(image.sprite, Is.SameAs(item.icon), path);
                }
            }
            finally
            {
                Object.DestroyImmediate(parent);
                Object.DestroyImmediate(item);
            }
        }
    }
}
