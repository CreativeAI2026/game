using System.Linq;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// パリィの動きが、硬直を切れるイベントを持ち、連続でパリィすると最初から出し直されることの検証。
    /// クリップを差し替えてイベントが消えると、動きが終わるまで操作できなくなるため。
    /// </summary>
    public sealed class PlayerParryAnimationTests
    {
        private const string AnimationFolder = "Assets/_Project/Art/Characters/Player/Animations/";
        private const float Frame = 1f / 60f;

        private GameObject _gameObject;
        private Animator _animator;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("ParryAnimation");
            _animator = _gameObject.AddComponent<Animator>();
            _animator.runtimeAnimatorController =
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                    AnimationFolder + "SwordAnimationController.overrideController"
                );
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // イベントを受け取る側はこのテストに居ない
            _animator.fireEvents = false;
            Advance(0.2f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_gameObject);

        [Test]
        public void パリィのクリップは硬直を切れる時刻と終わりのイベントを持つ()
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                AnimationFolder + "Armature_Sword_Parry.anim"
            );
            AnimationEvent[] events = AnimationUtility.GetAnimationEvents(clip);

            AnimationEvent recovery = events.Single(e => e.functionName == "RecoveryStart");
            AnimationEvent end = events.Single(e => e.functionName == "ActionEnd");
            Assert.Less(recovery.time, end.time);
            Assert.Less(end.time, clip.length);
        }

        [Test]
        public void パリィの途中でもう一度パリィすると最初から出し直す()
        {
            _animator.SetTrigger(PlayerAnimatorParams.Parry);
            Advance(0.4f);

            _animator.SetTrigger(PlayerAnimatorParams.Parry);
            Advance(0.1f);

            Assert.IsTrue(
                _animator.IsHeadingTo(0, PlayerAnimatorStates.Parry, out AnimatorStateInfo state)
            );
            Assert.Less(state.normalizedTime * state.length, 0.15f, "出し直されていない");
        }

        [Test]
        public void 連続パリィの後に余計なパリィが出ない()
        {
            _animator.SetTrigger(PlayerAnimatorParams.Parry);
            Advance(0.4f);
            _animator.SetTrigger(PlayerAnimatorParams.Parry);
            Advance(1.4f);

            Assert.IsFalse(_animator.IsPlayingOrEntering(0, PlayerAnimatorStates.Parry));
        }

        [Test]
        public void パリィの途中で防御の構えへ移れる()
        {
            _animator.SetTrigger(PlayerAnimatorParams.Parry);
            Advance(0.2f);

            _animator.SetBool(PlayerAnimatorParams.IsGuarding, true);
            Advance(0.2f);

            Assert.IsFalse(_animator.IsPlayingOrEntering(0, PlayerAnimatorStates.Parry));
        }

        private void Advance(float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Frame)
                _animator.Update(Frame);
        }
    }
}
