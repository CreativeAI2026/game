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
        /// <summary>この GameObject 自身が左クリックされたときに呼ばれる。</summary>
        public event Action Clicked;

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

            Clicked?.Invoke();
        }
    }
}
