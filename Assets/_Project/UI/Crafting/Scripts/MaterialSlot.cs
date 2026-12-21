using System;
using System.Collections;
using CreativeAI.Gameplay;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 調合画面の素材枠。入れ替え・選択のアニメーションと、クリック / ダブルクリックの通知を受け持つ。
    /// </summary>
    [RequireComponent(typeof(Button), typeof(Image))]
    public sealed class MaterialSlot : BaseItemSlot, IPointerClickHandler
    {
        [SerializeField]
        private RectTransform _visualRootRect;

        [SerializeField]
        [Tooltip("空のときに出すもの")]
        private GameObject _emptyObject;

        private Coroutine _materialAnimationRoutine;
        private bool _isSelected;

        /// <summary>クリックされた。</summary>
        public event Action<MaterialSlot> Clicked;

        /// <summary>ダブルクリックされた。</summary>
        public event Action<MaterialSlot> DoubleClicked;

        protected override void Awake()
        {
            base.Awake();
            Clear();
            SetSelected(false);
        }

        /// <summary>素材を入れ、入ったときのアニメーションを流す。</summary>
        public void SetMaterialAnimated(ItemStack stack)
        {
            SetItem(stack?.Data, stack == null ? 0 : 1);
            PlayMaterialChangedAnimation();
        }

        /// <summary>選択中にするかを切り替える。</summary>
        public void SetSelected(bool selected)
        {
            _isSelected = selected;
            if (selected)
                Select();
            else
                Deselect();
        }

        /// <summary>中身と選択の見た目を、今の状態に合わせ直す。</summary>
        public void NormalizeVisualState()
        {
            Refresh();
            if (FrameView != null)
                FrameView.SetSelected(_isSelected);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;

            if (eventData.clickCount >= 2)
                DoubleClicked?.Invoke(this);
            else
                Clicked?.Invoke(this);
        }

        protected override void Refresh()
        {
            base.Refresh();
            if (_emptyObject != null)
                _emptyObject.SetActive(_item == null);
        }

        public override void Clear()
        {
            base.Clear();
            if (_emptyObject != null)
                _emptyObject.SetActive(true);
        }

        /// <summary>空にするアニメーションを流し、終わったら空にして onCleared を呼ぶ。</summary>
        public void ClearMaterialAnimated(Action onCleared = null)
        {
            StopMaterialAnimation();
            _materialAnimationRoutine = StartCoroutine(PlayMaterialClearedRoutine(onCleared));
        }

        private void PlayMaterialChangedAnimation()
        {
            StopMaterialAnimation();
            _materialAnimationRoutine = StartCoroutine(PlayMaterialChangedRoutine());
        }

        private IEnumerator PlayMaterialChangedRoutine()
        {
            const float duration = 0.24f;
            var animatedRect = GetAnimatedVisualRect();
            if (animatedRect != null)
                animatedRect.localScale = Vector3.one * 0.55f;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                float scale = DOVirtual.EasedValue(0.55f, 1f, t, Ease.OutBack);

                if (animatedRect != null)
                    animatedRect.localScale = Vector3.one * scale;
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (animatedRect != null)
                animatedRect.localScale = Vector3.one;
            if (FrameView != null)
                FrameView.SetSelected(_isSelected);
            _materialAnimationRoutine = null;
        }

        private IEnumerator PlayMaterialClearedRoutine(Action onCleared)
        {
            const float duration = 0.16f;
            float elapsed = 0f;
            var animatedRect = GetAnimatedVisualRect();
            Vector3 startScale = animatedRect != null ? animatedRect.localScale : Vector3.one;

            while (elapsed < duration)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                if (animatedRect != null)
                    animatedRect.localScale = Vector3.Lerp(startScale, Vector3.one * 0.35f, t);

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Clear();
            onCleared?.Invoke();
            _materialAnimationRoutine = null;
            PlayMaterialChangedAnimation();
        }

        private void StopMaterialAnimation()
        {
            if (_materialAnimationRoutine == null)
                return;

            StopCoroutine(_materialAnimationRoutine);
            _materialAnimationRoutine = null;
            var animatedRect = GetAnimatedVisualRect();
            if (animatedRect != null)
                animatedRect.localScale = Vector3.one;
        }

        private RectTransform GetAnimatedVisualRect()
        {
            return _visualRootRect != transform ? _visualRootRect : null;
        }
    }
}
