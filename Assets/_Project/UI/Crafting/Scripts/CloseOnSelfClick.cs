using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CreativeAI.UI
{
    /// <summary>
    /// 自分自身(子ではなくこの GameObject)を左クリックされたら、<see cref="SetClickAction"/> で渡された処理を呼ぶ。
    /// </summary>
    public sealed class CloseOnSelfClick : MonoBehaviour, IPointerClickHandler
    {
        private Action _runtimeSelfClickAction;

        public void SetClickAction(Action clickAction)
        {
            _runtimeSelfClickAction = clickAction;
        }

        public void ClearClickAction(Action clickAction)
        {
            if (_runtimeSelfClickAction == clickAction)
                _runtimeSelfClickAction = null;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (
                eventData.button != PointerEventData.InputButton.Left
                || eventData.pointerPressRaycast.gameObject != gameObject
                || eventData.pointerCurrentRaycast.gameObject != gameObject
            )
            {
                return;
            }

            _runtimeSelfClickAction?.Invoke();
        }
    }
}
