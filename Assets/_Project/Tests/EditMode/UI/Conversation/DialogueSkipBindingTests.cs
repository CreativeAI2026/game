using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 会話の SKIP に S キーが割り当てられているかの検証。
    /// </summary>
    public class DialogueSkipBindingTests
    {
        private const string InputActionsPath =
            "Assets/_Project/Settings/Input/PlayerInputActions.inputactions";

        [Test]
        public void DialogueSkip_IsBoundToSKey()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            Assert.IsNotNull(asset);

            var skip = asset.FindAction("UI/DialogueSkip", true);

            Assert.That(
                skip.bindings,
                Has.Some.Matches<InputBinding>(b => b.path == "<Keyboard>/s")
            );
        }
    }
}
