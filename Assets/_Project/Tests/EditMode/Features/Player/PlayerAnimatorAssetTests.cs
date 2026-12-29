using System.Linq;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 主人公の AnimatorController が、スクリプトの使うパラメータと状態を持っていることの検証。
    /// 足りないと、Trigger や Bool を送っても黙って無視されるため、ここで確かめる。
    /// </summary>
    public sealed class PlayerAnimatorAssetTests
    {
        private const string ControllerPath =
            "Assets/_Project/Art/Characters/Player/Animations/PlayerAnimator.controller";

        private static AnimatorController Load()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.IsNotNull(controller, $"{ControllerPath} が見つからない");
            return controller;
        }

        [Test]
        public void Controller_HasEveryRequiredParameter()
        {
            var controller = Load();

            foreach (var (name, type) in PlayerAnimatorParams.Required)
                Assert.IsTrue(
                    controller.parameters.Any(p => p.name == name && p.type == type),
                    $"{name}({type}) が無い"
                );
        }

        [Test]
        public void SwordReady_KeepsTheStanceWhileOn()
        {
            // イベントで剣を構えている間、同じ姿勢を(呼吸しながら)保ち続ける。
            var state = Load()
                .layers[0]
                .stateMachine.states.Select(s => s.state)
                .FirstOrDefault(s => s.name == "SwordReady");

            Assert.IsNotNull(state, "SwordReady の状態が無い");
            Assert.That(state.motion, Is.InstanceOf<AnimationClip>());
            Assert.IsTrue(((AnimationClip)state.motion).isLooping, "構えのクリップがループしない");
        }
    }
}
